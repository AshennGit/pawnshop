using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Pawnshop.Runtime.UI
{
    /// <summary>早上的批发市场界面。</summary>
    public sealed class MarketView : MonoBehaviour
    {
        [SerializeField] private MarketRowView rowTemplate;
        [SerializeField] private TMP_Text hintText;
        [SerializeField] private Button openShopButton;

        private UIList<MarketRowView> _rows;

        public UIList<MarketRowView> Rows => _rows ??= new UIList<MarketRowView>(rowTemplate);
        public Button OpenShopButton => openShopButton;

        public void SetHint(string hint) => hintText.text = hint;
    }
}
