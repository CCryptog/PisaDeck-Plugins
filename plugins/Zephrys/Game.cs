using System.Text.RegularExpressions;
using PisaDeck.Plugin;

namespace Zephrys;

internal sealed record Minion(string Id, int Attack, int Health, bool Ready = false,
    bool Taunt = false, bool Shield = false, bool Deathrattle = false, bool Windfury = false,
    bool Targetable = true, int SpellPower = 0, bool Damaged = false);
internal sealed record Board(int Mana, int MaxMana, int Hand, int Life, int EnemyLife,
    Minion[] Friends, Minion[] Enemies, int HeroAttack = 0, bool HeroReady = true,
    int Weapon = 0, int EnemyWeapon = 0, int Secrets = 0, int Sites = 0, bool EnemyImmune = false);
internal sealed record Preview(int Position, int HandSize, int Cost, Board After);

// Keep the Power.log model separate from the hypothetical board used for scoring.
internal sealed class Game
{
    sealed class Entity
    {
        public string Id = "", Zone = "", Type = "";
        public int Owner, Position;
        public readonly Dictionary<string,int> Tags = [];
        public int Get(string tag, int fallback = 0) => Tags.GetValueOrDefault(tag, fallback);
        public bool Has(string tag) => Get(tag) > 0;
        public bool Ready => !Has("EXHAUSTED") && !Has("FROZEN") && !Has("CANT_ATTACK")
            && !Has("CANT_ATTACK_HEROES") && !Has("RUSH_ATTACKABLE")
            && Get("NUM_ATTACKS_THIS_TURN") < (Has("WINDFURY") ? 2 : 1);
        public int Life => Get("HEALTH", 30) - Get("DAMAGE") + Get("ARMOR");
        public Minion Body(bool summoned = false) => new(Id, Get("ATK", summoned ? 3 : 0),
            Get("HEALTH", summoned ? 2 : 1) - Get("DAMAGE"), !summoned && Ready,
            Has("TAUNT") && !Has("STEALTH"), Has("DIVINE_SHIELD"), Has("DEATHRATTLE"),
            Has("WINDFURY"), !Has("STEALTH") && !Has("IMMUNE") && !Has("CANT_BE_TARGETED_BY_SPELLS"),
            Get("SPELLPOWER"), Has("DAMAGE"));
    }

    static readonly Regex Player = new(@"^Player EntityID=(\d+) PlayerID=(\d+)");
    static readonly Regex Label = new(@"PlayerID=(\d+), PlayerName=(.+)");
    static readonly Regex Full = new(@"Creating ID=(\d+) CardID=(\S*)");
    static readonly Regex Ref = new(@" id=(\d+) zone=(\w+) zonePos=(-?\d+) cardId=(\S*) player=(\d+)\]");
    readonly Dictionary<int,Entity> entities = [];
    readonly Dictionary<int,int> players = [];
    readonly Dictionary<string,int> names = [];
    Entity? current;
    int local, turn;
    bool active;
    Entity Get(int n)
    {
        if (!entities.TryGetValue(n, out var e)) entities[n] = e = new();
        return e;
    }
    static int Number(string s) => int.TryParse(s, out int n) ? n : 0;
    public static bool IsZephrys(string id) => id is "ULD_003" or "CORE_ULD_003";

    public void Read(string line)
    {
        const string prefix = "GameState.DebugPrintPower() - ";
        int at = line.IndexOf(prefix, StringComparison.Ordinal);
        if (at < 0)
        {
            if (line.Contains("GameState.DebugPrintGame()") && Label.Match(line) is { Success:true } label)
                names[label.Groups[2].Value.Trim()] = Number(label.Groups[1].Value);
            return;
        }
        var s = line[(at + prefix.Length)..].Trim();
        if (s == "CREATE_GAME")
        {
            active = true;
            local = turn = 0;
            entities.Clear();
            names.Clear();
            players.Clear();
            current = null;
            return;
        }
        if (!active) return;
        if (s.StartsWith("tag="))
        {
            if (current != null) Set(current, s);
            return;
        }
        current = null;
        if (Player.Match(s) is { Success: true } p)
        {
            int id = Number(p.Groups[1].Value);
            current = Get(id);
            players[Number(p.Groups[2].Value)] = id;
            return;
        }
        if (s.StartsWith("FULL_ENTITY") && Full.Match(s) is { Success:true } f)
        {
            current = Get(Number(f.Groups[1].Value));
            current.Id = f.Groups[2].Value;
            return;
        }
        bool update = s.StartsWith("TAG_CHANGE ") || s.StartsWith("HIDE_ENTITY ");
        if (!update && !s.StartsWith("SHOW_ENTITY ") && !s.StartsWith("CHANGE_ENTITY ") &&
            !s.StartsWith("FULL_ENTITY ")) return;

        int split = s.LastIndexOf(update ? " tag=" : " CardID=", StringComparison.Ordinal);
        if (split < 0) return;
        Entity e;
        if (Ref.Match(s) is { Success:true } r)
        {
            e = Get(Number(r.Groups[1].Value));
            if (e.Owner == 0) e.Owner = Number(r.Groups[5].Value);
            // The description in brackets can be stale for the entire block.
            if (e.Zone == "") e.Zone = r.Groups[2].Value;
            if (e.Id == "") e.Id = r.Groups[4].Value;
        }
        else
        {
            int start = s.IndexOf("Entity=", StringComparison.Ordinal);
            if (start < 0 || split <= start + 7) return;
            string source = s[(start + 7)..split];
            int id = source == "GameEntity" ? 1 : Number(source);
            if (id == 0 && !players.TryGetValue(names.GetValueOrDefault(source), out id)) return;
            e = Get(id);
            if (id == 1)
            {
                if (s.EndsWith("tag=STATE value=COMPLETE")) active = false;
                if (s.Contains(" tag=TURN value=")) turn = Number(s[(s.LastIndexOf('=') + 1)..]);
                return;
            }
        }
        if (update) Set(e, s[(split + 1)..]);
        else
        {
            string id = s[(split + 8)..].Split(' ')[0];
            if (id.Length > 0 && id != e.Id)
            {
                e.Tags.Clear();
                e.Type = "";
                e.Id = id;
            }
            current = e;
        }
    }

    void Set(Entity e, string field)
    {
        int i = field.IndexOf(" value=", StringComparison.Ordinal);
        if (i < 5) return;
        var key = field[4..i];
        var value = field[(i + 7)..];
        int n = Number(value);
        switch (key)
        {
            case "ZONE":
                if (local == 0 && turn <= 1 && e.Zone == "DECK" && value == "HAND" && e.Id != "")
                    local = e.Owner;
                if (e.Zone == "HAND" && value != "HAND") e.Tags.Remove("COST");
                e.Zone = value;
                break;
            case "CARDTYPE": e.Type = value; break;
            case "ZONE_POSITION": e.Position = n; break;
            case "CONTROLLER": e.Owner = n; break;
            case "TAG_LAST_KNOWN_COST_IN_HAND": e.Tags.TryAdd("COST", n); break;
            case "CURRENT_PLAYER":
                if (n == 1)
                    foreach (var id in players.Values) Get(id).Tags[key] = 0;
                e.Tags[key] = n;
                break;
            case "ATK" or "HEALTH" or "DAMAGE" or "ARMOR" or "EXHAUSTED" or "FROZEN" or
                "CANT_ATTACK" or "CANT_ATTACK_HEROES" or "RUSH_ATTACKABLE" or "NUM_ATTACKS_THIS_TURN" or
                "WINDFURY" or "TAUNT" or "STEALTH" or "DIVINE_SHIELD" or "DEATHRATTLE" or "IMMUNE" or
                "CANT_BE_TARGETED_BY_SPELLS" or "SPELLPOWER" or "HERO_ENTITY" or "DORMANT" or "RESOURCES" or
                "TEMP_RESOURCES" or "RESOURCES_USED" or "OVERLOAD_LOCKED" or "POWERED_UP" or "COST" or "SECRET":
                e.Tags[key] = n;
                break;
        }
    }

    public Preview[] Simulate(IReadOnlyList<HandCard>? observed = null, int? perspective = null,
        bool duplicates = false)
    {
        int me = perspective ?? local;
        if (!active || me is not (1 or 2) || !players.TryGetValue(me, out int id) ||
            !players.TryGetValue(3 - me, out int other)) return [];
        var player = Get(id);
        if (!player.Has("CURRENT_PLAYER")) return [];
        var hand = entities.Values.Where(e => e.Owner == me && e.Zone == "HAND").ToArray();
        var wishes = hand.Where(e => IsZephrys(e.Id)).ToArray();
        if (wishes.Length == 0 || hand.Any(e => e.Position < 1 || e.Position > hand.Length) ||
            hand.Select(e => e.Position).Distinct().Count() != hand.Length) return [];
        var board = entities.Values.Where(e => e.Zone == "PLAY").ToArray();
        var hero = entities.GetValueOrDefault(player.Get("HERO_ENTITY"));
        var enemy = entities.GetValueOrDefault(Get(other).Get("HERO_ENTITY"));
        if (hero == null || enemy == null) return [];
        Minion[] Side(int owner) => board.Where(e => e.Owner == owner && e.Type == "MINION"
            && !e.Has("DORMANT")).OrderBy(e => e.Position).Select(e => e.Body()).ToArray();
        int Weapon(int owner) => board.FirstOrDefault(e => e.Owner == owner && e.Type == "WEAPON")?.Get("ATK") ?? 0;
        var friends = Side(me);
        int slots = board.Count(e => e.Owner == me && e.Type is "MINION" or "LOCATION");
        if (slots >= 7) return [];
        int max = player.Get("RESOURCES");
        int available = max + player.Get("TEMP_RESOURCES") - player.Get("RESOURCES_USED") - player.Get("OVERLOAD_LOCKED");
        var result = new List<Preview>();
        var costs = observed?.Where(c => IsZephrys(c.Id)).Select(c => c.Cost).ToArray();
        foreach (var card in wishes)
        {
            if (card.Get("POWERED_UP", duplicates ? 0 : 1) == 0) continue;
            int fallback = wishes.Length == 1 && costs?.Length == 1 && costs[0] >= 0 ? costs[0]!.Value : 2;
            int cost = Math.Max(0, card.Get("COST", fallback));
            if (available < cost) continue;
            var after = new Board(available - cost, max, hand.Length - 1, hero.Life, enemy.Life,
                [.. friends, card.Body(summoned:true)], Side(3 - me), hero.Get("ATK"), hero.Ready,
                Weapon(me), Weapon(3 - me), entities.Values.Count(e => e.Owner == 3 - me && e.Zone == "SECRET"
                    && e.Has("SECRET")), slots - friends.Length, enemy.Has("IMMUNE"));
            result.Add(new(card.Position, hand.Length, cost, after));
        }
        return result.ToArray();
    }
}
