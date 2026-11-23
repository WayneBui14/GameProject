// Core/Battle/BattleEngine.cs
// Pure C# — NO UnityEngine dependency.
//
// Kiến trúc:
//   BattleEngine.Run(config) → BattleResult { CombatEvent[] }
//
// CombatEvent[] là "danh sách kịch bản" — UI replay theo thứ tự để diễn hoạt.
// Core không biết UI tồn tại; nó chỉ tạo ra sự kiện.
//
// Luồng mỗi lượt:
//   1. Xác định thứ tự theo SPD (cao trước)
//   2. Mỗi actor: xử lý status ticks → chọn skill → tính damage → áp effect
//   3. Kiểm tra win/lose sau mỗi action

using System;
using System.Collections.Generic;
using System.Linq;
using CardGame.Core.Common;
using CardGame.Data.Definitions;

namespace CardGame.Core.Battle
{
    // ── Enums ──────────────────────────────────────────────────────────────

    public enum BattleOutcome { None, PlayerWin, PlayerLose, Draw }
    public enum Side          { Player, Enemy }

    public enum StatusType
    {
        None,
        Burn,       // DoT % maxHp/lượt
        Poison,     // DoT flat/lượt
        Slow,       // SPD giảm %
        Paralyze,   // 50% chance bỏ lượt
        Blind,      // 40% miss
        DefDown,    // DEF giảm %
        AtkDown,    // ATK giảm %
        AtkUp,      // ATK tăng %
        DefUp,      // DEF tăng %
        SpdUp,      // SPD tăng %
        Reflect,    // Phản % sát thương nhận
        Lifesteal   // Hút máu (xử lý trong damage formula)
    }

    // ── Status Effect Instance ─────────────────────────────────────────────

    public class StatusEffect
    {
        public StatusType Type;
        public int        RemainingTurns;
        public double     Magnitude;      // % hoặc flat value tùy Type
        public string     SourceCardId;   // Card gây ra effect

        public StatusEffect(StatusType type, int turns, double magnitude, string sourceId)
        {
            Type            = type;
            RemainingTurns  = turns;
            Magnitude       = magnitude;
            SourceCardId    = sourceId;
        }

        public StatusEffect Clone() => new StatusEffect(Type, RemainingTurns, Magnitude, SourceCardId);
    }

    // ── Runtime Card State ─────────────────────────────────────────────────

    public class BattleCard
    {
        public string             Id;          // Unique trong trận (instance id hoặc "enemy_xxx")
        public string             Name;
        public CardDef            Def;
        public int                Level;
        public Side               Side;
        public int                CurrentHp;
        public int                MaxHp;
        public List<StatusEffect> Statuses     = new();
        public bool               IsDefeated   => CurrentHp <= 0;

        // Computed stats (base + buff/debuff)
        public int EffectiveAtk => ApplyStatMod(Def.StatsAtLevel(Level).Atk, StatusType.AtkUp, StatusType.AtkDown);
        public int EffectiveDef => ApplyStatMod(Def.StatsAtLevel(Level).Def, StatusType.DefUp, StatusType.DefDown);
        public int EffectiveSpd => ApplyStatMod(Def.StatsAtLevel(Level).Spd, StatusType.SpdUp, StatusType.Slow);

        private int ApplyStatMod(int baseStat, StatusType upType, StatusType downType)
        {
            double mult = 1.0;
            foreach (var s in Statuses)
            {
                if (s.Type == upType)   mult += s.Magnitude;
                if (s.Type == downType) mult -= s.Magnitude;
            }
            return Math.Max(1, (int)(baseStat * mult));
        }

        public bool HasStatus(StatusType t) => Statuses.Any(s => s.Type == t);

        public void TakeDamage(int dmg)
        {
            CurrentHp = Math.Max(0, CurrentHp - dmg);
        }

        public void Heal(int amount)
        {
            CurrentHp = Math.Min(MaxHp, CurrentHp + amount);
        }

        public static BattleCard FromDef(CardDef def, int level, Side side, string id = null)
        {
            var stats = def.StatsAtLevel(level);
            return new BattleCard
            {
                Id        = id ?? $"{def.Id}_{Guid.NewGuid():N}"[..20],
                Name      = def.Name,
                Def       = def,
                Level     = level,
                Side      = side,
                MaxHp     = stats.Hp,
                CurrentHp = stats.Hp
            };
        }
    }

    // ── Combat Events (UI reads these to animate) ──────────────────────────

    public abstract class CombatEvent
    {
        public int    GlobalTurn;      // Thứ tự sự kiện trong toàn bộ trận (tăng dần)
        public int    RoundNumber;     // Vòng (round) hiện tại
        public string ActorId;         // Card thực hiện hành động
    }

    /// <summary>Báo hiệu bắt đầu round mới.</summary>
    public class RoundStartEvent : CombatEvent
    {
        public List<string> TurnOrder; // ID các card theo thứ tự SPD
    }

    /// <summary>Hiển thị card đang chuẩn bị hành động.</summary>
    public class TurnStartEvent : CombatEvent
    {
        public string CardName;
        public Side   CardSide;
        public int    CurrentHp;
        public int    MaxHp;
    }

    /// <summary>Status tick — DoT damage / debuff reminder.</summary>
    public class StatusTickEvent : CombatEvent
    {
        public StatusType Type;
        public int        Damage;       // 0 nếu không gây sát thương
        public int        RemainingTurns;
        public string     TargetId;
    }

    /// <summary>Status effect hết hạn.</summary>
    public class StatusExpiredEvent : CombatEvent
    {
        public StatusType Type;
        public string     TargetId;
    }

    /// <summary>Card bị Paralyze — bỏ lượt.</summary>
    public class ParalyzeSkipEvent : CombatEvent
    {
        public string CardName;
    }

    /// <summary>Card thực hiện skill.</summary>
    public class AttackEvent : CombatEvent
    {
        public string SkillId;
        public string SkillName;
        public string TargetId;
        public int    BasePower;
    }

    /// <summary>Tính toán sát thương hoàn chỉnh cho 1 đòn đánh.</summary>
    public class DamageEvent : CombatEvent
    {
        public string TargetId;
        public int    RawDamage;           // Trước khi giảm bởi DEF
        public int    FinalDamage;         // Sau tất cả modifier
        public bool   IsCrit;
        public float  ElementMultiplier;   // 0.75 / 1.0 / 1.5
        public int    TargetHpAfter;
        public int    TargetHpMax;
    }

    /// <summary>Status effect được áp lên target.</summary>
    public class StatusAppliedEvent : CombatEvent
    {
        public string     TargetId;
        public StatusType Type;
        public int        Duration;
        public double     Magnitude;
    }

    /// <summary>Hút máu (Lifesteal).</summary>
    public class HealEvent : CombatEvent
    {
        public int HealAmount;
        public int HpAfter;
        public int HpMax;
    }

    /// <summary>Phản sát thương (Reflect).</summary>
    public class ReflectDamageEvent : CombatEvent
    {
        public string TargetId;    // Kẻ bị phản
        public int    ReflectDmg;
    }

    /// <summary>Card bị đánh bại.</summary>
    public class CardDefeatedEvent : CombatEvent
    {
        public string CardName;
        public Side   CardSide;
    }

    /// <summary>Trận kết thúc.</summary>
    public class BattleEndEvent : CombatEvent
    {
        public BattleOutcome Outcome;
        public int           TotalRounds;
        public int           TotalEvents;
        public string        Reason;    // "AllEnemiesDefeated" / "AllPlayersDefeated" / "MaxRoundsReached"
    }

    // ── Battle Config & Result ─────────────────────────────────────────────

    public class BattleConfig
    {
        public List<BattleCard> PlayerCards;    // Thẻ người chơi
        public List<BattleCard> EnemyCards;     // Thẻ kẻ địch
        public int              MaxRounds = 50; // Giới hạn vòng (tránh vòng lặp vô hạn)

        /// <summary>Bonus ATK/DEF/SPD theo hệ từ địa hình (optional).</summary>
        public Dictionary<Element, (string stat, double percent)> TerrainBonus;
    }

    public class BattleResult
    {
        public BattleOutcome      Outcome;
        public List<CombatEvent>  Events;
        public int                TotalRounds;
        public int                TotalTurns;
        public bool               IsSuccess;
        public string             FailReason;

        public int EventCount => Events?.Count ?? 0;
    }

    // ── Element Chart ──────────────────────────────────────────────────────

    public static class ElementChart
    {
        private static readonly Dictionary<(Element, Element), float> _table =
            new Dictionary<(Element, Element), float>
            {
                // Fire > Nature > Water > Fire  (1.5× / 0.75×)
                { (Element.Fire,    Element.Nature),  1.5f },
                { (Element.Nature,  Element.Fire),    0.75f },
                { (Element.Nature,  Element.Water),   1.5f },
                { (Element.Water,   Element.Nature),  0.75f },
                { (Element.Water,   Element.Fire),    1.5f },
                { (Element.Fire,    Element.Water),   0.75f },

                // Light ↔ Dark
                { (Element.Light,   Element.Dark),    1.5f },
                { (Element.Dark,    Element.Light),   1.5f },

                // Light beats everything else except Dark normally (keep at 1.0 unless specified)
            };

        /// <summary>
        /// Trả multiplier của attacker vs defender.
        /// 1.5f = Strong | 1.0f = Neutral | 0.75f = Weak
        /// </summary>
        public static float GetMultiplier(Element attackerElement, Element defenderElement)
        {
            if (_table.TryGetValue((attackerElement, defenderElement), out float mult))
                return mult;
            return 1.0f;
        }

        public static bool IsStrong(Element atk, Element def) => GetMultiplier(atk, def) > 1.0f;
        public static bool IsWeak  (Element atk, Element def) => GetMultiplier(atk, def) < 1.0f;
    }

    // ── Damage Formula ─────────────────────────────────────────────────────

    public static class DamageFormula
    {
        public const float BaseCritRate   = 0.10f;  // 10% crit chance
        public const float CritMultiplier = 1.75f;  // 175% damage on crit

        /// <summary>
        /// Công thức damage:
        ///   raw     = ATK × (skillPower / 100)
        ///   reduced = raw × max(5, ATK) / (ATK + DEF)   ← logarithmic mitigation
        ///   final   = reduced × elemMult × critMult × variance
        /// </summary>
        public static (int finalDamage, bool isCrit, float elemMult) Calculate(
            BattleCard attacker, BattleCard defender, SkillDef skill, RngService rng)
        {
            // 1. Raw damage từ ATK × skill power
            float atkStat  = attacker.EffectiveAtk;
            float defStat  = Math.Max(1, defender.EffectiveDef);
            float rawDmg   = atkStat * (skill.Power / 100f);

            // 2. DEF mitigation (diminishing returns)
            float mitigation = atkStat / (atkStat + defStat);
            float reduced    = rawDmg * mitigation;

            // 3. Element multiplier
            float elemMult = ElementChart.GetMultiplier(attacker.Def.Element, defender.Def.Element);

            // 4. Crit
            bool  isCrit   = rng.Chance(BaseCritRate);
            float critMult = isCrit ? CritMultiplier : 1.0f;

            // 5. ±10% variance để trận đấu không quá deterministic
            float variance = 0.90f + (float)rng.NextDouble() * 0.20f;

            int finalDmg = Math.Max(1, (int)(reduced * elemMult * critMult * variance));
            return (finalDmg, isCrit, elemMult);
        }

        /// <summary>Tính sát thương DoT (Burn) = dotPercent × maxHp.</summary>
        public static int DotDamage(BattleCard target, double dotPercent)
            => Math.Max(1, (int)(target.MaxHp * dotPercent));
    }

    // ── Battle Engine ──────────────────────────────────────────────────────

    public class BattleEngine
    {
        private readonly RngService _rng;

        public BattleEngine(RngService rng)
        {
            _rng = rng ?? throw new ArgumentNullException(nameof(rng));
        }

        /// <summary>
        /// Chạy toàn bộ trận đánh theo cấu hình và trả về BattleResult.
        /// Events có thể được replay bởi UI để diễn hoạt lần lượt.
        /// </summary>
        public BattleResult Run(BattleConfig config)
        {
            if (!ValidateConfig(config, out string err))
                return new BattleResult { IsSuccess = false, FailReason = err };

            var events     = new List<CombatEvent>();
            int eventIdx   = 0;
            int round      = 0;
            int totalTurns = 0;

            // Áp terrain bonus nếu có
            if (config.TerrainBonus != null)
                ApplyTerrainBonus(config.PlayerCards.Concat(config.EnemyCards).ToList(),
                                  config.TerrainBonus);

            // Clone để không mutate input
            var allCards = config.PlayerCards.Concat(config.EnemyCards).ToList();

            BattleOutcome outcome = BattleOutcome.None;
            string        reason  = "";

            while (outcome == BattleOutcome.None && round < config.MaxRounds)
            {
                round++;

                // Thứ tự theo SPD giảm dần; tiebreak bằng side (Player trước)
                var turnOrder = allCards
                    .Where(c => !c.IsDefeated)
                    .OrderByDescending(c => c.EffectiveSpd)
                    .ThenBy(c => c.Side == Side.Player ? 0 : 1)
                    .ToList();

                events.Add(new RoundStartEvent
                {
                    GlobalTurn = eventIdx++,
                    RoundNumber = round,
                    ActorId     = "",
                    TurnOrder   = turnOrder.Select(c => c.Id).ToList()
                });

                foreach (var actor in turnOrder)
                {
                    if (actor.IsDefeated) continue;

                    totalTurns++;

                    // --- Turn Start ---
                    events.Add(new TurnStartEvent
                    {
                        GlobalTurn = eventIdx++,
                        RoundNumber = round,
                        ActorId    = actor.Id,
                        CardName   = actor.Name,
                        CardSide   = actor.Side,
                        CurrentHp  = actor.CurrentHp,
                        MaxHp      = actor.MaxHp
                    });

                    // --- Status Ticks (DoT và expiry) ---
                    ProcessStatusTicks(actor, events, ref eventIdx, round);

                    if (actor.IsDefeated)
                    {
                        events.Add(new CardDefeatedEvent
                        {
                            GlobalTurn  = eventIdx++,
                            RoundNumber = round,
                            ActorId     = actor.Id,
                            CardName    = actor.Name,
                            CardSide    = actor.Side
                        });
                        continue;
                    }

                    // --- Paralyze check ---
                    if (actor.HasStatus(StatusType.Paralyze) && _rng.Chance(0.5))
                    {
                        events.Add(new ParalyzeSkipEvent
                        {
                            GlobalTurn  = eventIdx++,
                            RoundNumber = round,
                            ActorId     = actor.Id,
                            CardName    = actor.Name
                        });
                        TickStatuses(actor);
                        continue;
                    }

                    // --- Chọn target và skill ---
                    var opponents = GetOpponents(actor.Side, allCards);
                    var validTargets = opponents.Where(c => !c.IsDefeated).ToList();
                    if (validTargets.Count == 0) break;

                    var target = SelectTarget(validTargets);
                    var skill  = SelectSkill(actor);

                    // --- Blind miss check ---
                    if (actor.HasStatus(StatusType.Blind) && _rng.Chance(0.4))
                    {
                        // Missed — emit attack event without damage
                        events.Add(new AttackEvent
                        {
                            GlobalTurn  = eventIdx++,
                            RoundNumber = round,
                            ActorId     = actor.Id,
                            SkillId     = skill.Id,
                            SkillName   = skill.Name + " (MISS)",
                            TargetId    = target.Id,
                            BasePower   = skill.Power
                        });
                        TickStatuses(actor);
                        continue;
                    }

                    // --- Attack ---
                    events.Add(new AttackEvent
                    {
                        GlobalTurn  = eventIdx++,
                        RoundNumber = round,
                        ActorId     = actor.Id,
                        SkillId     = skill.Id,
                        SkillName   = skill.Name,
                        TargetId    = target.Id,
                        BasePower   = skill.Power
                    });

                    // --- Damage calculation ---
                    var (finalDmg, isCrit, elemMult) = DamageFormula.Calculate(actor, target, skill, _rng);

                    // --- Reflect check ---
                    var reflectEffect = target.Statuses.FirstOrDefault(s => s.Type == StatusType.Reflect);
                    if (reflectEffect != null)
                    {
                        int reflectDmg = Math.Max(1, (int)(finalDmg * reflectEffect.Magnitude));
                        actor.TakeDamage(reflectDmg);
                        events.Add(new ReflectDamageEvent
                        {
                            GlobalTurn  = eventIdx++,
                            RoundNumber = round,
                            ActorId     = target.Id,
                            TargetId    = actor.Id,
                            ReflectDmg  = reflectDmg
                        });
                    }

                    // --- Apply damage to target ---
                    target.TakeDamage(finalDmg);
                    events.Add(new DamageEvent
                    {
                        GlobalTurn       = eventIdx++,
                        RoundNumber      = round,
                        ActorId          = actor.Id,
                        TargetId         = target.Id,
                        RawDamage        = (int)(actor.EffectiveAtk * skill.Power / 100f),
                        FinalDamage      = finalDmg,
                        IsCrit           = isCrit,
                        ElementMultiplier = elemMult,
                        TargetHpAfter    = target.CurrentHp,
                        TargetHpMax      = target.MaxHp
                    });

                    // --- Lifesteal ---
                    if (skill.Effect?.Type == "Lifesteal")
                    {
                        int heal = Math.Max(1, (int)(finalDmg * skill.Effect.Chance)); // Chance field reused as %
                        actor.Heal(heal);
                        events.Add(new HealEvent
                        {
                            GlobalTurn  = eventIdx++,
                            RoundNumber = round,
                            ActorId     = actor.Id,
                            HealAmount  = heal,
                            HpAfter     = actor.CurrentHp,
                            HpMax       = actor.MaxHp
                        });
                    }

                    // --- Apply skill effect (status, debuff, etc.) ---
                    if (skill.Effect != null)
                        TryApplyEffect(actor, target, skill, events, ref eventIdx, round);

                    // --- Check target defeat ---
                    if (target.IsDefeated)
                    {
                        events.Add(new CardDefeatedEvent
                        {
                            GlobalTurn  = eventIdx++,
                            RoundNumber = round,
                            ActorId     = target.Id,
                            CardName    = target.Name,
                            CardSide    = target.Side
                        });
                    }

                    // --- Tick remaining statuses ---
                    TickStatuses(actor);

                    // --- Check win/lose after every action ---
                    outcome = CheckOutcome(config.PlayerCards, config.EnemyCards, out reason);
                    if (outcome != BattleOutcome.None) break;
                }

                if (outcome == BattleOutcome.None)
                    outcome = CheckOutcome(config.PlayerCards, config.EnemyCards, out reason);
            }

            // Max rounds exceeded → Draw
            if (outcome == BattleOutcome.None)
            {
                outcome = BattleOutcome.Draw;
                reason  = "MaxRoundsReached";
            }

            events.Add(new BattleEndEvent
            {
                GlobalTurn  = eventIdx++,
                RoundNumber = round,
                ActorId     = "",
                Outcome     = outcome,
                TotalRounds = round,
                TotalEvents = eventIdx,
                Reason      = reason
            });

            return new BattleResult
            {
                Outcome     = outcome,
                Events      = events,
                TotalRounds = round,
                TotalTurns  = totalTurns,
                IsSuccess   = true
            };
        }

        // ── Private Helpers ────────────────────────────────────────────────

        private void ProcessStatusTicks(
            BattleCard card, List<CombatEvent> events, ref int idx, int round)
        {
            var expired = new List<StatusEffect>();

            foreach (var status in card.Statuses.ToList())
            {
                // DoT damage
                int dot = 0;
                if (status.Type == StatusType.Burn)
                    dot = DamageFormula.DotDamage(card, status.Magnitude);

                if (dot > 0)
                {
                    card.TakeDamage(dot);
                    events.Add(new StatusTickEvent
                    {
                        GlobalTurn    = idx++,
                        RoundNumber   = round,
                        ActorId       = card.Id,
                        TargetId      = card.Id,
                        Type          = status.Type,
                        Damage        = dot,
                        RemainingTurns = status.RemainingTurns - 1
                    });
                }

                status.RemainingTurns--;
                if (status.RemainingTurns <= 0)
                    expired.Add(status);
            }

            foreach (var e in expired)
            {
                card.Statuses.Remove(e);
                events.Add(new StatusExpiredEvent
                {
                    GlobalTurn  = idx++,
                    RoundNumber = round,
                    ActorId     = card.Id,
                    TargetId    = card.Id,
                    Type        = e.Type
                });
            }
        }

        private void TickStatuses(BattleCard card)
        {
            // Statuses không phải DoT — tick đã được xử lý trong ProcessStatusTicks
            // Đây là safety pass — không làm gì thêm để tránh double-tick
        }

        private void TryApplyEffect(
            BattleCard actor, BattleCard target, SkillDef skill,
            List<CombatEvent> events, ref int idx, int round)
        {
            var eff = skill.Effect;
            if (eff == null || eff.Type == "Lifesteal") return;

            // Chance check (nếu có)
            if (eff.Chance > 0 && !_rng.Chance(eff.Chance)) return;

            var applyTo = eff.Target == "self" ? actor : target;

            StatusType sType = eff.Type switch
            {
                "Burn"     => StatusType.Burn,
                "Slow"     => StatusType.Slow,
                "Paralyze" => StatusType.Paralyze,
                "Blind"    => StatusType.Blind,
                "DefDown"  => StatusType.DefDown,
                "AtkDown"  => StatusType.AtkDown,
                "DefBoost" => StatusType.DefUp,
                "AtkBoost" => StatusType.AtkUp,
                "SPDBoost" => StatusType.SpdUp,
                "SPDDown"  => StatusType.Slow,
                _          => StatusType.None
            };

            if (sType == StatusType.None) return;

            double magnitude = eff.Type == "Burn" ? eff.DotPercent : eff.Percent;

            // Không stack cùng loại — refresh duration
            var existing = applyTo.Statuses.FirstOrDefault(s => s.Type == sType);
            if (existing != null)
                existing.RemainingTurns = Math.Max(existing.RemainingTurns, eff.Duration);
            else
                applyTo.Statuses.Add(new StatusEffect(sType, eff.Duration, magnitude, actor.Id));

            events.Add(new StatusAppliedEvent
            {
                GlobalTurn  = idx++,
                RoundNumber = round,
                ActorId     = actor.Id,
                TargetId    = applyTo.Id,
                Type        = sType,
                Duration    = eff.Duration,
                Magnitude   = magnitude
            });
        }

        /// <summary>AI: chọn target là card địch có HP thấp nhất.</summary>
        private BattleCard SelectTarget(List<BattleCard> opponents)
        {
            return opponents.OrderBy(c => c.CurrentHp).First();
        }

        /// <summary>AI: chọn skill có Power cao nhất.</summary>
        private SkillDef SelectSkill(BattleCard actor)
        {
            if (actor.Def.Skills == null || actor.Def.Skills.Count == 0)
            {
                // Basic attack fallback
                return new SkillDef { Id = "basic_attack", Name = "Attack", Power = 100, Cost = 0 };
            }

            return actor.Def.Skills
                .Where(s => s.Type == "Active")
                .OrderByDescending(s => s.Power)
                .FirstOrDefault()
                ?? actor.Def.Skills.First();
        }

        private List<BattleCard> GetOpponents(Side side, List<BattleCard> all) =>
            all.Where(c => c.Side != side).ToList();

        private BattleOutcome CheckOutcome(
            List<BattleCard> players, List<BattleCard> enemies, out string reason)
        {
            bool playersDead = players.All(c => c.IsDefeated);
            bool enemiesDead = enemies.All(c => c.IsDefeated);

            if (playersDead && enemiesDead)
            { reason = "MutualDestruction"; return BattleOutcome.Draw; }
            if (enemiesDead)
            { reason = "AllEnemiesDefeated"; return BattleOutcome.PlayerWin; }
            if (playersDead)
            { reason = "AllPlayersDefeated"; return BattleOutcome.PlayerLose; }

            reason = "";
            return BattleOutcome.None;
        }

        private void ApplyTerrainBonus(
            List<BattleCard> cards,
            Dictionary<Element, (string stat, double percent)> bonus)
        {
            foreach (var card in cards)
            {
                if (!bonus.TryGetValue(card.Def.Element, out var b)) continue;

                StatusType sType = b.stat switch
                {
                    "atk" or "atkBoost" => StatusType.AtkUp,
                    "def" or "defBoost" => StatusType.DefUp,
                    "spd" or "spdBoost" => StatusType.SpdUp,
                    _                   => StatusType.None
                };

                if (sType != StatusType.None)
                    card.Statuses.Add(new StatusEffect(sType, 999, b.percent, "terrain"));
            }
        }

        private bool ValidateConfig(BattleConfig config, out string error)
        {
            if (config == null)                               { error = "Config is null."; return false; }
            if (config.PlayerCards == null || config.PlayerCards.Count == 0)
            { error = "No player cards."; return false; }
            if (config.EnemyCards  == null || config.EnemyCards.Count  == 0)
            { error = "No enemy cards."; return false; }
            error = null;
            return true;
        }
    }
}
