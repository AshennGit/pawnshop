using Pawnshop.Core;
using UnityEngine;

namespace Pawnshop.Runtime.UI
{
    public sealed class InventoryPresenter : Presenter
    {
        private readonly InventoryView _view;

        public InventoryPresenter(UIContext context, InventoryView view) : base(context)
        {
            _view = view;
            Listen<InventoryChangedEvent>(_ => Refresh());
            Listen<ItemAppraisedEvent>(e =>
            {
                Refresh();
                // 从仓库里鉴定成功：那一行的图标扫描显现（不在可视区域里就不播）
                int index = -1;
                for (int i = 0; i < Session.Inventory.Count; i++)
                    if (Session.Inventory.Items[i] == e.Item) index = i;
                if (e.Success && index >= 0 && _view.Rows.TryGetRow(index, out var row)) row.PlayReveal();
            });
            Listen<PhaseChangedEvent>(_ => Refresh()); // 新的一天行情变化，估值跟着变
            // 营业中可以鉴定仓库里的东西：按钮可用与否取决于剩余时间和是否正在谈价
            Listen<TimeChangedEvent>(_ => Refresh());
            Listen<HaggleRoundEvent>(_ => Refresh());
            Listen<CustomerArrivedEvent>(_ => Refresh());
            Refresh();
        }

        private bool CanAppraiseNow(ItemInstance item) => Session.ActiveHaggle == null && Session.CanAppraise(item);

        private void AppraiseFromInventory(ItemInstance item)
        {
            if (CanAppraiseNow(item)) Session.Appraise(item);
        }

        private void Refresh()
        {
            var inv = Session.Inventory;
            _view.SetTitle($"仓库　{inv.Count}/{inv.Capacity}");
            _view.SetEmpty(inv.Count == 0);
            // 虚拟列表只会为看得见的行调用绑定函数
            _view.Rows.SetData(inv.Count, (row, i) => BindRow(row, inv.Items[i]));
        }

        private void BindRow(InventoryRowView row, ItemInstance item)
        {
            var def = item.Definition;
            int value = item.GetKnownValue(Session.Market);

            string tag;
            Color tagColor;
            if (def.IsUnique) { tag = "独一无二"; tagColor = UIColors.Rare; }
            else if (!item.IsAppraised && item.IsTreasure) { tag = "珍品·真伪?"; tagColor = UIColors.Rare; }
            else if (!item.IsAppraised) { tag = "未鉴定"; tagColor = UIColors.Dim; }
            else if (item.IsFake) { tag = "赝品"; tagColor = UIColors.Danger; }
            else
            {
                int margin = value - item.CostBasis;
                tag = margin >= 0 ? $"+{margin}" : margin.ToString();
                tagColor = margin >= 0 ? UIColors.Positive : UIColors.Danger;
            }

            row.Set(Ctx.ItemIcon(def), UIContext.ItemColor(def), def.DisplayName,
                $"成本 {item.CostBasis}　·　市价约 {value}", tag, tagColor);
            row.SetSelectable("鉴定",
                CanAppraiseNow(item) ? () => AppraiseFromInventory(item) : (UnityEngine.Events.UnityAction)null);
            row.SetTooltip(() => ItemTooltip.Build(Ctx, item));
            row.SetRare(item.IsTreasure || def.IsUnique);
        }
    }
}
