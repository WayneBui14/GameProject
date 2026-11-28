// UI/Components/GachaResultItemView.cs
// Hiển thị 1 thẻ vừa quay được kèm tag NEW / DUP / PITY.

using TMPro;
using UnityEngine;
using CardGame.Core.Gacha;
using CardGame.UI.Controllers;

namespace CardGame.UI.Components
{
    public class GachaResultItemView : MonoBehaviour
    {
        [SerializeField] private CardView   cardView;
        [SerializeField] private GameObject newBadge;
        [SerializeField] private GameObject duplicateBadge;
        [SerializeField] private TMP_Text   duplicateText;
        [SerializeField] private GameObject pityBadge;
        [SerializeField] private TMP_Text   pityBadgeText;

        public void Bind(GachaPullItemViewModel item)
        {
            if (item == null || item.Card == null)
            {
                gameObject.SetActive(false);
                return;
            }

            gameObject.SetActive(true);
            if (cardView != null)
                cardView.Bind(item.Card, item.CopiesAfter, showCopiesBadge: false);

            if (newBadge != null)
                newBadge.SetActive(item.IsNew);

            if (duplicateBadge != null)
                duplicateBadge.SetActive(!item.IsNew);

            if (duplicateText != null && !item.IsNew)
                duplicateText.text = $"DUP (x{item.CopiesAfter})";

            if (pityBadge != null)
                pityBadge.SetActive(item.WasPity);

            if (pityBadgeText != null && item.WasPity)
            {
                pityBadgeText.text = item.PityType switch
                {
                    PityTriggerType.UrPity    => "UR PITY",
                    PityTriggerType.HardPity  => "HARD PITY",
                    PityTriggerType.SoftPity  => "SOFT PITY",
                    PityTriggerType.Guarantee => "GUARANTEE",
                    _                         => "PITY"
                };
            }
        }
    }
}
