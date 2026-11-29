using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Pawnshop.Runtime.UI
{
    /// <summary>早上的批发市场界面。</summary>
    public sealed class MarketView : MonoBehaviour
    {
        [SerializeField] private MarketRowView rowTemplate;
        [Tooltip("填了就用虚拟列表（内容节点上不能有 LayoutGroup）；留空 = 旧版界面，用普通列表")]
        [SerializeField] private ScrollRect virtualScroll;
        [SerializeField] private float rowSpacing = 8f;
        [SerializeField] private TMP_Text hintText;
        [SerializeField] private Button openShopButton;

        private IRowList<MarketRowView> _rows;

        public IRowList<MarketRowView> Rows => _rows ??= virtualScroll != null
            ? new VirtualList<MarketRowView>(virtualScroll, rowTemplate, rowSpacing)
            : (IRowList<MarketRowView>)new UIList<MarketRowView>(rowTemplate);
        public Button OpenShopButton => openShopButton;

        public void SetHint(string hint) => hintText.text = hint;
    }
}
