// UI/Components/CardView.cs
// Widget dùng lại để hiển thị 1 thẻ bài trên Gacha result và Inventory grid.

using TMPro;
using UnityEngine;
using UnityEngine.UI;
using CardGame.Data.Definitions;

namespace CardGame.UI.Components
{
    public class CardView : MonoBehaviour
    {
        [Header("Core Display")]
        [SerializeField] private Image    artworkImage;
        [SerializeField] private Image    rarityFrameImage;
        [SerializeField] private Image    elementBadgeImage;
        [SerializeField] private TMP_Text nameText;
        [SerializeField] private TMP_Text rarityText;
        [SerializeField] private TMP_Text elementText;

        [Header("Optional Badges")]
        [SerializeField] private GameObject copiesBadgeRoot;
        [SerializeField] private TMP_Text   copiesText;

        public void Bind(CardDef def, int copiesCount = 1, bool showCopiesBadge = false)
        {
            if (def == null)
            {
                gameObject.SetActive(false);
                return;
            }

            gameObject.SetActive(true);

            if (nameText != null)
                nameText.text = def.Name;

            if (rarityText != null)
                rarityText.text = def.Rarity.ToString();

            if (elementText != null)
                elementText.text = def.Element.ToString();

            if (rarityFrameImage != null)
                rarityFrameImage.color = GetRarityColor(def.Rarity);

            if (elementBadgeImage != null)
                elementBadgeImage.color = GetElementColor(def.Element);

            if (artworkImage != null)
            {
                Sprite sprite = !string.IsNullOrEmpty(def.Artwork)
                    ? Resources.Load<Sprite>($"Art/Cards/{def.Artwork}")
                    : null;

                artworkImage.sprite = sprite;
                // Nếu chưa có asset artwork, giữ tinted placeholder theo hệ để nhìn rõ
                artworkImage.color = sprite != null ? Color.white : GetPlaceholderArtColor(def.Element);
            }

            if (copiesBadgeRoot != null)
                copiesBadgeRoot.SetActive(showCopiesBadge && copiesCount > 1);

            if (copiesText != null)
                copiesText.text = $"x{copiesCount}";
        }

        public static Color GetRarityColor(Rarity rarity) => rarity switch
        {
            Rarity.N   => new Color(0.55f, 0.58f, 0.62f), // Xám
            Rarity.R   => new Color(0.24f, 0.56f, 0.92f), // Xanh dương
            Rarity.SR  => new Color(0.95f, 0.76f, 0.18f), // Vàng
            Rarity.SSR => new Color(0.68f, 0.30f, 0.90f), // Tím
            Rarity.UR  => new Color(0.92f, 0.22f, 0.24f), // Đỏ
            _          => Color.white
        };

        public static Color GetElementColor(Element element) => element switch
        {
            Element.Fire    => new Color(0.90f, 0.30f, 0.20f),
            Element.Water   => new Color(0.20f, 0.58f, 0.90f),
            Element.Nature  => new Color(0.25f, 0.72f, 0.35f),
            Element.Light   => new Color(0.95f, 0.85f, 0.35f),
            Element.Dark    => new Color(0.45f, 0.25f, 0.60f),
            Element.Neutral => new Color(0.65f, 0.65f, 0.70f),
            _               => Color.gray
        };

        private static Color GetPlaceholderArtColor(Element element)
        {
            Color c = GetElementColor(element);
            return new Color(c.r * 0.6f, c.g * 0.6f, c.b * 0.6f, 1f);
        }
    }
}
