// Store/Actions/CollectionActions.cs
// Pure C# — Actions cập nhật kho thẻ của người chơi.

using System.Collections.Generic;

namespace CardGame.Store.Actions
{
    public sealed class AddCardsAction
    {
        public IReadOnlyList<string> CardIds { get; }

        public AddCardsAction(IReadOnlyList<string> cardIds)
        {
            CardIds = cardIds;
        }

        public AddCardsAction(params string[] cardIds)
        {
            CardIds = cardIds;
        }
    }

    /// <summary>Mô tả kết quả thêm từng thẻ vào kho (phân biệt mới vs trùng).</summary>
    public readonly struct CardAcquireInfo
    {
        public readonly string CardId;
        public readonly string InstanceId;
        public readonly bool   IsNew;
        public readonly int    CopiesAfter;

        public CardAcquireInfo(string cardId, string instanceId, bool isNew, int copiesAfter)
        {
            CardId      = cardId;
            InstanceId  = instanceId;
            IsNew       = isNew;
            CopiesAfter = copiesAfter;
        }
    }
}
