// Data/Parsers/CardParser.cs
// Pure C# — chuyển JSON raw từ cards.json sang danh sách CardDef.

using System;
using System.Collections.Generic;
using CardGame.Data.Definitions;

namespace CardGame.Data.Parsers
{
    public static class CardParser
    {
        public static List<CardDef> Parse(string json)
        {
            var root = SimpleJson.ParseObject(json);
            var rawCards = SimpleJson.GetList(root, "cards")
                ?? throw new FormatException("Missing 'cards' array in cards.json.");

            var result = new List<CardDef>(rawCards.Count);
            foreach (var item in rawCards)
            {
                if (item is not Dictionary<string, object> obj) continue;
                result.Add(ParseCard(obj));
            }
            return result;
        }

        private static CardDef ParseCard(Dictionary<string, object> obj)
        {
            var statsObj  = SimpleJson.GetObject(obj, "baseStats");
            var growthObj = SimpleJson.GetObject(obj, "growthRate");
            var passiveObj = SimpleJson.GetObject(obj, "passive");

            var card = new CardDef
            {
                Id          = SimpleJson.GetString(obj, "id"),
                Name        = SimpleJson.GetString(obj, "name"),
                Element     = ParseEnum<Element>(SimpleJson.GetString(obj, "element"), Element.Neutral),
                Rarity      = ParseEnum<Rarity>(SimpleJson.GetString(obj, "rarity"), Rarity.N),
                Artwork     = SimpleJson.GetString(obj, "artwork", string.Empty),
                Description = SimpleJson.GetString(obj, "description", string.Empty),
                MaxLevel    = SimpleJson.GetInt(obj, "maxLevel", 20),
                BaseStats   = new BaseStats(
                    SimpleJson.GetInt(statsObj, "hp"),
                    SimpleJson.GetInt(statsObj, "atk"),
                    SimpleJson.GetInt(statsObj, "def"),
                    SimpleJson.GetInt(statsObj, "spd")),
                GrowthRate  = new GrowthRate
                {
                    Hp  = SimpleJson.GetInt(growthObj, "hp"),
                    Atk = SimpleJson.GetInt(growthObj, "atk"),
                    Def = SimpleJson.GetInt(growthObj, "def"),
                    Spd = SimpleJson.GetInt(growthObj, "spd")
                },
                Skills  = ParseSkills(SimpleJson.GetList(obj, "skills")),
                Passive = passiveObj == null ? null : new PassiveDef
                {
                    Id          = SimpleJson.GetString(passiveObj, "id"),
                    Name        = SimpleJson.GetString(passiveObj, "name"),
                    Description = SimpleJson.GetString(passiveObj, "description")
                }
            };

            return card;
        }

        private static List<SkillDef> ParseSkills(List<object> rawSkills)
        {
            var skills = new List<SkillDef>();
            if (rawSkills == null) return skills;

            foreach (var item in rawSkills)
            {
                if (item is not Dictionary<string, object> s) continue;
                var effObj = SimpleJson.GetObject(s, "effect");

                SkillEffect eff = null;
                if (effObj != null)
                {
                    double pct = SimpleJson.GetDouble(effObj, "percent",
                        SimpleJson.GetDouble(effObj, "reflectPercent", 0.0));

                    eff = new SkillEffect
                    {
                        Type       = SimpleJson.GetString(effObj, "type"),
                        Chance     = SimpleJson.GetDouble(effObj, "chance", 0.0),
                        Duration   = SimpleJson.GetInt(effObj, "duration", 0),
                        DotPercent = SimpleJson.GetDouble(effObj, "dotPercent", 0.0),
                        Percent    = pct,
                        Stat       = SimpleJson.GetString(effObj, "stat"),
                        Target     = SimpleJson.GetString(effObj, "target")
                    };
                }

                skills.Add(new SkillDef
                {
                    Id          = SimpleJson.GetString(s, "id"),
                    Name        = SimpleJson.GetString(s, "name"),
                    Type        = SimpleJson.GetString(s, "type", "Active"),
                    Cost        = SimpleJson.GetInt(s, "cost"),
                    Power       = SimpleJson.GetInt(s, "power"),
                    Effect      = eff,
                    Description = SimpleJson.GetString(s, "description", string.Empty)
                });
            }
            return skills;
        }

        private static TEnum ParseEnum<TEnum>(string raw, TEnum fallback) where TEnum : struct
            => Enum.TryParse<TEnum>(raw, ignoreCase: true, out var parsed) ? parsed : fallback;
    }
}
