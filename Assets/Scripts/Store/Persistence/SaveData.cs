// Store/Persistence/SaveData.cs
// Pure C# DTO tổng hợp trạng thái cần lưu xuống disk.

using System.Collections.Generic;
using CardGame.Core.Gacha;
using CardGame.Data.Definitions;

namespace CardGame.Store.Persistence
{
    public sealed class SaveData
    {
        public int                           Version    = 1;
        public PlayerState                   Player     = new();
        public List<CardInstance>            Collection = new();
        public Dictionary<string, PityState> PityStates = new();
    }
}
