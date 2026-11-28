// Data/Definitions/CardDef.cs
// Pure C# DTO — bất biến sau khi load, không phụ thuộc UnityEngine.

using System;
using System.Collections.Generic;

namespace CardGame.Data.Definitions
{
    public enum Rarity  { N = 0, R = 1, SR = 2, SSR = 3, UR = 4 }
    public enum Element { Fire, Water, Nature, Light, Dark, Neutral }

    // ── Stats ──────────────────────────────────────────────────────────────

    [Serializable]
    public class BaseStats
    {
        public int Hp;
        public int Atk;
        public int Def;
        public int Spd;

        public BaseStats() { }
        public BaseStats(int hp, int atk, int def, int spd)
        {
            Hp = hp; Atk = atk; Def = def; Spd = spd;
        }

        public BaseStats Clone() => new BaseStats(Hp, Atk, Def, Spd);
    }

    [Serializable]
    public class GrowthRate
    {
        public int Hp;
        public int Atk;
        public int Def;
        public int Spd;
    }

    // ── Skill ──────────────────────────────────────────────────────────────

    [Serializable]
    public class SkillEffect
    {
        public string Type;        // "Burn", "Slow", "Paralyze", "Lifesteal", "Reflect", …
        public double Chance;      // Xác suất kích hoạt [0,1]
        public int    Duration;    // Số lượt duy trì
        public double DotPercent;  // % HP tối đa gây mỗi lượt (DoT)
        public double Percent;     // % buff/debuff stat
        public string Stat;        // "atk"|"def"|"spd"
        public string Target;      // "self"|"enemy"
    }

    [Serializable]
    public class SkillDef
    {
        public string      Id;
        public string      Name;
        public string      Type;        // "Active"|"Passive"
        public int         Cost;        // Mana/energy cost
        public int         Power;       // % ATK làm sát thương cơ bản
        public SkillEffect Effect;      // Nullable
        public string      Description;
    }

    [Serializable]
    public class PassiveDef
    {
        public string Id;
        public string Name;
        public string Description;
    }

    // ── Card Definition (immutable after load) ─────────────────────────────

    [Serializable]
    public class CardDef
    {
        public string        Id;
        public string        Name;
        public Element       Element;
        public Rarity        Rarity;
        public BaseStats     BaseStats;
        public GrowthRate    GrowthRate;
        public List<SkillDef> Skills;
        public PassiveDef    Passive;      // Nullable
        public string        Artwork;      // Asset key, e.g. "ignis_pup"
        public string        Description;
        public int           MaxLevel;

        // ── Helper ──────────────────────────────────────────────────────

        /// <summary>Trả stats đã tính tại level chỉ định.</summary>
        public BaseStats StatsAtLevel(int level)
        {
            int lvl = Math.Max(1, Math.Min(level, MaxLevel)) - 1;
            return new BaseStats(
                hp:  BaseStats.Hp  + GrowthRate.Hp  * lvl,
                atk: BaseStats.Atk + GrowthRate.Atk * lvl,
                def: BaseStats.Def + GrowthRate.Def * lvl,
                spd: BaseStats.Spd + GrowthRate.Spd * lvl
            );
        }

        /// <summary>Tổng sức mạnh ước lượng (dùng cho UI sort và AI).</summary>
        public int PowerScore(int level)
        {
            var s = StatsAtLevel(level);
            return s.Hp / 5 + s.Atk * 3 + s.Def * 2 + s.Spd * 2;
        }

        public override string ToString() => $"[{Rarity}] {Name} ({Element}) Lv{MaxLevel}";
    }

    // ── Card Instance (runtime state, owned by player) ─────────────────────

    /// <summary>Một thẻ cụ thể trong collection người chơi.</summary>
    public class CardInstance
    {
        public string InstanceId;    // UUID
        public string CardId;        // Ref → CardDef.Id
        public int    Level;
        public int    Exp;
        public int    CopiesOwned;   // Số bản sao (dùng cho limit break)

        public CardInstance(string cardId, string instanceId = null)
        {
            CardId     = cardId;
            InstanceId = instanceId ?? Guid.NewGuid().ToString("N")[..12];
            Level      = 1;
            Exp        = 0;
            CopiesOwned = 1;
        }
    }
}
