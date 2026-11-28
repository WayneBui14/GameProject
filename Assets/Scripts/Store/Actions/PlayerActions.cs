// Store/Actions/PlayerActions.cs
// Pure C# — Actions điều phối thay đổi tài nguyên/trạng thái người chơi.

namespace CardGame.Store.Actions
{
    public enum CurrencyType
    {
        Gem,
        Coin,
        Stamina,
        BasicTicket
    }

    public readonly struct SpendCurrencyAction
    {
        public readonly CurrencyType Currency;
        public readonly int          Amount;

        public SpendCurrencyAction(CurrencyType currency, int amount)
        {
            Currency = currency;
            Amount   = amount;
        }
    }

    public readonly struct AddCurrencyAction
    {
        public readonly CurrencyType Currency;
        public readonly int          Amount;

        public AddCurrencyAction(CurrencyType currency, int amount)
        {
            Currency = currency;
            Amount   = amount;
        }
    }
}
