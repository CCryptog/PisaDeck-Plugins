using PisaDeck.Plugin;
using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;
using Zephrys;

static class ZephrysChecks
{
    const string Prefix = "GameState.DebugPrintPower() - ";
    const string Scenario = """
        CREATE_GAME
        Player EntityID=2 PlayerID=1
            tag=HERO_ENTITY value=60
        Player EntityID=3 PlayerID=2
            tag=HERO_ENTITY value=62
        FULL_ENTITY - Creating ID=60 CardID=hero1
            tag=HEALTH value=30
        FULL_ENTITY - Creating ID=62 CardID=hero2
            tag=HEALTH value=30
            tag=DAMAGE value=27
            tag=ARMOR value=3
        FULL_ENTITY - Creating ID=24 CardID=
            tag=ZONE value=DECK
            tag=CONTROLLER value=1
        SHOW_ENTITY - Updating Entity=24 CardID=ULD_003
            tag=ZONE value=HAND
            tag=CARDTYPE value=MINION
            tag=ATK value=4
            tag=HEALTH value=3
            tag=COST value=1
        TAG_CHANGE Entity=24 tag=ZONE_POSITION value=1
        TAG_CHANGE Entity=2 tag=CURRENT_PLAYER value=1
        TAG_CHANGE Entity=2 tag=RESOURCES value=7
        TAG_CHANGE Entity=2 tag=RESOURCES_USED value=2
        TAG_CHANGE Entity=2 tag=TEMP_RESOURCES value=1
        TAG_CHANGE Entity=2 tag=OVERLOAD_LOCKED value=1
        """;

    static void Check(bool ok, string description)
    {
        if (!ok) throw new Exception("Zephrys: " + description);
    }

    static string[] Names(Board board)
    {
        var cards = Predictor.Rank(board);
        Check(cards.Select(c => c.Name).Distinct().Count() == 3, "three different wishes");
        return cards.Select(c => c.Name).ToArray();
    }

    public static void Run()
    {
        var plugin = new Tracker();
        using var manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Zephrys.json")));
        var info = manifest.RootElement;
        Check(info.GetProperty("entryType").GetString() == plugin.GetType().FullName &&
            info.GetProperty("assembly").GetString() == Path.GetFileName(plugin.GetType().Assembly.Location) &&
            info.GetProperty("contractVersion").GetInt32() == 2, "manifest");

        var g = new Game();
        void Line(string line) => g.Read(Prefix + line);
        foreach (var line in Scenario.Split('\n')) Line(line);
        var p = g.Simulate().Single();
        var board = p.After;
        Check(p is { Position:1, HandSize:1, Cost:1 } && board is { Mana:4, Hand:0, EnemyLife:6 },
            "discount, temporary mana, overload, used mana and armor");
        Check(board.Friends.Single() is { Id:"ULD_003", Attack:4, Health:3, Ready:false }, "summoned body");
        Check(Names(board).Contains("火球术"), "direct lethal");
        Check(g.Simulate().Single().After.Friends.Length == 1, "simulation must not mutate log state");
        Check(g.Simulate(duplicates:true).Length == 0, "inactive highlander");
        Line("TAG_CHANGE Entity=24 tag=POWERED_UP value=1");
        Check(g.Simulate(duplicates:true).Length == 1, "explicit activation");
        Line("TAG_CHANGE Entity=24 tag=POWERED_UP value=0");
        Check(g.Simulate().Length == 0, "explicit deactivation");
        Line("TAG_CHANGE Entity=24 tag=POWERED_UP value=1");
        Line("TAG_CHANGE Entity=24 tag=COST value=0");
        Check(g.Simulate().Single().After.Mana == 5, "free Zephrys");
        Line("TAG_CHANGE Entity=24 tag=COST value=6");
        Check(g.Simulate().Length == 0, "insufficient mana");
        Line("TAG_CHANGE Entity=24 tag=COST value=2");
        Line("TAG_CHANGE Entity=3 tag=CURRENT_PLAYER value=1");
        Check(g.Simulate().Length == 0, "enemy turn");
        Line("TAG_CHANGE Entity=2 tag=CURRENT_PLAYER value=1");
        Line("FULL_ENTITY - Creating ID=25 CardID=CORE_ULD_003");
        Line("tag=CONTROLLER value=1");
        Line("tag=ZONE value=HAND");
        Line("tag=ZONE_POSITION value=2");
        Line("tag=COST value=3");
        Check(g.Simulate().Single(v => v.Position == 2).After.Mana == 2, "per-copy mana");
        Line("TAG_CHANGE Entity=25 tag=CONTROLLER value=2");
        Line("TAG_CHANGE Entity=[entityName=old id=25 zone=HAND zonePos=2 cardId=CORE_ULD_003 player=1] tag=ZONE_POSITION value=1");
        Check(g.Simulate().Single().HandSize == 1, "ignore stale ownership");
        for (int i = 0; i < 7; ++i)
        {
            Line($"FULL_ENTITY - Creating ID={100+i} CardID=minion");
            Line("tag=CONTROLLER value=1");
            Line(i == 6 ? "tag=CARDTYPE value=LOCATION" : "tag=CARDTYPE value=MINION");
            Line("tag=ZONE value=PLAY");
        }
        Check(g.Simulate().Length == 0, "full board including location");
        Line("TAG_CHANGE Entity=106 tag=ZONE value=GRAVEYARD");
        Check(g.Simulate().Single().After.Friends.Length == 7, "last slot");
        Line("TAG_CHANGE Entity=GameEntity tag=STATE value=COMPLETE");
        Check(g.Simulate().Length == 0, "end of game");

        var early = board with { Mana = 0, MaxMana = 2, EnemyLife = 30 };
        Check(Names(early).Contains("野性成长"), "next turn");
        var mid = early with { Mana = 5, MaxMana = 7 };
        Check(Names(mid with { Secrets = 1 }).Contains("照明弹"), "secret");
        Check(Names(mid with { EnemyWeapon = 4 }).Contains("酸性沼泽软泥怪"), "weapon");
        Check(Names(mid with { Enemies = [new("big",9,10)] }).Contains("暗言术：灭"), "single threat");
        Check(Names(mid with { Enemies = Enumerable.Repeat(new Minion("token",2,3),5).ToArray() })
            .Contains("闪电风暴"), "wide board");
        var taunt = mid with { EnemyLife = 9, Friends = [new("ready",10,5,true), .. board.Friends],
            Enemies = [new("wall",2,8,Taunt:true)] };
        Check(Names(taunt).Contains("群体驱散"), "remove taunt for lethal");
        for (int count = 1; count <= 10; ++count)
        {
            for (int pos = 1; pos <= count; ++pos)
            {
                // Sample across the visible portion, including the outermost cards.
                bool found = Enumerable.Range(500, 900).Any(x => HandLayout.Hit(count, 1920, 1080, x, 1030) == pos);
                Check(found, $"hand {count} slot {pos}");
            }
            Check(HandLayout.Hit(count, 1280, 720, 640, 450) == 0, "outside hand");
        }
        CheckRanking();
        TestTail();
        CheckImages(p);
        Console.WriteLine("Zephrys passed");
    }

    // Synthetic reconstructions. Vary uncertain health values instead of
    // treating one frame as a complete log or relying on minion IDs.
    static void CheckRanking()
    {
        var wish = new Minion("ULD_003", 3, 2);
        var wide = new Board(6, 8, 3, 24, 27,
            [wish, .. new[] {5,2,2,3,4,5}.Select(a => new Minion("ally",a,4,true))],
            [new("enemy",3,2,Damaged:true)]);
        var behind = new Board(3, 4, 5, 23, 30, [wish],
            [new("a",4,1),new("b",1,1),new("c",1,4),new("d",2,2),new("e",1,2),new("f",2,1)], Sites:1);
        var weapon = new Board(1, 4, 6, 39, 29, [wish],
            [new("guard",1,1,Taunt:true,Damaged:true)], EnemyWeapon:3);
        void Expect(Board board, params string[] expected)
        {
            var names = Names(board);
            Check(names.ToHashSet().SetEquals(expected), "offers: " + string.Join(" / ", names));
        }
        foreach (int life in new[] {26,27,30})
            Expect(wide with { EnemyLife = life }, "复仇之怒", "嗜血", "火球术");
        Expect(behind, "神圣新星", "海巨人", "军情七处特工");
        Expect(weapon, "暮光幼龙", "血帆海盗", "圣殿执行者");
        Check(!Names(weapon with { EnemyWeapon = 0 }).Contains("血帆海盗"), "no weapon");
        Check(!Names(weapon with { Hand = 1 }).Contains("暮光幼龙"), "small hand");
        Check(Predictor.Rank(behind).Single(c => c.Id == "EX1_586").Cost == 3, "giant includes Zephrys");
        Check(!Names(behind with { Enemies = behind.Enemies[1..] }).Contains("海巨人"), "location isn't a minion");
        Check(!Names(behind with { Mana = 2 }).Intersect(["海巨人","军情七处特工"]).Any(), "discount and Combo expire");
        Check(!Names(behind with { Sites = 6 }).Intersect(["海巨人","军情七处特工"]).Any(), "no room for a body");
        Check(!Names(behind with { Enemies = behind.Enemies.Select(m => m with { Shield = true }).ToArray() })
            .Contains("军情七处特工"), "shield blocks Combo damage");
        Check(!Names(wide with { Friends = wide.Friends.Select(m => m with { Ready = false }).ToArray() })
            .Contains("嗜血"), "no attackers");
        Check(!Names(wide with { EnemyImmune = true }).Contains("复仇之怒"), "immune hero");
    }

    static void CheckImages(Preview preview)
    {
        Exception failure = null;
        var ui = new Thread(() =>
        {
            try
            {
                var files = typeof(Hover).Assembly.GetManifestResourceNames()
                    .Where(n => n.StartsWith("Cards.") && n.EndsWith(".png")).ToArray();
                Check(files.Length == 65, "embedded card pool");
                foreach (var file in files)
                {
                    var image = Hover.CardImage(file[6..^4]);
                    Check(image.IsFrozen && image.PixelWidth == 256 && image.PixelHeight is 387 or 388, file);
                }
                var panel = Hover.Panel(preview);
                var cards = Predictor.Rank(preview.After);
                Check(panel.Children.Count == 3 && panel.Background == null, "transparent three-card panel");
                for (int i = 0; i < cards.Length; i++)
                    Check(panel.Children[i] is System.Windows.Controls.Image image &&
                        image.Source == Hover.CardImage(cards[i].Id), "only card images in prediction order");
            }
            catch (Exception e) { failure = e; }
        });
        ui.SetApartmentState(ApartmentState.STA);
        ui.Start();
        ui.Join();
        if (failure != null) throw new Exception("Card image verification failed", failure);
    }

    static void TestTail()
    {
        var dir = Directory.CreateTempSubdirectory("pisa-wish-");
        try
        {
            string file = Path.Combine(dir.FullName, "Power.log");
            string settings = Path.Combine(dir.FullName, "settings.json");
            File.WriteAllText(settings, JsonSerializer.Serialize(new { Folder = dir.FullName }));
            File.WriteAllLines(file, Scenario.Split('\n').Select(l => Prefix + l));
            var reader = new PowerLog(settings);
            Preview[] Read() => reader.Read([new HandCard("ULD_003", 1)], false);
            Check(Read().Single().After.Mana == 4, "read settings and log");
            File.AppendAllText(file, Prefix + "TAG_CHANGE Entity=24 tag=COST value=2");
            Check(Read().Single().After.Mana == 4, "partial line");
            File.AppendAllText(file, "\n");
            Check(Read().Single().After.Mana == 3, "complete line");
            File.AppendAllText(file, Prefix + "TAG_CHANGE Entity=24 tag=ZONE value=PLAY\n");
            Check(Read().Length == 0, "leave hand");
            File.WriteAllText(file, Prefix + "CREATE_GAME\n");
            Check(Read().Length == 0, "truncation");
        }
        finally { dir.Delete(true); }
    }

    public static void Replay(string logs)
    {
        int plays = 0, compared = 0, hits = 0;
        foreach (var path in Directory.EnumerateFiles(logs, "Power.log", SearchOption.AllDirectories))
        {
            var game = new Game();
            string[] predicted = [];
            List<string> actual = [];
            bool choosing = false;
            foreach (var line in File.ReadLines(path))
            {
                if (line.Contains(Prefix + "BLOCK_START BlockType=PLAY ") && line.Contains("cardId=ULD_003 "))
                {
                    plays++;
                    var pos = Regex.Match(line, @"zonePos=(\d+)").Groups[1].Value;
                    var preview = game.Simulate().FirstOrDefault(p => p.Position.ToString() == pos);
                    predicted = preview == null ? [] : Names(preview.After);
                    choosing = false;
                }
                game.Read(line);
                if (predicted.Length == 0 || !line.Contains("GameState.DebugPrintEntityChoices()")) continue;
                if (line.Contains("Source="))
                {
                    choosing = line.Contains("cardId=ULD_003 ");
                    actual.Clear();
                }
                if (!choosing || !line.Contains("Entities[")) continue;
                actual.Add(Regex.Match(line, @"entityName=(.*?) id=").Groups[1].Value);
                if (actual.Count != 3) continue;
                hits += predicted.Intersect(actual).Count();
                compared++;
                Console.WriteLine($"预测 {string.Join(" / ", predicted)}，实际 {string.Join(" / ", actual)}");
                predicted = [];
            }
        }
        Console.WriteLine($"Zephrys replay: {plays} plays, {compared} compared, {hits}/{3 * compared} matches");
    }
}
