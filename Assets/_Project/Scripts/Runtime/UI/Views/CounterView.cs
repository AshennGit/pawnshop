using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Pawnshop.Runtime.UI
{
    /// <summary>白天的柜台界面：左边是顾客窗口，右边是物品信息和砍价区。</summary>
    public sealed class CounterView : MonoBehaviour
    {
        [Header("顾客")]
        [SerializeField] private Image portrait;
        [SerializeField] private TMP_Text customerNameText;
        [SerializeField] private TMP_Text intentText;
        [Tooltip("一句话人设；旧版界面没有这个字段时，人设会接在意图文字后面")]
        [SerializeField] private TMP_Text descriptionText;
        [SerializeField] private TMP_Text moodText;

        [Header("顾客来卖：物品卡")]
        [SerializeField] private GameObject sellerGroup;
        [SerializeField] private Image itemIcon;
        [Tooltip("物品图标特效（珍品流光、鉴定显现）；旧版界面没有时忽略")]
        [SerializeField] private ItemIconEffect itemIconEffect;
        [SerializeField] private TMP_Text itemNameText;
        [SerializeField] private TMP_Text itemInfoText;
        [SerializeField] private TMP_Text appraisalText;
        [SerializeField] private Button appraiseButton;
        [SerializeField] private TMP_Text appraiseLabel;
        [SerializeField] private Button beginHaggleButton;
        [SerializeField] private TMP_Text beginHaggleLabel;

        [Header("顾客来买：从仓库挑货")]
        [SerializeField] private GameObject buyerGroup;
        [SerializeField] private TMP_Text wantedText;
        [SerializeField] private TMP_Text noMatchText;
        [SerializeField] private InventoryRowView choiceTemplate;

        [Header("砍价")]
        [SerializeField] private GameObject haggleGroup;
        [SerializeField] private TMP_Text counterLabelText;
        [SerializeField] private TMP_Text counterPriceText;
        [SerializeField] private TMP_Text priceLabelText;
        [SerializeField] private TMP_InputField priceInput;
        [SerializeField] private Button offerButton;
        [SerializeField] private Button acceptButton;
        [SerializeField] private TMP_Text acceptLabel;

        [SerializeField] private Button dismissButton;

        private UIList<InventoryRowView> _choices;

        public UIList<InventoryRowView> Choices => _choices ??= new UIList<InventoryRowView>(choiceTemplate);
        public Button AppraiseButton => appraiseButton;
        public Button BeginHaggleButton => beginHaggleButton;
        public Button OfferButton => offerButton;
        public Button AcceptButton => acceptButton;
        public Button DismissButton => dismissButton;

        public string PriceInput
        {
            get => priceInput.text;
            set => priceInput.text = value;
        }

        public void SetCustomer(string customerName, string intent, string description, Color portraitColor)
        {
            customerNameText.text = customerName;
            portrait.color = portraitColor;

            if (descriptionText != null)
            {
                intentText.text = intent;
                descriptionText.text = description;
            }
            else
            {
                intentText.text = string.IsNullOrEmpty(description) ? intent : $"{intent}\n<size=80%>{description}</size>";
            }
        }

        public void SetMood(string mood, Color color)
        {
            moodText.text = mood;
            moodText.color = color;
        }

        public void ShowSeller(bool show) => sellerGroup.SetActive(show);
        public void ShowBuyer(bool show) => buyerGroup.SetActive(show);
        public void ShowHaggle(bool show)
        {
            haggleGroup.SetActive(show);
            if (!show) _lastCounterPrice = -1; // 换了顾客 / 换了物品，第一次报价不弹
        }

        private int _lastCounterPrice = -1;
        private SpringPunch _counterPunch;

        private SpringPunch CounterPunch
        {
            get
            {
                if (_counterPunch == null)
                {
                    _counterPunch = counterPriceText.GetComponent<SpringPunch>();
                    if (_counterPunch == null) _counterPunch = counterPriceText.gameObject.AddComponent<SpringPunch>();
                }
                return _counterPunch;
            }
        }

        public void SetItem(Sprite icon, Color iconColor, string itemName, string info, string appraisal, Color appraisalColor)
        {
            itemIcon.sprite = icon;
            itemIcon.enabled = icon != null;
            itemIcon.color = iconColor;
            itemNameText.text = itemName;
            itemInfoText.text = info;
            appraisalText.text = appraisal;
            appraisalText.color = appraisalColor;
        }

        public void SetItemShine(bool shine)
        {
            if (itemIconEffect != null) itemIconEffect.SetShine(shine);
        }

        /// <summary>鉴定成功：图标从上到下扫描显现一次。</summary>
        public void PlayItemReveal()
        {
            if (itemIconEffect != null) itemIconEffect.PlayReveal();
        }

        public void SetAppraiseButton(string label, bool visible, bool interactable)
        {
            appraiseButton.gameObject.SetActive(visible);
            appraiseLabel.text = label;
            appraiseButton.interactable = interactable;
        }

        public void SetBeginHaggleButton(string label, bool visible, bool interactable)
        {
            beginHaggleButton.gameObject.SetActive(visible);
            beginHaggleLabel.text = label;
            beginHaggleButton.interactable = interactable;
        }

        public void SetWanted(string wanted, bool noMatch)
        {
            wantedText.text = wanted;
            noMatchText.gameObject.SetActive(noMatch);
        }

        public void SetHaggle(string counterLabel, int counterPrice, string priceLabel)
        {
            // 顾客改口还价时价格数字弹一下，让玩家注意到「他让步了」
            if (haggleGroup.activeInHierarchy && _lastCounterPrice >= 0 && counterPrice != _lastCounterPrice)
                CounterPunch.Punch(counterPrice > _lastCounterPrice ? 3f : -3f);
            _lastCounterPrice = counterPrice;

            counterLabelText.text = counterLabel;
            counterPriceText.text = counterPrice.ToString("N0");
            priceLabelText.text = priceLabel;
            acceptLabel.text = $"接受 {counterPrice:N0}";
        }
    }
}
