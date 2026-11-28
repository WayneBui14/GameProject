// Store/Persistence/SaveManager.cs
// Pure C# — Save/Load atomic cho PlayerStore, CollectionStore và ProgressStore.

using System;
using System.Collections.Generic;
using System.IO;
using CardGame.Core.Common;
using CardGame.Core.Gacha;
using CardGame.Data.Definitions;
using CardGame.Data.Parsers;

namespace CardGame.Store.Persistence
{
    public sealed class SaveManager
    {
        private readonly string          _savePath;
        private readonly PlayerStore     _playerStore;
        private readonly CollectionStore _collectionStore;
        private readonly ProgressStore   _progressStore;

        public string SavePath => _savePath;

        public SaveManager(
            string saveFilePath,
            PlayerStore playerStore,
            CollectionStore collectionStore,
            ProgressStore progressStore)
        {
            _savePath        = saveFilePath;
            _playerStore     = playerStore ?? throw new ArgumentNullException(nameof(playerStore));
            _collectionStore = collectionStore ?? throw new ArgumentNullException(nameof(collectionStore));
            _progressStore   = progressStore ?? throw new ArgumentNullException(nameof(progressStore));
        }

        public Result Save()
        {
            if (string.IsNullOrWhiteSpace(_savePath))
                return Result.Fail("Save path is empty.");

            try
            {
                string dir = Path.GetDirectoryName(_savePath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                    Directory.CreateDirectory(dir);

                var payload = BuildPayload();
                string json = SimpleJson.Stringify(payload, pretty: true);

                // Atomic write qua file tạm để tránh mất save nếu crash giữa chừng
                string tmpPath = _savePath + ".tmp";
                File.WriteAllText(tmpPath, json);

                if (File.Exists(_savePath))
                    File.Delete(_savePath);
                File.Move(tmpPath, _savePath);

                return Result.Ok;
            }
            catch (Exception ex)
            {
                return Result.Fail($"Lỗi lưu file save: {ex.Message}");
            }
        }

        public Result Load()
        {
            if (string.IsNullOrWhiteSpace(_savePath) || !File.Exists(_savePath))
                return Result.Ok; // Chưa có save — giữ state khởi tạo mặc định

            try
            {
                string json = File.ReadAllText(_savePath);
                if (string.IsNullOrWhiteSpace(json))
                    return Result.Fail("File save rỗng.");

                var root = SimpleJson.ParseObject(json);
                var data = ParsePayload(root);

                _playerStore.RestoreState(data.Player);
                _collectionStore.RestoreState(data.Collection);
                _progressStore.RestoreState(data.PityStates);

                return Result.Ok;
            }
            catch (Exception ex)
            {
                return Result.Fail($"Lỗi đọc file save: {ex.Message}");
            }
        }

        public void DeleteSave()
        {
            if (!string.IsNullOrEmpty(_savePath) && File.Exists(_savePath))
                File.Delete(_savePath);
        }

        private Dictionary<string, object> BuildPayload()
        {
            var p = _playerStore.State;
            var playerDict = new Dictionary<string, object>
            {
                ["playerName"]   = p.PlayerName,
                ["level"]        = p.Level,
                ["gems"]         = p.Gems,
                ["coins"]        = p.Coins,
                ["stamina"]      = p.Stamina,
                ["basicTickets"] = p.BasicTickets
            };

            var collectionList = new List<object>(_collectionStore.Cards.Count);
            foreach (var c in _collectionStore.Cards)
            {
                collectionList.Add(new Dictionary<string, object>
                {
                    ["instanceId"]  = c.InstanceId,
                    ["cardId"]      = c.CardId,
                    ["level"]       = c.Level,
                    ["exp"]         = c.Exp,
                    ["copiesOwned"] = c.CopiesOwned
                });
            }

            var pityDict = new Dictionary<string, object>();
            foreach (var kv in _progressStore.ExportPityStates())
            {
                pityDict[kv.Key] = new Dictionary<string, object>
                {
                    ["poolId"]                    = kv.Value.PoolId,
                    ["totalPulls"]                = kv.Value.TotalPulls,
                    ["pullsSinceLastSsrPlus"]     = kv.Value.PullsSinceLastSsrPlus,
                    ["pullsSinceLastUr"]          = kv.Value.PullsSinceLastUr,
                    ["firstTenPullGuaranteeUsed"] = kv.Value.FirstTenPullGuaranteeUsed,
                    ["timesUsed"]                 = kv.Value.TimesUsed
                };
            }

            return new Dictionary<string, object>
            {
                ["version"]    = 1,
                ["player"]     = playerDict,
                ["collection"] = collectionList,
                ["pityStates"] = pityDict
            };
        }

        private static SaveData ParsePayload(Dictionary<string, object> root)
        {
            var data = new SaveData
            {
                Version = SimpleJson.GetInt(root, "version", 1)
            };

            var pObj = SimpleJson.GetObject(root, "player");
            if (pObj != null)
            {
                data.Player = new PlayerState
                {
                    PlayerName   = SimpleJson.GetString(pObj, "playerName", "Summoner"),
                    Level        = Math.Max(1, SimpleJson.GetInt(pObj, "level", 1)),
                    Gems         = Math.Max(0, SimpleJson.GetInt(pObj, "gems", 0)),
                    Coins        = Math.Max(0, SimpleJson.GetInt(pObj, "coins", 0)),
                    Stamina      = Math.Max(0, SimpleJson.GetInt(pObj, "stamina", 60)),
                    BasicTickets = Math.Max(0, SimpleJson.GetInt(pObj, "basicTickets", 0))
                };
            }

            var cList = SimpleJson.GetList(root, "collection");
            if (cList != null)
            {
                foreach (var item in cList)
                {
                    if (item is not Dictionary<string, object> c) continue;
                    string cardId = SimpleJson.GetString(c, "cardId");
                    if (string.IsNullOrEmpty(cardId)) continue;

                    data.Collection.Add(new CardInstance(cardId, SimpleJson.GetString(c, "instanceId"))
                    {
                        Level       = Math.Max(1, SimpleJson.GetInt(c, "level", 1)),
                        Exp         = Math.Max(0, SimpleJson.GetInt(c, "exp", 0)),
                        CopiesOwned = Math.Max(1, SimpleJson.GetInt(c, "copiesOwned", 1))
                    });
                }
            }

            var pDict = SimpleJson.GetObject(root, "pityStates");
            if (pDict != null)
            {
                foreach (var kv in pDict)
                {
                    if (kv.Value is not Dictionary<string, object> s) continue;
                    data.PityStates[kv.Key] = new PityState(kv.Key)
                    {
                        TotalPulls                = Math.Max(0, SimpleJson.GetInt(s, "totalPulls", 0)),
                        PullsSinceLastSsrPlus     = Math.Max(0, SimpleJson.GetInt(s, "pullsSinceLastSsrPlus", 0)),
                        PullsSinceLastUr          = Math.Max(0, SimpleJson.GetInt(s, "pullsSinceLastUr", 0)),
                        FirstTenPullGuaranteeUsed = SimpleJson.GetBool(s, "firstTenPullGuaranteeUsed", false),
                        TimesUsed                 = Math.Max(0, SimpleJson.GetInt(s, "timesUsed", 0))
                    };
                }
            }

            return data;
        }
    }
}
