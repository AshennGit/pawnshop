using System.Linq;
using Pawnshop.Core;

namespace Pawnshop.Runtime.UI
{
    public sealed class MarketPresenter : Presenter
    {
        private readonly MarketView _view;

        public MarketPresenter(UIContext context, MarketView view) : base(context)
        {
            _view = view;
            Listen<PhaseChangedEvent>(_ => Refresh());
            Listen<MoneyChangedEvent>(_ => Refresh());
            Listen<InventoryChangedEvent>(_ => Refresh());
            // 事件可能冲击行情；事件处理完之前不能进货和开门
            Listen<MarketChangedEvent>(_ => Refresh());
            Listen<IncidentStartedEvent>(_ => Refresh());
            Listen<IncidentEndedEvent>(_ => Refresh());
            OnClick(_view.OpenShopButton, Session.OpenShop);
            Refresh();
        }

        private void Refresh()
        {
            if (Session.Phase != DayPhase.Morning) return;

            // 珍品不走批发，只能从商人手里收
            var items = Session.Content.Items.Where(GameSession.IsSoldWholesale).ToList();
            var market = Session.Market;
            _view.Rows.SetData(items.Count, (row, i) =>
            {
                var item = items[i];
                int stock = Session.Inventory.Items.Count(x => x.Definition == item);
                int wholesale = market.GetWholesalePrice(item);

                row.Set(Ctx.ItemIcon(item), UIContext.ItemColor(item), item.DisplayName, DisplayText.Category(item.Category),
                    market.GetPrice(item), market.GetDailyChange(item), stock, wholesale, Session.CanBuyWholesale(item));
                row.SetOnBuy(() =>
                {
                    if (Session.BuyWholesale(item)) Ctx.Log($"进货：{item.DisplayName}，花费 {wholesale}");
                });
            });

            _view.OpenShopButton.interactable = Session.CanOpenShop;
            var inv = Session.Inventory;
            _view.SetHint($"批发价 = 市价 × {Session.Rules.WholesalePriceFactor:0.##}　·　仓库 {inv.Count}/{inv.Capacity}　·　今晚房租 {Session.Rules.DailyRent}");
        }
    }
}
