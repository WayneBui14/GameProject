// Core/Gacha/GachaSystem.cs
// Pure C# — NO UnityEngine dependency.
//
// Trách nhiệm:
//   - Quay đơn / quay 10 theo trọng số rarity
//   - Soft pity: pull 70+ → SSR/UR rate tăng +3% mỗi pull
//   - Hard pity: pull 90 → đảm bảo SSR+
//   - UR pity  : pull 180 → đảm bảo UR
//   - 10-pull guarantee: lần đầu đảm bảo SR+ nếu không có SR nào rơi
//   - Featured guarantee: khi UR rơi trên limited banner → 100% featured card
//
// Trả về GachaResult chứa toàn bộ danh sách kết quả + trạng thái pity mới.

using System;
using System.Collections.Generic;
using System.Linq;
using CardGame.Core.Common;
using CardGame.Data.Definitions;

namespace CardGame.Core.Gacha
{
    // ── Pity State (persist vào SaveData) ─────────────────────────────────

    /// <summary>Trạng thái pity của người chơi cho MỘT pool nhất định.</summary>
    public class PityState
    {
        public string PoolId;

        /// <summary>Tổng pulls từ trước tới nay (thống kê).</summary>
        public int TotalPulls;

        /// <summary>Số pull kể từ lần cuối nhận SSR hoặc cao hơn (dùng cho soft/hard pity).</summary>
        public int PullsSinceLastSsrPlus;

        /// <summary>Số pull kể từ lần cuối nhận UR (dùng cho UR pity).</summary>
        public int PullsSinceLastUr;

        /// <summary>Đã dùng 10-pull first-time guarantee chưa.</summary>
        public bool FirstTenPullGuaranteeUsed;

        /// <summary>Số lần đã dùng pool này (cho MaxUsage check).</summary>
        public int TimesUsed;

        public PityState(string poolId)
        {
            PoolId                      = poolId;
            TotalPulls                  = 0;
            PullsSinceLastSsrPlus       = 0;
            PullsSinceLastUr            = 0;
            FirstTenPullGuaranteeUsed   = false;
            TimesUsed                   = 0;
        }

        public PityState Clone()
        {
            return new PityState(PoolId)
            {
                TotalPulls                = TotalPulls,
                PullsSinceLastSsrPlus     = PullsSinceLastSsrPlus,
                PullsSinceLastUr          = PullsSinceLastUr,
                FirstTenPullGuaranteeUsed = FirstTenPullGuaranteeUsed,
                TimesUsed                 = TimesUsed
            };
        }
    }

    // ── Pull Results ───────────────────────────────────────────────────────

    public enum PityTriggerType
    {
        None,         // Pull bình thường theo tỉ lệ
        SoftPity,     // SSR/UR nhờ boost tỉ lệ từ soft pity
        HardPity,     // SSR guaranteed tại pull 90
        UrPity,       // UR guaranteed tại pull 180
        Guarantee     // 10-pull first-time / featured guarantee
    }

    public class SinglePullResult
    {
        public CardDef         Card;
        public Rarity          ActualRarity;        // Rarity thực nhận (có thể upgrades bởi pity)
        public PityTriggerType PityType;
        public bool            IsFeatured;          // True nếu là featured card của limited banner
        public int             SsrPityCounterBefore; // Counter trước pull này (tiện debug/log)

        public bool WasPity => PityType != PityTriggerType.None;
    }

    public class GachaResult
    {
        public List<SinglePullResult> Pulls;
        public PityState              NewPityState;   // State sau khi apply tất cả pulls
        public int                    GemSpent;
        public bool                   IsSuccess;
        public string                 FailReason;     // Non-null nếu IsSuccess == false

        public int CountByRarity(Rarity r) => Pulls.Count(p => p.Card.Rarity == r);
        public bool HasRarityOrAbove(Rarity r) => Pulls.Any(p => p.Card.Rarity >= r);
    }

    // ── Gacha System ───────────────────────────────────────────────────────

    public class GachaSystem
    {
        private readonly RngService  _rng;
        private readonly PityConfig  _cfg;

        public GachaSystem(RngService rng, PityConfig config = null)
        {
            _rng = rng ?? throw new ArgumentNullException(nameof(rng));
            _cfg = config ?? new PityConfig();
        }

        // ── Public API ─────────────────────────────────────────────────────

        /// <summary>Quay 1 lần.</summary>
        public Result<GachaResult> PullSingle(
            GachaPoolDef pool,
            IReadOnlyDictionary<string, CardDef> catalog,
            PityState pityState)
        {
            if (!Validate(pool, pityState, out string err))
                return Result<GachaResult>.Fail(err);

            var state = pityState.Clone();
            var singleResult = ExecutePull(pool, catalog, state);
            state.TimesUsed++;

            var gr = new GachaResult
            {
                Pulls        = new List<SinglePullResult> { singleResult },
                NewPityState = state,
                GemSpent     = pool.GetSinglePullCost(_cfg),
                IsSuccess    = true
            };
            return Result<GachaResult>.Ok(gr);
        }

        /// <summary>Quay 10 lần.</summary>
        public Result<GachaResult> PullTen(
            GachaPoolDef pool,
            IReadOnlyDictionary<string, CardDef> catalog,
            PityState pityState)
        {
            if (!Validate(pool, pityState, out string err))
                return Result<GachaResult>.Fail(err);

            var state = pityState.Clone();
            var pulls = new List<SinglePullResult>(10);

            for (int i = 0; i < 10; i++)
                pulls.Add(ExecutePull(pool, catalog, state));

            // 10-pull first-time guarantee: đảm bảo ít nhất 1 SR nếu không có SR nào rơi
            if (!state.FirstTenPullGuaranteeUsed)
                ApplyFirstTenGuarantee(pool, catalog, pulls, state);

            state.FirstTenPullGuaranteeUsed = true;
            state.TimesUsed++;

            var gr = new GachaResult
            {
                Pulls        = pulls,
                NewPityState = state,
                GemSpent     = pool.GetTenPullCost(_cfg),
                IsSuccess    = true
            };
            return Result<GachaResult>.Ok(gr);
        }

        // ── Core Pull Execution ────────────────────────────────────────────

        private SinglePullResult ExecutePull(
            GachaPoolDef pool, IReadOnlyDictionary<string, CardDef> catalog, PityState state)
        {
            int counterBefore = state.PullsSinceLastSsrPlus;

            state.TotalPulls++;
            state.PullsSinceLastSsrPlus++;
            state.PullsSinceLastUr++;

            // 1. Xác định rarity (pity override trước)
            (Rarity rarity, PityTriggerType pityType) = DetermineRarity(pool, state);

            // 2. Reset counters
            if (rarity >= Rarity.SSR) state.PullsSinceLastSsrPlus = 0;
            if (rarity == Rarity.UR)  state.PullsSinceLastUr       = 0;

            // 3. Chọn card từ pool
            (CardDef card, bool isFeatured) = PickCard(pool, catalog, rarity, pityType);

            return new SinglePullResult
            {
                Card                 = card,
                ActualRarity         = rarity,
                PityType             = pityType,
                IsFeatured           = isFeatured,
                SsrPityCounterBefore = counterBefore
            };
        }

        // ── Rarity Determination ───────────────────────────────────────────

        private (Rarity, PityTriggerType) DetermineRarity(GachaPoolDef pool, PityState state)
        {
            // UR pity ưu tiên trước: vừa đảm bảo UR ở mốc 180, vừa thỏa mãn SSR+ ở mốc 90
            if (state.PullsSinceLastUr >= _cfg.UrPityThreshold)
                return (Rarity.UR, PityTriggerType.UrPity);

            // Hard pity: SSR guaranteed
            if (state.PullsSinceLastSsrPlus >= _cfg.HardPityThreshold)
                return (Rarity.SSR, PityTriggerType.HardPity);

            // Build adjusted rate table
            var rates = BuildAdjustedRates(pool, state);

            double roll = _rng.NextDouble();
            double cum  = 0.0;

            foreach (var (rarity, rate) in rates)
            {
                cum += rate;
                if (roll < cum)
                {
                    bool isSoftPity = state.PullsSinceLastSsrPlus > _cfg.SoftPityThreshold
                                      && rarity >= Rarity.SSR;
                    return (rarity, isSoftPity ? PityTriggerType.SoftPity : PityTriggerType.None);
                }
            }

            return (Rarity.N, PityTriggerType.None); // floating-point fallback
        }

        /// <summary>
        /// Tính tỉ lệ điều chỉnh với soft pity.
        /// Mỗi pull past SoftPityThreshold, SSR+UR rate tăng +SoftPityBonusPerPull.
        /// Phần tăng được lấy từ N và R.
        /// </summary>
        private List<(Rarity, double)> BuildAdjustedRates(GachaPoolDef pool, PityState state)
        {
            // Sort: cao nhất trước để dễ đọc
            var entries = pool.RateTable
                .OrderByDescending(e => e.Rarity)
                .ToList();

            if (state.PullsSinceLastSsrPlus <= _cfg.SoftPityThreshold)
            {
                return entries.Select(e => (e.Rarity, e.BaseRate)).ToList();
            }

            // Soft pity đang hoạt động
            int    overThreshold = state.PullsSinceLastSsrPlus - _cfg.SoftPityThreshold;
            double totalBonus    = Math.Min(overThreshold * _cfg.SoftPityBonusPerPull, 0.95); // cap

            // Tổng base rate của SSR + UR
            double highBase = entries
                .Where(e => e.Rarity >= Rarity.SSR)
                .Sum(e => e.BaseRate);

            // Distribute bonus proportionally among SSR/UR
            var adjusted = new List<(Rarity, double)>();
            double actualBonus = 0;

            foreach (var e in entries)
            {
                if (e.Rarity >= Rarity.SSR && highBase > 0)
                {
                    double boost = totalBonus * (e.BaseRate / highBase);
                    adjusted.Add((e.Rarity, e.BaseRate + boost));
                    actualBonus += boost;
                }
                else
                {
                    adjusted.Add((e.Rarity, e.BaseRate));
                }
            }

            // Khấu trừ bonus từ N và R (thấp nhất trước)
            double remaining = actualBonus;
            for (int i = adjusted.Count - 1; i >= 0 && remaining > 1e-10; i--)
            {
                var (r, rate) = adjusted[i];
                if (r >= Rarity.SSR) continue;

                double take = Math.Min(rate, remaining);
                adjusted[i] = (r, rate - take);
                remaining  -= take;
            }

            return adjusted;
        }

        // ── Card Selection ─────────────────────────────────────────────────

        private (CardDef card, bool isFeatured) PickCard(
            GachaPoolDef pool, IReadOnlyDictionary<string, CardDef> catalog,
            Rarity rarity, PityTriggerType pityType)
        {
            // UR pity → check featured guarantee
            if (rarity == Rarity.UR)
            {
                string featuredId = GetFeaturedCardId(pool, Rarity.UR);
                if (featuredId != null && catalog.TryGetValue(featuredId, out var featured))
                    return (featured, true);
            }

            if (!pool.CardPool.TryGetValue(rarity, out var ids) || ids.Count == 0)
            {
                // Nếu pool này không có card ở rarity đó, downgrade
                Rarity fallback = rarity > Rarity.N ? rarity - 1 : Rarity.N;
                return PickCard(pool, catalog, fallback, PityTriggerType.None);
            }

            int     idx    = _rng.Next(ids.Count);
            string  cardId = ids[idx];

            if (!catalog.TryGetValue(cardId, out var card))
                throw new KeyNotFoundException($"Card '{cardId}' không tồn tại trong catalog.");

            bool isFeaturedCard = GetFeaturedCardId(pool, rarity) == card.Id;
            return (card, isFeaturedCard);
        }

        private string GetFeaturedCardId(GachaPoolDef pool, Rarity rarity)
        {
            if (pool.Guarantees == null) return null;
            var g = pool.Guarantees.FirstOrDefault(
                x => x.Type == "FeaturedGuarantee"
                     && x.GuaranteePercent >= 1.0
                     && (!x.TargetRarity.HasValue || x.TargetRarity.Value == rarity));
            return g?.FeaturedCardId;
        }

        // ── 10-Pull Guarantee ──────────────────────────────────────────────

        private void ApplyFirstTenGuarantee(
            GachaPoolDef pool, IReadOnlyDictionary<string, CardDef> catalog,
            List<SinglePullResult> pulls, PityState state)
        {
            var gdef = pool.Guarantees?.FirstOrDefault(
                g => g.Type is "FirstTimePull" or "OneTimeGuarantee");
            if (gdef == null) return;

            Rarity minR = gdef.GuaranteedMinRarity;

            // Nếu đã có SR+ rồi thì không cần
            if (pulls.Any(p => p.Card.Rarity >= minR)) return;

            // Thay thế pull yếu nhất
            var weakest = pulls
                .OrderBy(p => (int)p.Card.Rarity)
                .First();

            int idx = pulls.IndexOf(weakest);

            (CardDef gCard, bool gFeatured) = PickCard(pool, catalog, minR, PityTriggerType.Guarantee);
            pulls[idx] = new SinglePullResult
            {
                Card                 = gCard,
                ActualRarity         = minR,
                PityType             = PityTriggerType.Guarantee,
                IsFeatured           = gFeatured,
                SsrPityCounterBefore = weakest.SsrPityCounterBefore
            };

            // Nếu đây là SR+, cũng reset pity
            if (minR >= Rarity.SSR) state.PullsSinceLastSsrPlus = 0;
        }

        // ── Validation ─────────────────────────────────────────────────────

        private bool Validate(GachaPoolDef pool, PityState state, out string error)
        {
            if (pool == null)
            { error = "Pool is null."; return false; }

            if (!pool.IsActive)
            { error = $"Pool '{pool.Id}' is not active."; return false; }

            if (pool.RateTable == null || pool.RateTable.Count == 0)
            { error = $"Pool '{pool.Id}' has empty rate table."; return false; }

            if (pool.CardPool == null || pool.CardPool.Count == 0)
            { error = $"Pool '{pool.Id}' has no cards."; return false; }

            if (pool.MaxUsage > 0 && state.TimesUsed >= pool.MaxUsage)
            { error = $"Pool '{pool.Id}' usage limit reached ({pool.MaxUsage})."; return false; }

            error = null;
            return true;
        }
    }
}
