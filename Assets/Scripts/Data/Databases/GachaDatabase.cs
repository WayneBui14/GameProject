// Data/Databases/GachaDatabase.cs
// Static read-only catalog cho PityConfig và GachaPoolDef — load 1 lần khi boot.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CardGame.Data.Definitions;
using CardGame.Data.Parsers;

namespace CardGame.Data.Databases
{
    public sealed class GachaDatabase
    {
        private readonly Dictionary<string, GachaPoolDef> _pools = new(StringComparer.Ordinal);
        private readonly List<GachaPoolDef>               _all   = new();

        public PityConfig PityConfig { get; private set; } = new();
        public bool       IsLoaded   { get; private set; }

        public IReadOnlyList<GachaPoolDef> AllPools    => _all;
        public IReadOnlyList<GachaPoolDef> ActivePools => _all.Where(p => p.IsActive).ToList();

        public void LoadFromJson(string json)
        {
            _pools.Clear();
            _all.Clear();

            var bundle = GachaParser.Parse(json);
            PityConfig = bundle.PityConfig ?? new PityConfig();

            foreach (var pool in bundle.Pools)
            {
                if (string.IsNullOrEmpty(pool.Id)) continue;
                _pools[pool.Id] = pool;
                _all.Add(pool);
            }
            IsLoaded = true;
        }

        public void LoadFromFile(string filePath)
        {
            if (!File.Exists(filePath))
                throw new FileNotFoundException($"Gacha database JSON not found: {filePath}", filePath);
            LoadFromJson(File.ReadAllText(filePath));
        }

        public GachaPoolDef GetPool(string poolId)
        {
            if (string.IsNullOrEmpty(poolId)) return null;
            return _pools.TryGetValue(poolId, out var pool) ? pool : null;
        }
    }
}
