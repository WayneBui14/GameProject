// Store/ProgressStore.cs
// Pure C# — Observable store lưu bộ đếm pity (theo key của pool, không mất khi đổi banner).

using System;
using System.Collections.Generic;
using CardGame.Core.Common;
using CardGame.Core.Gacha;
using CardGame.Data.Definitions;
using CardGame.Store.Actions;

namespace CardGame.Store
{
    public sealed class ProgressStore
    {
        private readonly Dictionary<string, PityState> _pityStates = new(StringComparer.Ordinal);

        public event Action<string, PityState> OnPityChanged;

        public static string ResolvePityKey(GachaPoolDef pool)
        {
            if (pool == null) return string.Empty;
            return !string.IsNullOrEmpty(pool.PityCounterKey) ? pool.PityCounterKey : pool.Id;
        }

        public PityState GetPityState(GachaPoolDef pool)
        {
            if (pool == null) return new PityState(string.Empty);
            string key = ResolvePityKey(pool);
            return GetPityStateByKey(key);
        }

        public PityState GetPityStateByKey(string pityKey)
        {
            if (string.IsNullOrEmpty(pityKey)) return new PityState(string.Empty);
            return _pityStates.TryGetValue(pityKey, out var existing)
                ? existing.Clone()
                : new PityState(pityKey);
        }

        public Result Dispatch(UpdatePityAction action)
        {
            if (action == null || string.IsNullOrEmpty(action.PityKey) || action.NewState == null)
                return Result.Fail("UpdatePityAction không hợp lệ.");

            var cloned = action.NewState.Clone();
            cloned.PoolId = action.PityKey;
            _pityStates[action.PityKey] = cloned;

            OnPityChanged?.Invoke(action.PityKey, cloned.Clone());
            return Result.Ok;
        }

        public Dictionary<string, PityState> ExportPityStates()
        {
            var copy = new Dictionary<string, PityState>(_pityStates.Count, StringComparer.Ordinal);
            foreach (var kv in _pityStates)
                copy[kv.Key] = kv.Value.Clone();
            return copy;
        }

        public void RestoreState(IDictionary<string, PityState> loaded)
        {
            _pityStates.Clear();
            if (loaded != null)
            {
                foreach (var kv in loaded)
                {
                    if (string.IsNullOrEmpty(kv.Key) || kv.Value == null) continue;
                    var clone = kv.Value.Clone();
                    clone.PoolId = kv.Key;
                    _pityStates[kv.Key] = clone;
                    OnPityChanged?.Invoke(kv.Key, clone.Clone());
                }
            }
        }
    }
}
