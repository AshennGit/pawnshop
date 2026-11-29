using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Pawnshop.Runtime.UI
{
    /// <summary>仓库中的一件物品；在柜台界面也用于「挑一件给顾客看」。</summary>
    public sealed class InventoryRowView : MonoBehaviour
    {
        [SerializeField] private Image icon;
        [SerializeField] private TMP_Text nameText;
        [SerializeField] private TMP_Text detailText;
        [SerializeField] private TMP_Text tagText;
        [SerializeField] private Button selectButton;
        [SerializeField] private TMP_Text selectLabel;
        [SerializeField] private TooltipTrigger tooltip;
        [Tooltip("图标特效（珍品流光、鉴定显现）；旧版界面没有时忽略")]
        [SerializeField] private ItemIconEffect iconEffect;

        public void SetRare(bool rare)
        {
            if (iconEffect != null) iconEffect.SetShine(rare);
        }

        public void PlayReveal()
        {
            if (iconEffect != null) iconEffect.PlayReveal();
        }

        /// <summary>悬停时显示的详细信息；provider 为 null 时不显示。</summary>
        public void SetTooltip(System.Func<TooltipContent> provider)
        {
            if (tooltip != null) tooltip.SetContent(provider);
        }

        public void Set(Sprite iconSprite, Color iconColor, string itemName, string detail, string tag, Color tagColor)
        {
            icon.sprite = iconSprite;
            icon.enabled = iconSprite != null;
            icon.color = iconColor;
            nameText.text = itemName;
            detailText.text = detail;
            tagText.text = tag;
            tagText.color = tagColor;
        }

        /// <summary>action 为 null 时隐藏按钮。</summary>
        public void SetSelectable(string label, UnityAction action)
        {
            if (selectButton == null) return;

            selectButton.onClick.RemoveAllListeners();
            selectButton.gameObject.SetActive(action != null);
            if (action == null) return;

            selectLabel.text = label;
            selectButton.onClick.AddListener(action);
        }
    }
}
