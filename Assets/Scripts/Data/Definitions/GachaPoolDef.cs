// Data/Definitions/GachaPoolDef.cs
// Pure C# DTO — load từ gacha_pools.json, không phụ thuộc UnityEngine.

using System;
using System.Collections.Generic;
using CardGame.Data.Definitions;

namespace CardGame.Data.Definitions
{
    [Serializable]
    public class GachaRateEntry
    {
        public Rarity Rarity;
        public double BaseRate;
    }

    [Serializable]
    public class GachaGuaranteeDef
    {
        public string Type;                  // "FeaturedGuarantee"|"FirstTimePull"|"OneTimeGuarantee"
        public string TriggerCondition;      // "firstTenPull"|…
        public Rarity? TargetRarity;         // Nullable (e.g. UR for FeaturedGuarantee)
        public Rarity GuaranteedMinRarity;
        public string FeaturedCardId;        // Nullable
        public double GuaranteePercent;      // 1.0 = 100% featured khi rarity đó rơi
        public string Description;
    }

    [Serializable]
    public class GachaPoolDef
    {
        public string                          Id;
        public string                          Name;
        public string                          Type;       // "Permanent"|"Limited"|"Beginner"
        public bool                            IsActive;
        public string                          Description;
        public List<GachaRateEntry>            RateTable;
        public Dictionary<Rarity, List<string>> CardPool;  // Rarity → list of CardDef.Id
        public List<GachaGuaranteeDef>         Guarantees;
        public string                          PityCounterKey;
        public int                             MaxUsage;   // 0 = unlimited
        public int                             SinglePullCostOverride; // 0 = dùng mặc định
        public int                             TenPullCostOverride;    // 0 = dùng mặc định

        public int GetSinglePullCost(PityConfig cfg) =>
            SinglePullCostOverride > 0 ? SinglePullCostOverride : (cfg?.SinglePullCostGem ?? 160);

        public int GetTenPullCost(PityConfig cfg) =>
            TenPullCostOverride > 0 ? TenPullCostOverride : (cfg?.TenPullCostGem ?? 1440);
    }

    [Serializable]
    public class PityConfig
    {
        public int    SoftPityThreshold    = 70;
        public double SoftPityBonusPerPull = 0.03;   // +3% per pull past threshold
        public int    HardPityThreshold    = 90;      // SSR guaranteed at this count
        public int    UrPityThreshold      = 180;     // UR guaranteed at this count
        public int    SinglePullCostGem    = 160;
        public int    TenPullCostGem       = 1440;
    }
}
