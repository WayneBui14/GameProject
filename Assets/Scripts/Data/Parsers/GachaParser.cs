// Data/Parsers/GachaParser.cs
// Pure C# — chuyển JSON raw từ gacha_pools.json sang PityConfig + List<GachaPoolDef>.

using System;
using System.Collections.Generic;
using CardGame.Data.Definitions;

namespace CardGame.Data.Parsers
{
    public sealed class GachaDataBundle
    {
        public PityConfig         PityConfig;
        public List<GachaPoolDef> Pools;
    }

    public static class GachaParser
    {
        public static GachaDataBundle Parse(string json)
        {
            var root = SimpleJson.ParseObject(json);

            var pityObj = SimpleJson.GetObject(root, "pityConfig");
            var costObj = SimpleJson.GetObject(root, "costConfig");
            var singleObj = SimpleJson.GetObject(costObj, "singlePull");
            var tenObj    = SimpleJson.GetObject(costObj, "tenPull");

            var pityConfig = new PityConfig
            {
                SoftPityThreshold    = SimpleJson.GetInt(pityObj, "softPityThreshold", 70),
                SoftPityBonusPerPull = SimpleJson.GetDouble(pityObj, "softPityBonusPerPull", 0.03),
                HardPityThreshold    = SimpleJson.GetInt(pityObj, "hardPityThreshold", 90),
                UrPityThreshold      = SimpleJson.GetInt(pityObj, "urPityThreshold", 180),
                SinglePullCostGem    = SimpleJson.GetInt(singleObj, "gem", 160),
                TenPullCostGem       = SimpleJson.GetInt(tenObj, "gem", 1440)
            };

            var rawPools = SimpleJson.GetList(root, "pools")
                ?? throw new FormatException("Missing 'pools' array in gacha_pools.json.");

            var pools = new List<GachaPoolDef>(rawPools.Count);
            foreach (var item in rawPools)
            {
                if (item is not Dictionary<string, object> p) continue;
                pools.Add(ParsePool(p));
            }

            return new GachaDataBundle
            {
                PityConfig = pityConfig,
                Pools      = pools
            };
        }

        private static GachaPoolDef ParsePool(Dictionary<string, object> p)
        {
            var costOverride = SimpleJson.GetObject(p, "costOverride");
            var singleOver   = SimpleJson.GetObject(costOverride, "singlePull");
            var tenOver      = SimpleJson.GetObject(costOverride, "tenPull");

            return new GachaPoolDef
            {
                Id                     = SimpleJson.GetString(p, "id"),
                Name                   = SimpleJson.GetString(p, "name"),
                Type                   = SimpleJson.GetString(p, "type", "Permanent"),
                IsActive               = SimpleJson.GetBool(p, "isActive", true),
                Description            = SimpleJson.GetString(p, "description", string.Empty),
                RateTable              = ParseRateTable(SimpleJson.GetList(p, "rateTable")),
                CardPool               = ParseCardPool(SimpleJson.GetObject(p, "cardPool")),
                Guarantees             = ParseGuarantees(SimpleJson.GetList(p, "guarantees")),
                PityCounterKey         = SimpleJson.GetString(p, "pityCounterKey", SimpleJson.GetString(p, "id")),
                MaxUsage               = SimpleJson.GetInt(p, "maxUsage", 0),
                SinglePullCostOverride = SimpleJson.GetInt(singleOver, "gem", 0),
                TenPullCostOverride    = SimpleJson.GetInt(tenOver, "gem", 0)
            };
        }

        private static List<GachaRateEntry> ParseRateTable(List<object> rawRates)
        {
            var list = new List<GachaRateEntry>();
            if (rawRates == null) return list;

            foreach (var item in rawRates)
            {
                if (item is not Dictionary<string, object> r) continue;
                if (!Enum.TryParse<Rarity>(SimpleJson.GetString(r, "rarity"), true, out var rarity))
                    continue;
                list.Add(new GachaRateEntry
                {
                    Rarity   = rarity,
                    BaseRate = SimpleJson.GetDouble(r, "baseRate", 0.0)
                });
            }
            return list;
        }

        private static Dictionary<Rarity, List<string>> ParseCardPool(Dictionary<string, object> rawCardPool)
        {
            var map = new Dictionary<Rarity, List<string>>();
            if (rawCardPool == null) return map;

            foreach (var kv in rawCardPool)
            {
                if (!Enum.TryParse<Rarity>(kv.Key, true, out var rarity)) continue;
                if (kv.Value is not List<object> rawIds) continue;

                var ids = new List<string>(rawIds.Count);
                foreach (var id in rawIds)
                {
                    if (id != null) ids.Add(id.ToString());
                }
                map[rarity] = ids;
            }
            return map;
        }

        private static List<GachaGuaranteeDef> ParseGuarantees(List<object> rawGuarantees)
        {
            var list = new List<GachaGuaranteeDef>();
            if (rawGuarantees == null) return list;

            foreach (var item in rawGuarantees)
            {
                if (item is not Dictionary<string, object> g) continue;

                Rarity? targetRarity = null;
                string rawTarget = SimpleJson.GetString(g, "targetRarity");
                if (!string.IsNullOrEmpty(rawTarget) && Enum.TryParse<Rarity>(rawTarget, true, out var parsedTarget))
                    targetRarity = parsedTarget;

                Rarity minRarity = Rarity.SR;
                string rawMin = SimpleJson.GetString(g, "guaranteedMinRarity");
                if (!string.IsNullOrEmpty(rawMin) && Enum.TryParse<Rarity>(rawMin, true, out var parsedMin))
                    minRarity = parsedMin;

                list.Add(new GachaGuaranteeDef
                {
                    Type                = SimpleJson.GetString(g, "type"),
                    TriggerCondition    = SimpleJson.GetString(g, "triggerCondition"),
                    TargetRarity        = targetRarity,
                    GuaranteedMinRarity = minRarity,
                    FeaturedCardId      = SimpleJson.GetString(g, "featuredCardId"),
                    GuaranteePercent    = SimpleJson.GetDouble(g, "guaranteePercent", 0.0),
                    Description         = SimpleJson.GetString(g, "description", string.Empty)
                });
            }
            return list;
        }
    }
}
