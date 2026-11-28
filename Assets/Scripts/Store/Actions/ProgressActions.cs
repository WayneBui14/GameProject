// Store/Actions/ProgressActions.cs
// Pure C# — Actions cập nhật tiến độ & bộ đếm pity.

using CardGame.Core.Gacha;

namespace CardGame.Store.Actions
{
    public sealed class UpdatePityAction
    {
        public string    PityKey  { get; }
        public PityState NewState { get; }

        public UpdatePityAction(string pityKey, PityState newState)
        {
            PityKey  = pityKey;
            NewState = newState;
        }
    }
}
