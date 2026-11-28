// UI/Screens/InventoryScreen.cs
// Màn hình Kho thẻ (Inventory) cho màn hình dọc mobile (9:16):
//   - Lưới 3 cột tự co giãn theo chiều rộng viewport
//   - ScrollRect cuộn dọc mượt với inertia & elastic clamp
//   - Object pooling cell để tránh Instantiate/Destroy gây giật khung hình
//   - Hiển thị trạng thái rỗng rõ ràng khi chưa có thẻ nào.

using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using CardGame.Data.Definitions;
using CardGame.Store;
using CardGame.UI.Components;
using CardGame.UI.Controllers;

namespace CardGame.UI.Screens
{
    public class InventoryScreen : MonoBehaviour
    {
        [Header("Header & Navigation")]
        [SerializeField] private TMP_Text countSummaryText;
        [SerializeField] private Button   backToGachaButton;

        [Header("9:16 Scrollable Grid")]
        [SerializeField] private ScrollRect        scrollRect;
        [SerializeField] private RectTransform     viewportRect;
        [SerializeField] private GridLayoutGroup   gridLayout;
        [SerializeField] private ContentSizeFitter contentSizeFitter;
        [SerializeField] private InventoryCardCell cardCellPrefab;

        [Header("Grid Layout Tuning (9:16 Portrait)")]
        [SerializeField] private int   columnCount     = 3;
        [SerializeField] private float cardAspectRatio = 1.38f; // Chiều cao = 1.38 × chiều rộng
        [SerializeField] private float cellSpacing     = 20f;
        [SerializeField] private float gridPadding     = 24f;

        [Header("Empty State")]
        [SerializeField] private GameObject emptyStateRoot;
        [SerializeField] private TMP_Text   emptyStateText;

        private GachaController _controller;
        private CollectionStore _collectionStore;
        private Action          _onBackToGacha;

        private readonly List<InventoryCardCell> _cellPool = new();
        private bool                             _isBound;
        private float                            _lastViewportWidth;

        public void Initialize(
            GachaController controller,
            CollectionStore collectionStore,
            Action onBackToGacha)
        {
            UnbindEvents();

            _controller      = controller;
            _collectionStore = collectionStore;
            _onBackToGacha   = onBackToGacha;

            ConfigureScrollAndGrid();
            BindEvents();
            RefreshGrid(resetScrollToTop: true);
        }

        private void OnEnable()
        {
            if (_isBound)
            {
                UpdateResponsiveCellSize();
                RefreshGrid(resetScrollToTop: false);
            }
        }

        private void OnRectTransformDimensionsChange()
        {
            if (_isBound)
                UpdateResponsiveCellSize();
        }

        private void OnDestroy()
        {
            UnbindEvents();
        }

        private void BindEvents()
        {
            if (_isBound) return;

            if (_collectionStore != null)
                _collectionStore.OnCollectionChanged += HandleCollectionChanged;

            if (backToGachaButton != null)
                backToGachaButton.onClick.AddListener(() => _onBackToGacha?.Invoke());

            _isBound = true;
        }

        private void UnbindEvents()
        {
            if (!_isBound) return;

            if (_collectionStore != null)
                _collectionStore.OnCollectionChanged -= HandleCollectionChanged;

            if (backToGachaButton != null)
                backToGachaButton.onClick.RemoveAllListeners();

            _isBound = false;
        }

        private void HandleCollectionChanged(IReadOnlyList<CardInstance> _)
        {
            if (gameObject.activeInHierarchy)
                RefreshGrid(resetScrollToTop: false);
        }

        private void ConfigureScrollAndGrid()
        {
            if (scrollRect != null)
            {
                scrollRect.vertical         = true;
                scrollRect.horizontal       = false;
                scrollRect.inertia          = true;
                scrollRect.decelerationRate = 0.135f; // Mượt tiêu chuẩn iOS/Android
                scrollRect.movementType     = ScrollRect.MovementType.Elastic;
                scrollRect.elasticity       = 0.1f;
                scrollRect.scrollSensitivity = 25f;
            }

            if (gridLayout != null)
            {
                int pad = Mathf.RoundToInt(gridPadding);
                gridLayout.padding         = new RectOffset(pad, pad, pad, pad);
                gridLayout.spacing         = new Vector2(cellSpacing, cellSpacing);
                gridLayout.constraint      = GridLayoutGroup.Constraint.FixedColumnCount;
                gridLayout.constraintCount = Mathf.Max(1, columnCount);
                gridLayout.startCorner     = GridLayoutGroup.Corner.UpperLeft;
                gridLayout.startAxis       = GridLayoutGroup.Axis.Horizontal;
                gridLayout.childAlignment  = TextAnchor.UpperLeft;
            }

            if (contentSizeFitter != null)
            {
                contentSizeFitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
                contentSizeFitter.verticalFit   = ContentSizeFitter.FitMode.PreferredSize;
            }

            UpdateResponsiveCellSize();
        }

        private void UpdateResponsiveCellSize()
        {
            if (gridLayout == null) return;

            RectTransform targetRect = viewportRect != null
                ? viewportRect
                : scrollRect != null ? scrollRect.viewport : null;

            if (targetRect == null) return;

            float width = targetRect.rect.width;
            if (width <= 1f || Mathf.Approximately(width, _lastViewportWidth))
                return;

            _lastViewportWidth = width;
            int cols = Mathf.Max(1, columnCount);
            float usableWidth = width - (gridPadding * 2f) - (cellSpacing * (cols - 1));
            float cellWidth   = Mathf.Max(80f, Mathf.Floor(usableWidth / cols));
            float cellHeight  = Mathf.Floor(cellWidth * cardAspectRatio);

            gridLayout.cellSize = new Vector2(cellWidth, cellHeight);
        }

        public void RefreshGrid(bool resetScrollToTop)
        {
            if (_controller == null || _collectionStore == null) return;

            List<InventoryCardViewModel> items = _controller.GetInventorySorted();
            bool isEmpty = items.Count == 0;

            if (countSummaryText != null)
                countSummaryText.text = $"Kho thẻ: {_collectionStore.UniqueCount} loại ({_collectionStore.TotalCopies} thẻ)";

            if (emptyStateRoot != null)
                emptyStateRoot.SetActive(isEmpty);

            if (emptyStateText != null && isEmpty)
                emptyStateText.text = "Kho thẻ đang trống.\nHãy quay Gacha để sưu tầm thẻ đầu tiên!";

            if (scrollRect != null)
                scrollRect.gameObject.SetActive(!isEmpty);

            if (!isEmpty)
            {
                EnsurePoolSize(items.Count);
                for (int i = 0; i < _cellPool.Count; i++)
                {
                    if (i < items.Count)
                        _cellPool[i].Bind(items[i]);
                    else
                        _cellPool[i].gameObject.SetActive(false);
                }

                if (gridLayout != null)
                    LayoutRebuilder.ForceRebuildLayoutImmediate(gridLayout.GetComponent<RectTransform>());

                if (resetScrollToTop && scrollRect != null)
                    scrollRect.verticalNormalizedPosition = 1f;
            }
            else
            {
                for (int i = 0; i < _cellPool.Count; i++)
                    _cellPool[i].gameObject.SetActive(false);
            }
        }

        private void EnsurePoolSize(int required)
        {
            if (cardCellPrefab == null || gridLayout == null) return;

            Transform parent = gridLayout.transform;
            while (_cellPool.Count < required)
            {
                var cell = Instantiate(cardCellPrefab, parent);
                cell.gameObject.SetActive(false);
                _cellPool.Add(cell);
            }
        }
    }
}
