// Store/PlayerStore.cs
// Pure C# — Observable store cho thông tin & tài nguyên người chơi.

using System;
using CardGame.Core.Common;
using CardGame.Store.Actions;

namespace CardGame.Store
{
    public sealed class PlayerState
    {
        public string PlayerName;
        public int    Level;
        public int    Gems;
        public int    Coins;
        public int    Stamina;
        public int    BasicTickets;

        public PlayerState()
        {
            PlayerName   = "Summoner";
            Level        = 1;
            Gems         = 3200; // Tài nguyên khởi đầu mặc định để thử Quay 1 & Quay 10
            Coins        = 1000;
            Stamina      = 60;
            BasicTickets = 0;
        }

        public PlayerState Clone() => new()
        {
            PlayerName   = PlayerName,
            Level        = Level,
            Gems         = Gems,
            Coins        = Coins,
            Stamina      = Stamina,
            BasicTickets = BasicTickets
        };
    }

    public sealed class PlayerStore
    {
        private PlayerState _state;

        public event Action<PlayerState> OnPlayerChanged;

        public PlayerState State => _state.Clone();
        public int         Gems  => _state.Gems;
        public int         Coins => _state.Coins;

        public PlayerStore(PlayerState initialState = null)
        {
            _state = initialState?.Clone() ?? new PlayerState();
        }

        public int GetBalance(CurrencyType currency) => currency switch
        {
            CurrencyType.Gem         => _state.Gems,
            CurrencyType.Coin        => _state.Coins,
            CurrencyType.Stamina     => _state.Stamina,
            CurrencyType.BasicTicket => _state.BasicTickets,
            _                        => 0
        };

        public bool CanAfford(CurrencyType currency, int amount)
        {
            if (amount < 0) return false;
            return GetBalance(currency) >= amount;
        }

        public Result Dispatch(SpendCurrencyAction action)
        {
            if (action.Amount <= 0)
                return Result.Fail("Số lượng tiêu tốn phải lớn hơn 0.");

            int current = GetBalance(action.Currency);
            if (current < action.Amount)
                return Result.Fail($"Không đủ {action.Currency}: cần {action.Amount}, hiện có {current}.");

            SetBalance(action.Currency, current - action.Amount);
            Notify();
            return Result.Ok;
        }

        public Result Dispatch(AddCurrencyAction action)
        {
            if (action.Amount < 0)
                return Result.Fail("Không thể cộng số âm.");

            if (action.Amount == 0)
                return Result.Ok;

            long next = (long)GetBalance(action.Currency) + action.Amount;
            int clamped = next > int.MaxValue ? int.MaxValue : (int)next;
            SetBalance(action.Currency, clamped);
            Notify();
            return Result.Ok;
        }

        public void RestoreState(PlayerState loaded)
        {
            _state = loaded?.Clone() ?? new PlayerState();
            Notify();
        }

        private void SetBalance(CurrencyType currency, int value)
        {
            switch (currency)
            {
                case CurrencyType.Gem:         _state.Gems         = value; break;
                case CurrencyType.Coin:        _state.Coins        = value; break;
                case CurrencyType.Stamina:     _state.Stamina      = value; break;
                case CurrencyType.BasicTicket: _state.BasicTickets = value; break;
            }
        }

        private void Notify() => OnPlayerChanged?.Invoke(_state.Clone());
    }
}
