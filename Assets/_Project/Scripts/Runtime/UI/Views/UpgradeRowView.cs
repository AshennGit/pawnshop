using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Pawnshop.Runtime.UI
{
    /// <summary>晚上结算界面里的一项店铺升级：名称、说明、购买按钮。</summary>
    public sealed class UpgradeRowView : MonoBehaviour
    {
        [SerializeField] private TMP_Text nameText;
        [SerializeField] private TMP_Text descText;
        [SerializeField] private Button buyButton;
        [SerializeField] private TMP_Text buyLabel;

        public Button BuyButton => buyButton;

        public void Set(string itemName, string description, string buttonLabel, bool interactable)
        {
            nameText.text = itemName;
            descText.text = description;
            buyLabel.text = buttonLabel;
            buyButton.interactable = interactable;
        }
    }
}
