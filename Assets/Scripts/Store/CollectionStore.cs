// Store/CollectionStore.cs
// Pure C# — Observable store quản lý kho thẻ sở hữu (stack bản sao qua CopiesOwned).

using System;
using System.Collections.Generic;
using System.Linq;
using CardGame.Core.Common;
using CardGame.Data.Databases;
using CardGame.Data.Definitions;
using CardGame.Store.Actions;

namespace CardGame.Store
{
    public sealed class CollectionStore
    {
        private readonly List<CardInstance>              _cards    = new();
        private readonly Dictionary<string, CardInstance> _byCardId = new(StringComparer.Ordinal);
        private readonly CardDatabase                    _catalog; // optional validator

        public event Action<IReadOnlyList<CardInstance>> OnCollectionChanged;

        public IReadOnlyList<CardInstance> Cards => _cards;
        public int UniqueCount => _cards.Count;
        public int TotalCopies => _cards.Sum(c => c.CopiesOwned);

        public CollectionStore(CardDatabase catalog = null)
        {
            _catalog = catalog;
        }

        public bool OwnsCard(string cardId) =>
            !string.IsNullOrEmpty(cardId) && _byCardId.ContainsKey(cardId);

        public CardInstance GetByCardId(string cardId)
        {
            if (string.IsNullOrEmpty(cardId)) return null;
            return _byCardId.TryGetValue(cardId, out var inst) ? inst : null;
        }

        /// <summary>
        /// Thêm 1 hoặc nhiều thẻ vào kho. Xử lý tuần tự để phân biệt đúng thẻ mới vs trùng ngay trong batch 10-pull.
        /// </summary>
        public Result<List<CardAcquireInfo>> Dispatch(AddCardsAction action)
        {
            if (action == null || action.CardIds == null || action.CardIds.Count == 0)
                return Result<List<CardAcquireInfo>>.Fail("Danh sách thẻ cần thêm đang trống.");

            // Validate toàn bộ trước khi mutate state (tránh half-committed batch)
            foreach (string id in action.CardIds)
            {
                if (string.IsNullOrWhiteSpace(id))
                    return Result<List<CardAcquireInfo>>.Fail("CardId không hợp lệ.");

                if (_catalog != null && _catalog.IsLoaded && _catalog.GetCard(id) == null)
                    return Result<List<CardAcquireInfo>>.Fail($"Card '{id}' không tồn tại trong CardDatabase.");
            }

            var acquired = new List<CardAcquireInfo>(action.CardIds.Count);

            foreach (string cardId in action.CardIds)
            {
                if (_byCardId.TryGetValue(cardId, out var existing))
                {
                    if (existing.CopiesOwned < int.MaxValue)
                        existing.CopiesOwned++;

                    acquired.Add(new CardAcquireInfo(cardId, existing.InstanceId, isNew: false, existing.CopiesOwned));
                }
                else
                {
                    var created = new CardInstance(cardId);
                    _cards.Add(created);
                    _byCardId[cardId] = created;

                    acquired.Add(new CardAcquireInfo(cardId, created.InstanceId, isNew: true, created.CopiesOwned));
                }
            }

            OnCollectionChanged?.Invoke(_cards);
            return Result<List<CardAcquireInfo>>.Ok(acquired);
        }

        /// <summary>Khôi phục trạng thái kho từ SaveData. Bỏ qua thẻ hỏng hoặc không còn tồn tại trong catalog.</summary>
        public void RestoreState(IEnumerable<CardInstance> savedCards)
        {
            _cards.Clear();
            _byCardId.Clear();

            if (savedCards != null)
            {
                foreach (var item in savedCards)
                {
                    if (item == null || string.IsNullOrEmpty(item.CardId)) continue;
                    if (_catalog != null && _catalog.IsLoaded && _catalog.GetCard(item.CardId) == null) continue;

                    if (_byCardId.TryGetValue(item.CardId, out var existing))
                    {
                        existing.CopiesOwned = (int)Math.Min(int.MaxValue, (long)existing.CopiesOwned + Math.Max(1, item.CopiesOwned));
                        continue;
                    }

                    var copy = new CardInstance(item.CardId, item.InstanceId)
                    {
                        Level       = Math.Max(1, item.Level),
                        Exp         = Math.Max(0, item.Exp),
                        CopiesOwned = Math.Max(1, item.CopiesOwned)
                    };
                    _cards.Add(copy);
                    _byCardId[copy.CardId] = copy;
                }
            }

            OnCollectionChanged?.Invoke(_cards);
        }
    }
}
