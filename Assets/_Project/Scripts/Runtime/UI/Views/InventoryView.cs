using TMPro;
using UnityEngine;

namespace Pawnshop.Runtime.UI
{
    /// <summary>右侧仓库面板。</summary>
    public sealed class InventoryView : MonoBehaviour
    {
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private TMP_Text emptyText;
        [SerializeField] private InventoryRowView rowTemplate;

        private UIList<InventoryRowView> _rows;

        public UIList<InventoryRowView> Rows => _rows ??= new UIList<InventoryRowView>(rowTemplate);

        public void SetTitle(string title) => titleText.text = title;
        public void SetEmpty(bool empty) => emptyText.gameObject.SetActive(empty);
    }
}
