using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Pawnshop.Runtime.UI
{
    /// <summary>批发市场的一行商品。</summary>
    public sealed class MarketRowView : MonoBehaviour
    {
        [SerializeField] private Image icon;
        [SerializeField] private TMP_Text nameText;
        [SerializeField] private TMP_Text categoryText;
        [SerializeField] private TMP_Text priceText;
        [SerializeField] private TMP_Text changeText;
        [SerializeField] private TMP_Text stockText;
        [SerializeField] private Button buyButton;
        [SerializeField] private TMP_Text buyLabel;

        public void Set(Sprite iconSprite, Color iconColor, string itemName, string category,
            int marketPrice, float dailyChange, int stock, int wholesalePrice, bool canBuy)
        {
            icon.sprite = iconSprite;
            icon.enabled = iconSprite != null;
            icon.color = iconColor;
            nameText.text = itemName;
            categoryText.text = category;
            priceText.text = $"市价 {marketPrice}";

            if (Mathf.Abs(dailyChange) < 0.005f)
            {
                changeText.text = "—";
                changeText.color = UIColors.Dim;
            }
            else
            {
                changeText.text = (dailyChange > 0 ? "▲" : "▼") + Mathf.Abs(dailyChange).ToString("0%");
                changeText.color = dailyChange > 0 ? UIColors.PriceUp : UIColors.PriceDown;
            }

            stockText.text = stock > 0 ? $"库存 {stock}" : "";
            buyLabel.text = $"进货 {wholesalePrice}";
            buyButton.interactable = canBuy;
        }

        public void SetOnBuy(UnityAction action)
        {
            buyButton.onClick.RemoveAllListeners();
            buyButton.onClick.AddListener(action);
        }
    }
}
