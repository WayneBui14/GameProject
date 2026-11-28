// UI/Controllers/GachaController.cs
// Pure C# (KHÔNG import UnityEngine) — trung gian giữa UI Screens và Core/Store.
// Đảm bảo giao dịch nguyên tử: validate -> pull -> trừ gem -> lưu kho -> lưu pity -> auto-save.

using System;
using System.Collections.Generic;
using System.Linq;
using CardGame.Core.Common;
using CardGame.Core.Gacha;
using CardGame.Data.Databases;
using CardGame.Data.Definitions;
using CardGame.Store;
using CardGame.Store.Actions;
using CardGame.Store.Persistence;

namespace CardGame.UI.Controllers
{
    public sealed class GachaPullItemViewModel
    {
        public CardDef         Card;
        public bool            IsNew;
        public int             CopiesAfter;
        public bool            WasPity;
        public PityTriggerType PityType;
        public bool            IsFeatured;
    }

    public sealed class PityStatusViewModel
    {
        public string PoolId;
        public string PoolName;
        public int    TotalPulls;
        public int    PullsSinceSsr;
        public int    SoftPityThreshold;
        public int    HardPityThreshold;
        public int    PullsUntilHardPity;
        public bool   IsSoftPityActive;
        public int    PullsSinceUr;
        public int    UrPityThreshold;
        public int    PullsUntilUrPity;
        public int    MaxUsage;
        public int    TimesUsed;
        public int    RemainingUsage; // -1 = không giới hạn
    }

    public sealed class GachaPullSummary
    {
        public string                                 PoolId;
        public string                                 PoolName;
        public IReadOnlyList<GachaPullItemViewModel>  Items;
        public PityStatusViewModel                    PityStatus;
        public int                                    GemSpent;
        public int                                    RemainingGems;
    }

    public sealed class InventoryCardViewModel
    {
        public CardInstance Instance;
        public CardDef      Def;
    }

    public sealed class GachaController
    {
        private readonly CardDatabase    _cardDb;
        private readonly GachaDatabase   _gachaDb;
        private readonly GachaSystem     _gachaSystem;
        private readonly PlayerStore     _playerStore;
        private readonly CollectionStore _collectionStore;
        private readonly ProgressStore   _progressStore;
        private readonly SaveManager     _saveManager;

        private bool _isPulling;

        public bool IsPulling => _isPulling;

        public GachaController(
            CardDatabase cardDb,
            GachaDatabase gachaDb,
            GachaSystem gachaSystem,
            PlayerStore playerStore,
            CollectionStore collectionStore,
            ProgressStore progressStore,
            SaveManager saveManager = null)
        {
            _cardDb          = cardDb ?? throw new ArgumentNullException(nameof(cardDb));
            _gachaDb         = gachaDb ?? throw new ArgumentNullException(nameof(gachaDb));
            _gachaSystem     = gachaSystem ?? throw new ArgumentNullException(nameof(gachaSystem));
            _playerStore     = playerStore ?? throw new ArgumentNullException(nameof(playerStore));
            _collectionStore = collectionStore ?? throw new ArgumentNullException(nameof(collectionStore));
            _progressStore   = progressStore ?? throw new ArgumentNullException(nameof(progressStore));
            _saveManager     = saveManager;
        }

        public IReadOnlyList<GachaPoolDef> GetActivePools() => _gachaDb.ActivePools;

        public int GetPullCost(string poolId, bool isTenPull)
        {
            var pool = _gachaDb.GetPool(poolId);
            if (pool == null) return 0;
            return isTenPull
                ? pool.GetTenPullCost(_gachaDb.PityConfig)
                : pool.GetSinglePullCost(_gachaDb.PityConfig);
        }

        public bool CanPull(string poolId, bool isTenPull, out string reason)
        {
            if (!_cardDb.IsLoaded || !_gachaDb.IsLoaded)
            {
                reason = "Dữ liệu game chưa được nạp.";
                return false;
            }

            var pool = _gachaDb.GetPool(poolId);
            if (pool == null)
            {
                reason = "Banner không tồn tại.";
                return false;
            }

            if (!pool.IsActive)
            {
                reason = "Banner hiện đã đóng.";
                return false;
            }

            var pity = _progressStore.GetPityState(pool);
            if (pool.MaxUsage > 0 && pity.TimesUsed >= pool.MaxUsage)
            {
                reason = "Banner này đã hết lượt quay.";
                return false;
            }

            int cost = GetPullCost(poolId, isTenPull);
            if (!_playerStore.CanAfford(CurrencyType.Gem, cost))
            {
                reason = $"Không đủ Gem (cần {cost}, hiện có {_playerStore.Gems}).";
                return false;
            }

            reason = null;
            return true;
        }

        public PityStatusViewModel GetPityStatus(string poolId)
        {
            var pool  = _gachaDb.GetPool(poolId);
            var cfg   = _gachaDb.PityConfig ?? new PityConfig();
            var state = pool != null ? _progressStore.GetPityState(pool) : new PityState(poolId ?? string.Empty);

            int maxUsage = pool?.MaxUsage ?? 0;
            return new PityStatusViewModel
            {
                PoolId             = pool?.Id ?? poolId,
                PoolName           = pool?.Name ?? "Unknown",
                TotalPulls         = state.TotalPulls,
                PullsSinceSsr      = state.PullsSinceLastSsrPlus,
                SoftPityThreshold  = cfg.SoftPityThreshold,
                HardPityThreshold  = cfg.HardPityThreshold,
                PullsUntilHardPity = Math.Max(0, cfg.HardPityThreshold - state.PullsSinceLastSsrPlus),
                IsSoftPityActive   = state.PullsSinceLastSsrPlus >= cfg.SoftPityThreshold,
                PullsSinceUr       = state.PullsSinceLastUr,
                UrPityThreshold    = cfg.UrPityThreshold,
                PullsUntilUrPity   = Math.Max(0, cfg.UrPityThreshold - state.PullsSinceLastUr),
                MaxUsage           = maxUsage,
                TimesUsed          = state.TimesUsed,
                RemainingUsage     = maxUsage > 0 ? Math.Max(0, maxUsage - state.TimesUsed) : -1
            };
        }

        public List<InventoryCardViewModel> GetInventorySorted()
        {
            var result = new List<InventoryCardViewModel>(_collectionStore.Cards.Count);
            foreach (var inst in _collectionStore.Cards)
            {
                if (!_cardDb.TryGetCard(inst.CardId, out var def)) continue;
                result.Add(new InventoryCardViewModel { Instance = inst, Def = def });
            }

            return result
                .OrderByDescending(x => (int)x.Def.Rarity)
                .ThenByDescending(x => x.Instance.CopiesOwned)
                .ThenBy(x => x.Def.Id, StringComparer.Ordinal)
                .ToList();
        }

        public Result<GachaPullSummary> PullSingle(string poolId) => ExecutePull(poolId, isTenPull: false);

        public Result<GachaPullSummary> PullTen(string poolId) => ExecutePull(poolId, isTenPull: true);

        private Result<GachaPullSummary> ExecutePull(string poolId, bool isTenPull)
        {
            if (_isPulling)
                return Result<GachaPullSummary>.Fail("Đang xử lý lượt quay, vui lòng chờ.");

            _isPulling = true;
            try
            {
                if (!CanPull(poolId, isTenPull, out string blockReason))
                    return Result<GachaPullSummary>.Fail(blockReason);

                var pool      = _gachaDb.GetPool(poolId);
                var pityState = _progressStore.GetPityState(pool);

                // 1. Chạy core gacha thuần túy (chưa đụng Store)
                Result<GachaResult> coreResult = isTenPull
                    ? _gachaSystem.PullTen(pool, _cardDb.Catalog, pityState)
                    : _gachaSystem.PullSingle(pool, _cardDb.Catalog, pityState);

                if (!coreResult.IsOk)
                    return Result<GachaPullSummary>.Fail(coreResult.Error);

                var gachaRes = coreResult.Value;
                if (gachaRes.Pulls == null || gachaRes.Pulls.Count == 0)
                    return Result<GachaPullSummary>.Fail("Kết quả gacha rỗng.");

                // 2. Trừ Gem trong PlayerStore
                int cost = gachaRes.GemSpent;
                var spendRes = _playerStore.Dispatch(new SpendCurrencyAction(CurrencyType.Gem, cost));
                if (!spendRes.IsOk)
                    return Result<GachaPullSummary>.Fail(spendRes.Error);

                // 3. Lưu thẻ mới vào CollectionStore; nếu lỗi thì rollback Gem
                var cardIds = gachaRes.Pulls.Select(p => p.Card.Id).ToList();
                var addRes  = _collectionStore.Dispatch(new AddCardsAction(cardIds));
                if (!addRes.IsOk)
                {
                    _playerStore.Dispatch(new AddCurrencyAction(CurrencyType.Gem, cost));
                    return Result<GachaPullSummary>.Fail(addRes.Error);
                }

                // 4. Cập nhật PityState vào ProgressStore
                string pityKey = ProgressStore.ResolvePityKey(pool);
                _progressStore.Dispatch(new UpdatePityAction(pityKey, gachaRes.NewPityState));

                // 5. Persist xuống disk nếu có SaveManager
                _saveManager?.Save();

                // 6. Ghép dữ liệu cho UI
                var acquired = addRes.Value;
                var items = new List<GachaPullItemViewModel>(gachaRes.Pulls.Count);
                for (int i = 0; i < gachaRes.Pulls.Count; i++)
                {
                    var pull = gachaRes.Pulls[i];
                    var acq  = acquired[i];
                    items.Add(new GachaPullItemViewModel
                    {
                        Card        = pull.Card,
                        IsNew       = acq.IsNew,
                        CopiesAfter = acq.CopiesAfter,
                        WasPity     = pull.WasPity,
                        PityType    = pull.PityType,
                        IsFeatured  = pull.IsFeatured
                    });
                }

                return Result<GachaPullSummary>.Ok(new GachaPullSummary
                {
                    PoolId        = pool.Id,
                    PoolName      = pool.Name,
                    Items         = items,
                    PityStatus    = GetPityStatus(pool.Id),
                    GemSpent      = cost,
                    RemainingGems = _playerStore.Gems
                });
            }
            finally
            {
                _isPulling = false;
            }
        }
    }
}
