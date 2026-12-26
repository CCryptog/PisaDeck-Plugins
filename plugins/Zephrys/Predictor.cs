namespace Zephrys;

internal sealed record Wish(string Id, string Name, int Cost);

internal static class Predictor
{
    // Keep distinct ways to solve the same board. A second clear, for
    // example, is less useful when it kills the same minions as the first.
    static string Role(string id) => id switch
    {
        "EX1_129" or "CS2_093" or "CS1_112" or "EX1_259" or "CS2_062" or "CS2_032" => "sweep",
        "CS2_011" or "CS2_046" or "CS2_039" or "EX1_587" or "CS2_087" or "CS2_092" => "attack",
        "DS1_185" or "EX1_238" or "EX1_308" or "CS2_024" or "EX1_124" or "EX1_241"
            or "CS2_029" or "EX1_624" or "EX1_279" => "burn",
        _ => id
    };

    // Heuristics for common Legacy offers. Only the simulated post-play
    // snapshot is available here, never the Discover log or hidden cards.
    public static Wish[] Rank(Board b)
    {
        var scores = new Dictionary<string, (Wish Card, int Score)>();
        var ready = b.Friends.Where(m => m.Ready).ToArray();
        int open = 7 - b.Friends.Length - b.Sites;
        int power = b.Friends.Sum(m => m.SpellPower);
        int attack = ready.Sum(m => m.Attack) + (b.HeroReady ? b.HeroAttack : 0);
        int incoming = b.Enemies.Sum(m => m.Attack) + b.EnemyWeapon;
        int guards = b.Enemies.Count(m => m.Taunt);
        int next = Math.Max(b.Mana, b.MaxMana < 10 ? b.MaxMana + 1 : b.MaxMana);
        bool danger = incoming >= b.Life || b.Life <= 10;

        void Offer(Wish card, int score, bool body = false, bool lethal = false)
        {
            int cost = card.Cost;
            if (cost > next || (body && open <= 0)) return;
            if (cost > b.Mana) score -= b.Mana switch { 0 => 6, 1 => 18, _ => 32 };
            else if (lethal && !b.EnemyImmune) score += 1000;
            // Spending the last mana matters less for burn than actual damage.
            else if (cost == b.Mana) score += Role(card.Id) == "burn" ? 3 : 7;
            if (!scores.TryGetValue(card.Id, out var old) || old.Score < score)
                scores[card.Id] = (card, score);
        }

        // Targeted damage bypasses Taunt. Attack buffs require an attacker.
        int gap = b.EnemyLife - (guards == 0 ? attack : 0);
        void Burn(Wish card, int damage)
        {
            if (b.EnemyImmune) return;
            int dealt = damage + power;
            bool exact = gap > 0 && gap <= dealt;
            if (exact || gap <= dealt + 4)
                Offer(card, 66 + dealt * 3 - card.Cost, lethal:exact);
        }
        Burn(new("DS1_185", "奥术射击", 1), 2);
        Burn(new("EX1_238", "闪电箭", 1), 3);
        Burn(new("EX1_308", "灵魂之火", 1), 4);
        Burn(new("CS2_024", "寒冰箭", 2), 3);
        Burn(new("EX1_124", "刺骨", 2), 4);
        Burn(new("EX1_241", "熔岩爆裂", 3), 5);
        Burn(new("CS2_029", "火球术", 4), 6);
        Burn(new("EX1_624", "神圣之火", 6), 5);
        Burn(new("EX1_279", "炎爆术", 10), 10);
        // Each shield absorbs one missile. Never count the random split as
        // guaranteed face damage if a minion can absorb it indefinitely.
        int missiles = 8 + power;
        int absorbed = b.Enemies.Sum(m => Math.Max(0, m.Health) + (m.Shield ? 1 : 0));
        if (!b.EnemyImmune && gap > 0 && gap <= missiles + 4 && absorbed <= missiles)
            Offer(new("EX1_384", "复仇之怒", 6), 91 - absorbed,
                lethal:gap <= missiles - absorbed && b.Enemies.All(m => m.Targetable && !m.Deathrattle));

        if (guards == 0 && gap > 0 && !b.EnemyImmune)
        {
            int extra = ready.Where(m => !m.Windfury).Select(m => m.Attack).DefaultIfEmpty().Max();
            if (extra >= gap)
            {
                Offer(new("CS2_039", "风怒", 2), 85 + extra * 4, lethal:true);
                Offer(new("EX1_587", "风语者", 4), 89 + extra * 4, body:true, lethal:true);
            }
            int roar = 2 * (ready.Length + (b.HeroReady ? 1 : 0));
            if (roar >= gap) Offer(new("CS2_011", "野蛮咆哮", 3), 81 + roar * 4, lethal:true);
            if (ready.Length * 3 >= gap) Offer(new("CS2_046", "嗜血", 5), 81 + ready.Length * 12, lethal:true);
            if (ready.Length > 0)
            {
                Offer(new("CS2_087", "力量祝福", 1), 42, lethal:gap <= 3);
                Offer(new("CS2_092", "王者祝福", 4), 45, lethal:gap <= 4);
            }
            if (b.HeroReady && b.Weapon == 0)
                Offer(new("CS2_112", "奥金斧", 5), 43, lethal:gap <= 5);
        }

        if (b.Secrets > 0)
        {
            Offer(new("EX1_544", "照明弹", 1), 124);
            Offer(new("EX1_186", "军情七处渗透者", 4), 88, body:true);
        }
        if (b.EnemyWeapon > 0)
        {
            if (b.Mana == 1)
                Offer(new("NEW1_025", "血帆海盗", 1), 75 + 4 * b.EnemyWeapon, body:true);
            else
            {
                Offer(new("EX1_066", "酸性沼泽软泥怪", 2), 93 + 4 * b.EnemyWeapon, body:true);
                Offer(new("EX1_558", "哈里森·琼斯", 5), 98 + 4 * b.EnemyWeapon, body:true);
            }
        }
        if (danger)
        {
            Offer(new("CS2_089", "圣光术", 2), 77);
            Offer(new("CS2_007", "治疗之触", 3), 86);
            Offer(new("EX1_354", "圣疗术", 6), 97);
            Offer(new("CS2_179", "森金持盾卫士", 4), 68, body:true);
            Offer(new("EX1_383", "提里奥·弗丁", 8), 94, body:true);
            if (b.Enemies.Length >= 2) Offer(new("CS2_026", "冰霜新星", 3), 92);
        }

        bool through = guards > 0 && attack >= b.EnemyLife;
        // Playing Zephrys activates Combo this turn. Battlecry damage
        // doesn't benefit from Spell Damage or work on the following turn.
        if (b.Mana >= 3)
        {
            bool face = !b.EnemyImmune && gap is > 0 and <= 3;
            var targets = b.Enemies.Where(m => m.Targetable && !m.Shield && m.Health <= 3).ToArray();
            if (face || targets.Length > 0)
                Offer(new("EX1_134", "军情七处特工", 3),
                    82 + 3 * targets.Select(m => m.Attack).DefaultIfEmpty().Max(), body:true,
                    lethal:face || (through && guards == 1 && targets.Any(m => m.Taunt)));
        }

        if (guards > 0 || b.Enemies.Any(m => m.Deathrattle))
            Offer(new("EX1_626", "群体驱散", 4), 64 + 10 * guards, lethal:through);
        foreach (var m in b.Enemies.Where(m => m.Targetable))
        {
            bool unblock = through && guards == 1 && m.Taunt;
            int threat = Math.Min(50, m.Attack * 2 + m.Health) + (m.Taunt ? 5 : 0);
            if (m.Taunt || m.Deathrattle || m.Shield)
            {
                Offer(new("EX1_332", "沉默", 0), 50 + threat / 2, lethal:unblock);
                Offer(new("EX1_245", "大地震击", 1), 54 + threat / 2, lethal:unblock);
            }
            if (m.Health <= 2 + power && !m.Shield && !m.Damaged)
                Offer(new("CS2_072", "背刺", 0), 80 + threat, lethal:unblock);
            if (!m.Shield && m.Health <= 3 + power)
                Offer(new("CS2_024", "寒冰箭", 2), 62 + threat, lethal:unblock);
            if (m.Attack <= 3) Offer(new("CS2_234", "暗言术：痛", 2), 61 + threat, lethal:unblock);
            if (m.Attack >= 5) Offer(new("EX1_622", "暗言术：灭", 2), 77 + threat, lethal:unblock);
            if (m.Attack >= 4 || m.Health >= 4 || m.Deathrattle || m.Taunt)
            {
                int transform = 62 + threat + (m.Deathrattle ? 36 : 0);
                Offer(new("EX1_246", "妖术", 3), transform);
                Offer(new("CS2_022", "变形术", 4), transform + 2, lethal:unblock);
                Offer(new("EX1_198", "娜塔莉·塞林", 7), 67 + threat + m.Attack * 2, body:true, lethal:unblock);
                Offer(new("CS1_113", "精神控制", 9), 69 + threat, body:true, lethal:unblock);
            }
        }

        if (b.Enemies.Length >= 2)
        {
            int high = b.Enemies.Count(m => m.Attack >= 5);
            int loss = b.Friends.Count(m => m.Attack >= 5);
            if (high > 0) Offer(new("EX1_197", "暗言术：毁", 4), 67 + 22 * (high - loss));
            void Sweep(Wish card, int damage, bool symmetric = false, int bonus = 0)
            {
                int kills = b.Enemies.Count(m => !m.Shield && m.Health <= damage + power);
                if (kills < 2) return;
                int penalty = symmetric ? b.Friends.Count(m => !m.Shield && m.Health <= damage + power) * 11 : 0;
                Offer(card, 58 + kills * 16 - penalty - card.Cost + bonus);
            }
            Sweep(new("EX1_129", "刀扇", 2), 1);
            Sweep(new("CS2_093", "奉献", 3), 2);
            int wounded = b.Friends.Count(m => m.Damaged) + (b.Life < 30 ? 1 : 0);
            Sweep(new("CS1_112", "神圣新星", 3), 2, bonus:1 + 3 * wounded);
            Sweep(new("EX1_259", "闪电风暴", 3), 3, bonus:-4);
            if (b.Life > 3 + power) Sweep(new("CS2_062", "地狱烈焰", 3), 3, true);
            Sweep(new("CS2_032", "烈焰风暴", 7), 5);
            if (incoming > attack || b.Enemies.Length > b.Friends.Length)
            {
                int swing = Math.Min(44, incoming - b.Friends.Sum(m => m.Attack))
                    + 3 * Math.Max(0, b.Enemies.Length - 3);
                Offer(new("EX1_407", "绝命乱斗", 5), 76 + swing);
                Offer(new("EX1_312", "扭曲虚空", 8), 84 + swing);
                Offer(new("NEW1_030", "死亡之翼", 10), 104 + swing - b.Hand * 2, body:true);
            }
        }

        // Locations occupy a slot but don't discount Sea Giant. Only
        // rely on this discount while the current board still exists.
        int giant = Math.Max(0, 10 - b.Friends.Length - b.Enemies.Length);
        if (giant <= b.Mana)
            Offer(new("EX1_586", "海巨人", giant), 77 + (8 - giant) * 6, body:true);

        // When little mana remains, consider a strong next-turn body.
        // Count cards left after playing the discovered Drake itself.
        if (b.Hand >= 4)
            Offer(new("EX1_043", "暮光幼龙", 4), 71 + b.Hand * 4, body:true);
        if (b.Friends.Any(m => m.Health <= 3 && m.Attack >= 3))
            Offer(new("EX1_623", "圣殿执行者", 5), 78 + (next == 5 ? 10 : 0), body:true);

        // Develop on curve or plan the next turn when no mana remains.
        if (b.MaxMana < 9) Offer(new("CS2_013", "野性成长", 2), 74 - 4 * b.MaxMana);
        Offer(new("NEW1_031", "动物伙伴", 3), 61, body:true);
        Offer(new("EX1_189", "光明之翼", 2), 59, body:true);
        Offer(new("EX1_160", "野性之力", 2), 40 + b.Friends.Length * 5);
        Offer(new("CS2_009", "野性印记", 2), 39);
        Offer(new("CS2_004", "真言术：盾", 1), 47);
        Offer(new("CS2_023", "奥术智慧", 3), 60 - b.Hand * 3);
        Offer(new("CS2_077", "疾跑", 5), 66 - b.Hand * 4);
        Offer(new("EX1_093", "阿古斯防御者", 4), b.Friends.Length >= 2 ? 62 : 38, body:true);
        Offer(new("EX1_250", "土元素", 5), 59, body:true);
        Offer(new("CS2_042", "火元素", 6), 60, body:true);
        Offer(new("EX1_383", "提里奥·弗丁", 8), 73, body:true);
        Offer(new("EX1_323", "加拉克苏斯大王", 8), 70);
        Offer(new("EX1_572", "伊瑟拉", 9), 65, body:true);
        Offer(new("CS2_087", "力量祝福", 1), 25);
        Offer(new("DS1_185", "奥术射击", 1), 21);
        Offer(new("EX1_308", "灵魂之火", 1), 19);
        var ranked = scores.Values.OrderByDescending(x => x.Score).ThenBy(x => x.Card.Cost)
            .Select(x => x.Card).ToArray();
        return ranked.DistinctBy(c => Role(c.Id)).Concat(ranked).DistinctBy(c => c.Id).Take(3).ToArray();
    }
}
