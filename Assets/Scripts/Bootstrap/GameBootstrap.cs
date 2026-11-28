// Bootstrap/GameBootstrap.cs
// Điểm khởi động scene: nạp JSON catalog, khởi tạo Stores, SaveManager, Core & Controller,
// đồng thời cấu hình Canvas dọc 9:16 và điều hướng giữa GachaScreen <-> InventoryScreen.

using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;
using CardGame.Core.Common;
using CardGame.Core.Gacha;
using CardGame.Data.Databases;
using CardGame.Store;
using CardGame.Store.Actions;
using CardGame.Store.Persistence;
using CardGame.UI.Controllers;
using CardGame.UI.Screens;

namespace CardGame.Bootstrap
{
    public class GameBootstrap : MonoBehaviour
    {
        [Header("UI Layout (9:16 Portrait)")]
        [SerializeField] private CanvasScaler    canvasScaler;
        [SerializeField] private GachaScreen     gachaScreen;
        [SerializeField] private InventoryScreen inventoryScreen;

        [Header("Save Settings")]
        [SerializeField] private string saveFileName = "player_save.json";

        private CardDatabase    _cardDb;
        private GachaDatabase   _gachaDb;
        private PlayerStore     _playerStore;
        private CollectionStore _collectionStore;
        private ProgressStore   _progressStore;
        private SaveManager     _saveManager;
        private GachaController _gachaController;

        private void Awake()
        {
            ConfigurePortraitCanvas();

            // Android APK đóng gói StreamingAssets trong .jar nên cần UnityWebRequest ở Start()
            if (!Application.streamingAssetsPath.Contains("://"))
            {
                InitializeDataFromDisk();
                InitializeStoresAndController();
                InitializeScreens();
            }
        }

        private IEnumerator Start()
        {
            if (_gachaController != null)
                yield break;

            yield return InitializeDataAsync();
            InitializeStoresAndController();
            InitializeScreens();
        }

        private void ConfigurePortraitCanvas()
        {
            if (canvasScaler == null) return;
            canvasScaler.uiScaleMode         = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            canvasScaler.referenceResolution = new Vector2(1080f, 1920f); // 9:16 mobile portrait
            canvasScaler.screenMatchMode     = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            canvasScaler.matchWidthOrHeight  = 0.5f;
        }

        private void InitializeDataFromDisk()
        {
            _cardDb  = new CardDatabase();
            _gachaDb = new GachaDatabase();

            _cardDb.LoadFromFile(ResolveDataFilePath("cards.json"));
            _gachaDb.LoadFromFile(ResolveDataFilePath("gacha_pools.json"));
        }

        private IEnumerator InitializeDataAsync()
        {
            _cardDb  = new CardDatabase();
            _gachaDb = new GachaDatabase();

            string cardsJson = null;
            yield return ReadStreamingTextAsync("Data/cards.json", txt => cardsJson = txt);
            if (!string.IsNullOrEmpty(cardsJson))
                _cardDb.LoadFromJson(cardsJson);

            string gachaJson = null;
            yield return ReadStreamingTextAsync("Data/gacha_pools.json", txt => gachaJson = txt);
            if (!string.IsNullOrEmpty(gachaJson))
                _gachaDb.LoadFromJson(gachaJson);
        }

        private static IEnumerator ReadStreamingTextAsync(string relativePath, System.Action<string> onLoaded)
        {
            string baseUri = Application.streamingAssetsPath.TrimEnd('/', '\\');
            string url     = $"{baseUri}/{relativePath.Replace('\\', '/')}";
            using var req  = UnityWebRequest.Get(url);
            yield return req.SendWebRequest();

            if (req.result == UnityWebRequest.Result.Success)
                onLoaded?.Invoke(req.downloadHandler.text);
            else
                Debug.LogError($"[GameBootstrap] Không đọc được StreamingAssets/{relativePath}: {req.error}");
        }

        private void InitializeStoresAndController()
        {
            _playerStore     = new PlayerStore();
            _collectionStore = new CollectionStore(_cardDb);
            _progressStore   = new ProgressStore();

            string savePath = Path.Combine(Application.persistentDataPath, saveFileName);
            _saveManager = new SaveManager(savePath, _playerStore, _collectionStore, _progressStore);

            var loadRes = _saveManager.Load();
            if (!loadRes.IsOk)
                Debug.LogWarning($"[GameBootstrap] Load save thất bại, dùng state mặc định: {loadRes.Error}");

            var rng         = new RngService();
            var gachaSystem = new GachaSystem(rng, _gachaDb.PityConfig);

            _gachaController = new GachaController(
                _cardDb,
                _gachaDb,
                gachaSystem,
                _playerStore,
                _collectionStore,
                _progressStore,
                _saveManager);
        }

        private void InitializeScreens()
        {
            if (gachaScreen != null)
            {
                gachaScreen.Initialize(
                    _gachaController,
                    _playerStore,
                    _progressStore,
                    ShowInventoryScreen);
            }

            if (inventoryScreen != null)
            {
                inventoryScreen.Initialize(
                    _gachaController,
                    _collectionStore,
                    ShowGachaScreen);
            }

            ShowGachaScreen();
        }

        public void ShowGachaScreen()
        {
            if (gachaScreen     != null) gachaScreen.gameObject.SetActive(true);
            if (inventoryScreen != null) inventoryScreen.gameObject.SetActive(false);
        }

        public void ShowInventoryScreen()
        {
            if (gachaScreen     != null) gachaScreen.gameObject.SetActive(false);
            if (inventoryScreen != null) inventoryScreen.gameObject.SetActive(true);
        }

        private static string ResolveDataFilePath(string fileName)
        {
            // 1. Đường dẫn chuẩn Unity StreamingAssets
            string standardPath = Path.Combine(Application.streamingAssetsPath, "Data", fileName);
            if (File.Exists(standardPath))
                return standardPath;

            // 2. Fallback theo cấu trúc thư mục hiện tại (StreamingAssets/ nằm cùng cấp Assets/)
            string projectRootPath = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "StreamingAssets", "Data", fileName));
            if (File.Exists(projectRootPath))
                return projectRootPath;

            return standardPath;
        }

        // ── Dev Testing Helpers trong Unity Inspector ─────────────────────

        [ContextMenu("Dev/Add 1600 Gems")]
        private void DevAddGems()
        {
            _playerStore?.Dispatch(new AddCurrencyAction(CurrencyType.Gem, 1600));
            _saveManager?.Save();
        }

        [ContextMenu("Dev/Reset Save")]
        private void DevResetSave()
        {
            _saveManager?.DeleteSave();
            _playerStore?.RestoreState(new PlayerState());
            _collectionStore?.RestoreState(null);
            _progressStore?.RestoreState(null);
            gachaScreen?.Initialize(_gachaController, _playerStore, _progressStore, ShowInventoryScreen);
            inventoryScreen?.Initialize(_gachaController, _collectionStore, ShowGachaScreen);
        }
    }
}
