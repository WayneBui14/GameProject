// UI/Components/InventoryCardCell.cs
// Cell đại diện 1 thẻ trong lưới Inventory (có thể pool để cuộn mượt trên mobile 9:16).

using TMPro;
using UnityEngine;
using CardGame.UI.Controllers;

namespace CardGame.UI.Components
{
    public class InventoryCardCell : MonoBehaviour
    {
        [SerializeField] private CardView cardView;
        [SerializeField] private TMP_Text levelText;

        public void Bind(InventoryCardViewModel vm)
        {
            if (vm == null || vm.Def == null || vm.Instance == null)
            {
                gameObject.SetActive(false);
                return;
            }

            gameObject.SetActive(true);
            if (cardView != null)
                cardView.Bind(vm.Def, vm.Instance.CopiesOwned, showCopiesBadge: true);

            if (levelText != null)
                levelText.text = $"Lv.{vm.Instance.Level}";
        }
    }
}
