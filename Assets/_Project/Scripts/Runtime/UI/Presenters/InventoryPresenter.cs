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
            Listen<ItemAppraisedEvent>(_ => Refresh());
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
            _view.Rows.SetCount(inv.Count);

            for (int i = 0; i < inv.Count; i++)
            {
                var item = inv.Items[i];
                var def = item.Definition;
                int value = item.GetKnownValue(Session.Market);

                string tag;
                Color tagColor;
                if (!item.IsAppraised && item.IsTreasure) { tag = "珍品·真伪?"; tagColor = UIColors.Rare; }
                else if (!item.IsAppraised) { tag = "未鉴定"; tagColor = UIColors.Dim; }
                else if (item.IsFake) { tag = "赝品"; tagColor = UIColors.Danger; }
                else
                {
                    int margin = value - item.CostBasis;
                    tag = margin >= 0 ? $"+{margin}" : margin.ToString();
                    tagColor = margin >= 0 ? UIColors.Positive : UIColors.Danger;
                }

                _view.Rows[i].Set(Ctx.ItemIcon(def), UIContext.ItemColor(def), def.DisplayName,
                    $"成本 {item.CostBasis}　·　市价约 {value}", tag, tagColor);
                _view.Rows[i].SetSelectable("鉴定",
                    CanAppraiseNow(item) ? () => AppraiseFromInventory(item) : (UnityEngine.Events.UnityAction)null);
                _view.Rows[i].SetTooltip(() => ItemTooltip.Build(Ctx, item));
            }
        }
    }
}
