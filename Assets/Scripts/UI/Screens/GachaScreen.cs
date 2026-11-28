// UI/Screens/GachaScreen.cs
// Màn hình Gacha cơ bản cho mobile dọc (9:16):
//   - Nút Quay 1 và Quay 10 tiêu tốn Gem trong PlayerStore
//   - Hiển thị danh sách thẻ vừa quay + tag NEW/DUP/PITY
//   - Hiển thị trạng thái Pity (SSR Hard Pity / Soft Pity / UR Pity)
//   - Không chứa logic nghiệp vụ; mọi xử lý đi qua GachaController.

using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using CardGame.Core.Gacha;
using CardGame.Data.Definitions;
using CardGame.Store;
using CardGame.UI.Components;
using CardGame.UI.Controllers;

namespace CardGame.UI.Screens
{
    public class GachaScreen : MonoBehaviour
    {
        [Header("Currency & Header")]
        [SerializeField] private TMP_Text gemBalanceText;
        [SerializeField] private Button   openInventoryButton;

        [Header("Banner Selection")]
        [SerializeField] private TMP_Text bannerNameText;
        [SerializeField] private TMP_Text bannerDescText;
        [SerializeField] private Button   prevBannerButton;
        [SerializeField] private Button   nextBannerButton;

        [Header("Pity Status")]
        [SerializeField] private TMP_Text ssrPityText;
        [SerializeField] private TMP_Text urPityText;
        [SerializeField] private Slider   ssrPitySlider;
        [SerializeField] private TMP_Text softPityTagText;

        [Header("Pull Buttons")]
        [SerializeField] private Button   pullSingleButton;
        [SerializeField] private TMP_Text pullSingleCostText;
        [SerializeField] private Button   pullTenButton;
        [SerializeField] private TMP_Text pullTenCostText;

        [Header("Result Display")]
        [SerializeField] private GameObject          resultPanelRoot;
        [SerializeField] private Transform           resultGridContainer;
        [SerializeField] private GachaResultItemView resultItemPrefab;
        [SerializeField] private TMP_Text            resultHeaderText;

        [Header("Feedback")]
        [SerializeField] private TMP_Text feedbackText;

        private GachaController _controller;
        private PlayerStore     _playerStore;
        private ProgressStore   _progressStore;

        private readonly List<GachaPoolDef>        _pools      = new();
        private readonly List<GachaResultItemView> _resultPool = new();
        private int                                _poolIndex;
        private Action                             _onOpenInventory;
        private bool                               _isBound;

        public void Initialize(
            GachaController controller,
            PlayerStore playerStore,
            ProgressStore progressStore,
            Action onOpenInventory)
        {
            UnbindEvents();

            _controller      = controller;
            _playerStore     = playerStore;
            _progressStore   = progressStore;
            _onOpenInventory = onOpenInventory;

            _pools.Clear();
            var activePools = _controller.GetActivePools();
            if (activePools != null)
                _pools.AddRange(activePools);

            _poolIndex = 0;

            BindEvents();
            HideResults();
            ClearFeedback();
            RefreshAll();
        }

        private void OnEnable()
        {
            if (_isBound)
                RefreshAll();
        }

        private void OnDestroy()
        {
            UnbindEvents();
        }

        private void BindEvents()
        {
            if (_isBound) return;

            if (_playerStore != null)
                _playerStore.OnPlayerChanged += HandlePlayerChanged;

            if (_progressStore != null)
                _progressStore.OnPityChanged += HandlePityChanged;

            if (pullSingleButton != null)
                pullSingleButton.onClick.AddListener(OnPullSingleClicked);

            if (pullTenButton != null)
                pullTenButton.onClick.AddListener(OnPullTenClicked);

            if (prevBannerButton != null)
                prevBannerButton.onClick.AddListener(() => SwitchBanner(-1));

            if (nextBannerButton != null)
                nextBannerButton.onClick.AddListener(() => SwitchBanner(1));

            if (openInventoryButton != null)
                openInventoryButton.onClick.AddListener(() => _onOpenInventory?.Invoke());

            _isBound = true;
        }

        private void UnbindEvents()
        {
            if (!_isBound) return;

            if (_playerStore != null)
                _playerStore.OnPlayerChanged -= HandlePlayerChanged;

            if (_progressStore != null)
                _progressStore.OnPityChanged -= HandlePityChanged;

            if (pullSingleButton != null)
                pullSingleButton.onClick.RemoveListener(OnPullSingleClicked);

            if (pullTenButton != null)
                pullTenButton.onClick.RemoveListener(OnPullTenClicked);

            if (prevBannerButton != null)
                prevBannerButton.onClick.RemoveAllListeners();

            if (nextBannerButton != null)
                nextBannerButton.onClick.RemoveAllListeners();

            if (openInventoryButton != null)
                openInventoryButton.onClick.RemoveAllListeners();

            _isBound = false;
        }

        private void HandlePlayerChanged(PlayerState state)
        {
            RefreshCurrencyAndButtons();
        }

        private void HandlePityChanged(string pityKey, PityState state)
        {
            RefreshBannerAndPity();
        }

        private void SwitchBanner(int delta)
        {
            if (_pools.Count <= 1) return;
            _poolIndex = (_poolIndex + delta + _pools.Count) % _pools.Count;
            HideResults();
            ClearFeedback();
            RefreshAll();
        }

        private GachaPoolDef CurrentPool =>
            _pools.Count > 0 && _poolIndex >= 0 && _poolIndex < _pools.Count
                ? _pools[_poolIndex]
                : null;

        private void OnPullSingleClicked() => ExecutePull(isTenPull: false);
        private void OnPullTenClicked()    => ExecutePull(isTenPull: true);

        private void ExecutePull(bool isTenPull)
        {
            var pool = CurrentPool;
            if (pool == null)
            {
                ShowFeedback("Không có banner nào khả dụng.");
                return;
            }

            ClearFeedback();

            var result = isTenPull
                ? _controller.PullTen(pool.Id)
                : _controller.PullSingle(pool.Id);

            if (!result.IsOk)
            {
                ShowFeedback(result.Error);
                RefreshAll();
                return;
            }

            RenderResults(result.Value);
            RefreshAll();
        }

        private void RefreshAll()
        {
            RefreshCurrencyAndButtons();
            RefreshBannerAndPity();
        }

        private void RefreshCurrencyAndButtons()
        {
            if (_playerStore != null && gemBalanceText != null)
                gemBalanceText.text = $"{_playerStore.Gems:N0} Gem";

            var pool = CurrentPool;
            if (pool == null || _controller == null)
            {
                SetButtonState(pullSingleButton, false, pullSingleCostText, "-");
                SetButtonState(pullTenButton, false, pullTenCostText, "-");
                return;
            }

            int singleCost = _controller.GetPullCost(pool.Id, isTenPull: false);
            int tenCost    = _controller.GetPullCost(pool.Id, isTenPull: true);

            bool canSingle = _controller.CanPull(pool.Id, isTenPull: false, out _);
            bool canTen    = _controller.CanPull(pool.Id, isTenPull: true, out _);

            // Lưu ý: giữ nút bấm được hoặc cập nhật text đỏ để người chơi vẫn nhận được thông báo rõ nếu bấm khi thiếu Gem
            if (pullSingleCostText != null)
            {
                pullSingleCostText.text  = $"{singleCost} Gem";
                pullSingleCostText.color = canSingle ? Color.white : new Color(1f, 0.4f, 0.4f);
            }

            if (pullTenCostText != null)
            {
                pullTenCostText.text  = $"{tenCost} Gem";
                pullTenCostText.color = canTen ? Color.white : new Color(1f, 0.4f, 0.4f);
            }

            bool hasBannerUses = _controller.GetPityStatus(pool.Id).RemainingUsage != 0;
            if (pullSingleButton != null) pullSingleButton.interactable = hasBannerUses;
            if (pullTenButton    != null) pullTenButton.interactable    = hasBannerUses;
        }

        private void RefreshBannerAndPity()
        {
            var pool = CurrentPool;
            bool multiPool = _pools.Count > 1;
            if (prevBannerButton != null) prevBannerButton.gameObject.SetActive(multiPool);
            if (nextBannerButton != null) nextBannerButton.gameObject.SetActive(multiPool);

            if (pool == null || _controller == null)
            {
                if (bannerNameText != null) bannerNameText.text = "Không có Banner";
                if (bannerDescText != null) bannerDescText.text = string.Empty;
                return;
            }

            if (bannerNameText != null) bannerNameText.text = pool.Name;
            if (bannerDescText != null) bannerDescText.text = pool.Description ?? string.Empty;

            var pity = _controller.GetPityStatus(pool.Id);

            if (ssrPityText != null)
            {
                ssrPityText.text = pity.RemainingUsage == 0
                    ? "Đã hết lượt quay banner này"
                    : $"Pity SSR+: {pity.PullsSinceSsr}/{pity.HardPityThreshold} (còn {pity.PullsUntilHardPity})";
            }

            if (urPityText != null)
                urPityText.text = $"Pity UR: {pity.PullsSinceUr}/{pity.UrPityThreshold} (còn {pity.PullsUntilUrPity})";

            if (ssrPitySlider != null)
            {
                ssrPitySlider.maxValue = Mathf.Max(1, pity.HardPityThreshold);
                ssrPitySlider.value    = pity.PullsSinceSsr;
            }

            if (softPityTagText != null)
            {
                softPityTagText.gameObject.SetActive(pity.IsSoftPityActive);
                if (pity.IsSoftPityActive)
                    softPityTagText.text = "SOFT PITY (+3%/pull)";
            }
        }

        private void RenderResults(GachaPullSummary summary)
        {
            if (summary == null || summary.Items == null) return;

            if (resultPanelRoot != null)
                resultPanelRoot.SetActive(true);

            if (resultHeaderText != null)
                resultHeaderText.text = $"Kết quả ({summary.Items.Count} thẻ) — Đã tiêu {summary.GemSpent} Gem";

            EnsurePoolSize(summary.Items.Count);

            for (int i = 0; i < _resultPool.Count; i++)
            {
                if (i < summary.Items.Count)
                {
                    _resultPool[i].Bind(summary.Items[i]);
                }
                else
                {
                    _resultPool[i].gameObject.SetActive(false);
                }
            }
        }

        private void EnsurePoolSize(int required)
        {
            if (resultItemPrefab == null || resultGridContainer == null) return;

            while (_resultPool.Count < required)
            {
                var instance = Instantiate(resultItemPrefab, resultGridContainer);
                instance.gameObject.SetActive(false);
                _resultPool.Add(instance);
            }
        }

        private void HideResults()
        {
            if (resultPanelRoot != null)
                resultPanelRoot.SetActive(false);

            foreach (var item in _resultPool)
                item.gameObject.SetActive(false);
        }

        private void ShowFeedback(string message)
        {
            if (feedbackText == null) return;
            feedbackText.gameObject.SetActive(!string.IsNullOrEmpty(message));
            feedbackText.text = message ?? string.Empty;
        }

        private void ClearFeedback() => ShowFeedback(string.Empty);

        private static void SetButtonState(Button btn, bool interactable, TMP_Text label, string text)
        {
            if (btn != null) btn.interactable = interactable;
            if (label != null) label.text = text;
        }
    }
}
