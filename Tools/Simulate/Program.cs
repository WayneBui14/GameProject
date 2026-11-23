// Tools/Simulate/Program.cs
// Standalone .NET console app — chạy: dotnet run
// Giả lập 10.000 lượt quay gacha và 500 trận đấu tự động.
// In thống kê tỉ lệ thực tế và các thông số trung bình.
//
// Compile: dotnet run --project Tools/Simulate/Simulate.csproj

#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using CardGame.Core.Common;
using CardGame.Core.Gacha;
using CardGame.Core.Battle;
using CardGame.Data.Definitions;

// ═══════════════════════════════════════════════════════════════════════════
//  FIXTURE DATA (mirror của JSON — không cần parse file khi chạy standalone)
// ═══════════════════════════════════════════════════════════════════════════

static class Fixtures
{
    // ── 10 cards từ cards.json ────────────────────────────────────────────

    public static Dictionary<string, CardDef> Cards() => new()
    {
        ["card_001"] = new CardDef
        {
            Id = "card_001", Name = "Ignis Pup", Element = Element.Fire, Rarity = Rarity.N,
            BaseStats  = new BaseStats(220, 55, 20, 40),
            GrowthRate = new GrowthRate { Hp=12,Atk=4,Def=2,Spd=2 }, MaxLevel = 20,
            Skills = new List<SkillDef> { new() { Id="sk_ember",Name="Ember",Type="Active",Power=80 } }
        },
        ["card_002"] = new CardDef
        {
            Id = "card_002", Name = "Aqua Sprite", Element = Element.Water, Rarity = Rarity.N,
            BaseStats  = new BaseStats(200, 45, 30, 35),
            GrowthRate = new GrowthRate { Hp=10,Atk=3,Def=3,Spd=2 }, MaxLevel = 20,
            Skills = new List<SkillDef> { new() { Id="sk_bubble",Name="Bubble Shot",Type="Active",Power=75 } }
        },
        ["card_003"] = new CardDef
        {
            Id = "card_003", Name = "Leafy Scout", Element = Element.Nature, Rarity = Rarity.N,
            BaseStats  = new BaseStats(240, 40, 35, 30),
            GrowthRate = new GrowthRate { Hp=14,Atk=3,Def=3,Spd=1 }, MaxLevel = 20,
            Skills = new List<SkillDef>
            {
                new() { Id="sk_vine",Name="Vine Whip",Type="Active",Power=70,
                        Effect=new SkillEffect{Type="Slow",Chance=0.2,Duration=1,Percent=0.2,Stat="spd"} }
            }
        },
        ["card_004"] = new CardDef
        {
            Id = "card_004", Name = "Volcanox", Element = Element.Fire, Rarity = Rarity.R,
            BaseStats  = new BaseStats(310, 85, 30, 50),
            GrowthRate = new GrowthRate { Hp=16,Atk=6,Def=2,Spd=3 }, MaxLevel = 40,
            Skills = new List<SkillDef>
            {
                new() { Id="sk_flamethrower",Name="Flamethrower",Type="Active",Power=110,
                        Effect=new SkillEffect{Type="Burn",Chance=0.3,Duration=2,DotPercent=0.08} }
            }
        },
        ["card_005"] = new CardDef
        {
            Id = "card_005", Name = "Tidalfin", Element = Element.Water, Rarity = Rarity.R,
            BaseStats  = new BaseStats(290, 70, 50, 45),
            GrowthRate = new GrowthRate { Hp=15,Atk=5,Def=4,Spd=2 }, MaxLevel = 40,
            Skills = new List<SkillDef> { new() { Id="sk_tidal",Name="Tidal Wave",Type="Active",Power=100 } }
        },
        ["card_006"] = new CardDef
        {
            Id = "card_006", Name = "Thornback", Element = Element.Nature, Rarity = Rarity.R,
            BaseStats  = new BaseStats(350, 65, 60, 25),
            GrowthRate = new GrowthRate { Hp=18,Atk=4,Def=5,Spd=1 }, MaxLevel = 40,
            Skills = new List<SkillDef>
            {
                new() { Id="sk_thorn",Name="Thorn Armor",Type="Active",Power=0,
                        Effect=new SkillEffect{Type="Reflect",Chance=1.0,Duration=2,Percent=0.3} }
            }
        },
        ["card_007"] = new CardDef
        {
            Id = "card_007", Name = "Lunarex", Element = Element.Light, Rarity = Rarity.SR,
            BaseStats  = new BaseStats(420, 110, 55, 70),
            GrowthRate = new GrowthRate { Hp=20,Atk=7,Def=4,Spd=4 }, MaxLevel = 60,
            Skills = new List<SkillDef>
            {
                new() { Id="sk_holy",Name="Holy Beam",Type="Active",Power=130,
                        Effect=new SkillEffect{Type="Blind",Chance=0.4,Duration=1} }
            }
        },
        ["card_008"] = new CardDef
        {
            Id = "card_008", Name = "Shadowmaw", Element = Element.Dark, Rarity = Rarity.SR,
            BaseStats  = new BaseStats(400, 120, 40, 80),
            GrowthRate = new GrowthRate { Hp=18,Atk=8,Def=3,Spd=5 }, MaxLevel = 60,
            Skills = new List<SkillDef>
            {
                new() { Id="sk_darkclaw",Name="Dark Claw",Type="Active",Power=120,
                        Effect=new SkillEffect{Type="Lifesteal",Chance=0.2,Duration=0} }
            }
        },
        ["card_009"] = new CardDef
        {
            Id = "card_009", Name = "Stormcaller Ryu", Element = Element.Neutral, Rarity = Rarity.SSR,
            BaseStats  = new BaseStats(560, 150, 80, 90),
            GrowthRate = new GrowthRate { Hp=25,Atk=10,Def=5,Spd=5 }, MaxLevel = 80,
            Skills = new List<SkillDef>
            {
                new() { Id="sk_thunder",Name="Thunder Strike",Type="Active",Power=140,
                        Effect=new SkillEffect{Type="Paralyze",Chance=0.35,Duration=1} }
            }
        },
        ["card_010"] = new CardDef
        {
            Id = "card_010", Name = "Emberlord Kairos", Element = Element.Fire, Rarity = Rarity.UR,
            BaseStats  = new BaseStats(750, 200, 100, 100),
            GrowthRate = new GrowthRate { Hp=35,Atk=14,Def=7,Spd=6 }, MaxLevel = 100,
            Skills = new List<SkillDef>
            {
                new() { Id="sk_inferno",Name="Inferno",Type="Active",Power=180,
                        Effect=new SkillEffect{Type="Burn",Chance=0.6,Duration=3,DotPercent=0.1} }
            }
        }
    };

    // ── Standard pool (mirror của gacha_pools.json) ───────────────────────

    public static GachaPoolDef StandardPool() => new GachaPoolDef
    {
        Id       = "pool_standard",
        Name     = "Standard Banner",
        Type     = "Permanent",
        IsActive = true,
        RateTable = new List<GachaRateEntry>
        {
            new() { Rarity = Rarity.N,   BaseRate = 0.60 },
            new() { Rarity = Rarity.R,   BaseRate = 0.25 },
            new() { Rarity = Rarity.SR,  BaseRate = 0.10 },
            new() { Rarity = Rarity.SSR, BaseRate = 0.04 },
            new() { Rarity = Rarity.UR,  BaseRate = 0.01 }
        },
        CardPool = new Dictionary<Rarity, List<string>>
        {
            [Rarity.N]   = new() { "card_001", "card_002", "card_003" },
            [Rarity.R]   = new() { "card_004", "card_005", "card_006" },
            [Rarity.SR]  = new() { "card_007", "card_008" },
            [Rarity.SSR] = new() { "card_009" },
            [Rarity.UR]  = new() { "card_010" }
        },
        Guarantees      = new List<GachaGuaranteeDef>
        {
            new() { Type="FirstTimePull", TriggerCondition="firstTenPull",
                    GuaranteedMinRarity=Rarity.SR }
        },
        PityCounterKey  = "pity_standard",
        MaxUsage        = 0
    };
}

// ═══════════════════════════════════════════════════════════════════════════
//  GACHA SIMULATION
// ═══════════════════════════════════════════════════════════════════════════

static class GachaSimulator
{
    public static void Run(int totalPulls, int seed = 42)
    {
        Console.WriteLine("╔══════════════════════════════════════════════════╗");
        Console.WriteLine($"║  GACHA SIMULATION  —  {totalPulls:N0} pulls  (seed={seed})  ║");
        Console.WriteLine("╚══════════════════════════════════════════════════╝");

        var rng     = new RngService(seed);
        var gacha   = new GachaSystem(rng, new PityConfig());
        var catalog = Fixtures.Cards();
        var pool    = Fixtures.StandardPool();
        var state   = new PityState(pool.Id);

        // Counters
        var rarityCounts  = new Dictionary<Rarity, int>
        {
            [Rarity.N]   = 0, [Rarity.R] = 0, [Rarity.SR] = 0,
            [Rarity.SSR] = 0, [Rarity.UR] = 0
        };
        var pityTypeCounts = new Dictionary<PityTriggerType, int>
        {
            [PityTriggerType.None]      = 0,
            [PityTriggerType.SoftPity]  = 0,
            [PityTriggerType.HardPity]  = 0,
            [PityTriggerType.UrPity]    = 0,
            [PityTriggerType.Guarantee] = 0
        };

        var ssrPullNumbers   = new List<int>();   // pull number khi SSR+ rơi
        var urPullNumbers    = new List<int>();    // pull number khi UR rơi
        int consecutiveDry   = 0;
        int maxDryStreak     = 0;                 // longest streak không có SR+
        int totalPullsDone   = 0;

        // Simulate theo batch 10-pull
        int batches = totalPulls / 10;

        for (int b = 0; b < batches; b++)
        {
            var result = gacha.PullTen(pool, catalog, state);
            if (!result.IsOk)
            {
                Console.WriteLine($"ERROR: {result.Error}");
                return;
            }

            state = result.Value.NewPityState;

            foreach (var pull in result.Value.Pulls)
            {
                totalPullsDone++;
                rarityCounts[pull.Card.Rarity]++;
                pityTypeCounts[pull.PityType]++;

                if (pull.Card.Rarity >= Rarity.SR)
                {
                    ssrPullNumbers.Add(totalPullsDone);
                    consecutiveDry = 0;
                }
                else
                {
                    consecutiveDry++;
                    maxDryStreak = Math.Max(maxDryStreak, consecutiveDry);
                }

                if (pull.Card.Rarity == Rarity.UR)
                    urPullNumbers.Add(totalPullsDone);
            }
        }

        // ── Print Results ──────────────────────────────────────────────────

        Console.WriteLine($"\n📊  Rarity Distribution  (expected vs actual)");
        Console.WriteLine($"{"Rarity",-8}  {"Expected%",9}  {"Actual%",9}  {"Count",8}");
        Console.WriteLine(new string('─', 44));

        var expectedRates = pool.RateTable.ToDictionary(e => e.Rarity, e => e.BaseRate);
        foreach (var r in new[] { Rarity.UR, Rarity.SSR, Rarity.SR, Rarity.R, Rarity.N })
        {
            double expected = expectedRates.GetValueOrDefault(r, 0) * 100;
            double actual   = rarityCounts[r] * 100.0 / totalPullsDone;
            Console.WriteLine($"{r,-8}  {expected,8:F2}%  {actual,8:F2}%  {rarityCounts[r],8:N0}");
        }

        Console.WriteLine($"\n🎯  Pity Trigger Breakdown");
        Console.WriteLine($"{"Type",-14}  {"Count",8}  {"Rate%",8}");
        Console.WriteLine(new string('─', 36));
        foreach (var kv in pityTypeCounts)
        {
            double rate = kv.Value * 100.0 / totalPullsDone;
            Console.WriteLine($"{kv.Key,-14}  {kv.Value,8:N0}  {rate,8:F2}%");
        }

        Console.WriteLine($"\n📈  Pity Statistics");
        if (ssrPullNumbers.Count > 1)
        {
            var gaps = new List<int>();
            for (int i = 1; i < ssrPullNumbers.Count; i++)
                gaps.Add(ssrPullNumbers[i] - ssrPullNumbers[i - 1]);

            Console.WriteLine($"  SR+ total obtained   : {ssrPullNumbers.Count:N0}");
            Console.WriteLine($"  UR total obtained    : {urPullNumbers.Count:N0}");
            Console.WriteLine($"  Avg pulls between SR+: {gaps.Average():F1}  (expected ≈ {1.0 / 0.15:F1})");
            Console.WriteLine($"  Max pulls between SR+: {gaps.Max()}");
            Console.WriteLine($"  Min pulls between SR+: {gaps.Min()}");
        }

        if (urPullNumbers.Count > 1)
        {
            var urGaps = new List<int>();
            for (int i = 1; i < urPullNumbers.Count; i++)
                urGaps.Add(urPullNumbers[i] - urPullNumbers[i - 1]);
            Console.WriteLine($"  Avg pulls between UR : {urGaps.Average():F1}  (expected ≈ {1.0 / 0.01:F1})");
        }

        Console.WriteLine($"  Longest dry streak   : {maxDryStreak} pulls without SR+");
        Console.WriteLine($"  Total pulls done     : {totalPullsDone:N0}");
        Console.WriteLine();
    }
}

// ═══════════════════════════════════════════════════════════════════════════
//  BATTLE SIMULATION
// ═══════════════════════════════════════════════════════════════════════════

static class BattleSimulator
{
    public static void Run(int totalBattles, int seed = 99)
    {
        Console.WriteLine("╔═══════════════════════════════════════════════════╗");
        Console.WriteLine($"║  BATTLE SIMULATION  —  {totalBattles} battles  (seed={seed})  ║");
        Console.WriteLine("╚═══════════════════════════════════════════════════╝");

        var rng     = new RngService(seed);
        var engine  = new BattleEngine(rng);
        var catalog = Fixtures.Cards();

        // Thống kê
        int playerWins  = 0;
        int playerLoses = 0;
        int draws       = 0;
        var roundCounts = new List<int>();
        var turnCounts  = new List<int>();
        var eventCounts = new List<int>();

        var matchups = new (string playerCard, string enemyCard)[]
        {
            // Fire vs Nature (Fire có lợi)
            ("card_004", "card_003"),
            // Water vs Fire (Water có lợi)
            ("card_005", "card_001"),
            // SR vs N (SR chắc thắng)
            ("card_007", "card_002"),
            // SSR vs SR (SSR mạnh hơn)
            ("card_009", "card_008"),
            // Mirror (cùng card — kết quả phụ thuộc RNG)
            ("card_004", "card_004"),
        };

        var matchupStats = matchups.ToDictionary(
            m => $"{catalog[m.playerCard].Name} vs {catalog[m.enemyCard].Name}",
            _ => (wins: 0, losses: 0, draws: 0, totalRounds: 0, count: 0)
        );

        for (int i = 0; i < totalBattles; i++)
        {
            // Chọn matchup theo vòng
            var (pId, eId) = matchups[i % matchups.Length];
            var pDef = catalog[pId];
            var eDef = catalog[eId];

            var pCard = BattleCard.FromDef(pDef, level: 10, Side.Player);
            var eCard = BattleCard.FromDef(eDef, level: 10, Side.Enemy);

            var config = new BattleConfig
            {
                PlayerCards = new List<BattleCard> { pCard },
                EnemyCards  = new List<BattleCard> { eCard },
                MaxRounds   = 50
            };

            var result = engine.Run(config);

            if (!result.IsSuccess)
            {
                Console.WriteLine($"Battle {i} FAILED: {result.FailReason}");
                continue;
            }

            // Tổng thể
            switch (result.Outcome)
            {
                case BattleOutcome.PlayerWin:  playerWins++;  break;
                case BattleOutcome.PlayerLose: playerLoses++; break;
                case BattleOutcome.Draw:       draws++;       break;
            }

            roundCounts.Add(result.TotalRounds);
            turnCounts.Add(result.TotalTurns);
            eventCounts.Add(result.EventCount);

            // Per-matchup
            string key = $"{pDef.Name} vs {eDef.Name}";
            var ms = matchupStats[key];
            ms.count++;
            ms.totalRounds += result.TotalRounds;
            if (result.Outcome == BattleOutcome.PlayerWin)  ms.wins++;
            if (result.Outcome == BattleOutcome.PlayerLose) ms.losses++;
            if (result.Outcome == BattleOutcome.Draw)       ms.draws++;
            matchupStats[key] = ms;
        }

        // ── Print Overall ──────────────────────────────────────────────────

        Console.WriteLine($"\n⚔️   Overall Results ({totalBattles} battles)");
        Console.WriteLine($"  Player Win  : {playerWins,5}  ({playerWins*100.0/totalBattles:F1}%)");
        Console.WriteLine($"  Player Lose : {playerLoses,5}  ({playerLoses*100.0/totalBattles:F1}%)");
        Console.WriteLine($"  Draw        : {draws,5}  ({draws*100.0/totalBattles:F1}%)");

        Console.WriteLine($"\n⏱️   Battle Length");
        Console.WriteLine($"  Avg rounds per battle : {roundCounts.Average():F2}");
        Console.WriteLine($"  Max rounds            : {roundCounts.Max()}");
        Console.WriteLine($"  Min rounds            : {roundCounts.Min()}");
        Console.WriteLine($"  Avg turns per battle  : {turnCounts.Average():F2}");
        Console.WriteLine($"  Avg events per battle : {eventCounts.Average():F1}  (UI animation frames)");

        // ── Print Per-Matchup ──────────────────────────────────────────────

        Console.WriteLine($"\n🗡️   Per-Matchup Breakdown");
        Console.WriteLine($"{"Matchup",-35}  {"Played",6}  {"W%",6}  {"L%",6}  {"D%",5}  {"AvgRnd",7}");
        Console.WriteLine(new string('─', 72));

        foreach (var (name, ms) in matchupStats)
        {
            if (ms.count == 0) continue;
            Console.WriteLine($"{name,-35}  {ms.count,6}  " +
                              $"{ms.wins*100.0/ms.count,6:F1}  " +
                              $"{ms.losses*100.0/ms.count,6:F1}  " +
                              $"{ms.draws*100.0/ms.count,5:F1}  " +
                              $"{ms.totalRounds/(double)ms.count,7:F1}");
        }

        // ── Print Sample Battle Transcript ────────────────────────────────
        Console.WriteLine("\n📜  Sample Battle Transcript (1 battle, verbose)");
        PrintSampleBattle(engine, catalog);
        Console.WriteLine();
    }

    private static void PrintSampleBattle(BattleEngine engine, Dictionary<string, CardDef> catalog)
    {
        var rng = new RngService(777);
        var eng = new BattleEngine(rng);

        var pCard = BattleCard.FromDef(catalog["card_009"], 15, Side.Player, "player_ryu");
        var eCard = BattleCard.FromDef(catalog["card_007"], 10, Side.Enemy,  "enemy_lunarex");

        var result = eng.Run(new BattleConfig
        {
            PlayerCards = new() { pCard },
            EnemyCards  = new() { eCard },
            MaxRounds   = 30
        });

        int printLimit = 0;
        foreach (var ev in result.Events)
        {
            if (printLimit++ > 40) { Console.WriteLine("  ... (truncated)"); break; }

            string line = ev switch
            {
                RoundStartEvent  r => $"\n  ═══ Round {r.RoundNumber} — Order: [{string.Join(", ", r.TurnOrder)}]",
                TurnStartEvent   t => $"  [{t.CardName} | HP {t.CurrentHp}/{t.MaxHp}] Turn Start",
                AttackEvent      a => $"    ➤ {a.SkillName} → {a.TargetId}",
                DamageEvent      d => $"    💥 DMG {d.FinalDamage}{(d.IsCrit ? " CRIT!" : "")} " +
                                      $"(×{d.ElementMultiplier:F2})  HP {d.TargetHpAfter}/{d.TargetHpMax}",
                StatusAppliedEvent s => $"    ✦  {s.Type} applied to {s.TargetId} ({s.Duration} turns)",
                StatusTickEvent  st => $"    🔥 {st.Type} tick — {st.TargetId} takes {st.Damage}",
                StatusExpiredEvent x => $"    ✓  {x.Type} expired on {x.TargetId}",
                CardDefeatedEvent  d => $"  ★  {d.CardName} [{d.CardSide}] DEFEATED",
                BattleEndEvent   e  => $"\n  ══ BATTLE END: {e.Outcome} — {e.Reason} " +
                                       $"({e.TotalRounds} rounds, {e.TotalEvents} events) ══",
                ParalyzeSkipEvent p => $"    ⚡ {p.CardName} paralyzed — skips turn",
                _                   => $"    [event: {ev.GetType().Name}]"
            };
            Console.WriteLine(line);
        }
    }
}

// ═══════════════════════════════════════════════════════════════════════════
//  ENTRY POINT
// ═══════════════════════════════════════════════════════════════════════════

internal static class Program
{
    static void Main(string[] args)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        Console.WriteLine("╔══════════════════════════════════════════════════════╗");
        Console.WriteLine("║       CardGame Core Simulator — Pokiwar-style        ║");
        Console.WriteLine("╚══════════════════════════════════════════════════════╝");
        Console.WriteLine();

        GachaSimulator.Run(totalPulls: 10_000, seed: 42);
        Console.WriteLine(new string('═', 54));
        Console.WriteLine();
        BattleSimulator.Run(totalBattles: 500, seed: 99);

        Console.WriteLine("╔══════════════════════════════════════════════════════╗");
        Console.WriteLine("║                   Simulation Done                    ║");
        Console.WriteLine("╚══════════════════════════════════════════════════════╝");
    }
}
