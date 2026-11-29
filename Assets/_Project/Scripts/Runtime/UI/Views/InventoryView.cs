using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Pawnshop.Runtime.UI
{
    /// <summary>右侧仓库面板。</summary>
    public sealed class InventoryView : MonoBehaviour
    {
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private TMP_Text emptyText;
        [SerializeField] private InventoryRowView rowTemplate;
        [Tooltip("填了就用虚拟列表（内容节点上不能有 LayoutGroup）；留空 = 旧版界面，用普通列表")]
        [SerializeField] private ScrollRect virtualScroll;
        [SerializeField] private float rowSpacing = 6f;

        private IRowList<InventoryRowView> _rows;

        public IRowList<InventoryRowView> Rows => _rows ??= virtualScroll != null
            ? new VirtualList<InventoryRowView>(virtualScroll, rowTemplate, rowSpacing)
            : (IRowList<InventoryRowView>)new UIList<InventoryRowView>(rowTemplate);

        public void SetTitle(string title) => titleText.text = title;
        public void SetEmpty(bool empty) => emptyText.gameObject.SetActive(empty);
    }
}
