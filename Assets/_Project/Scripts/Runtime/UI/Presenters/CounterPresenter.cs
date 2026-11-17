using System.Linq;
using Pawnshop.Core;
using UnityEngine;

namespace Pawnshop.Runtime.UI
{
    public sealed class CounterPresenter : Presenter
    {
        private const float SellSuggestMarkup = 1.3f; // 卖货时默认填入的要价倍数
        private const float BuySuggestRatio = 0.5f;   // 收货时默认填入的出价比例

        private readonly CounterView _view;

        public CounterPresenter(UIContext context, CounterView view) : base(context)
        {
            _view = view;

            Listen<CustomerArrivedEvent>(_ => { _view.PriceInput = ""; Refresh(); });
            Listen<HaggleRoundEvent>(_ => Refresh());
            Listen<ItemAppraisedEvent>(_ => Refresh());
            Listen<TimeChangedEvent>(_ => Refresh());
            Listen<InventoryChangedEvent>(_ => Refresh());

            OnClick(_view.AppraiseButton, Appraise);
            OnClick(_view.BeginHaggleButton, BeginBuyFromCustomer);
            OnClick(_view.OfferButton, Offer);
            OnClick(_view.AcceptButton, Accept);
            OnClick(_view.DismissButton, Session.DismissCustomer);

            Refresh();
        }

        // ---------------- 操作 ----------------

        private void Appraise()
        {
            var customer = Session.CurrentCustomer;
            if (customer?.OfferedItem != null) Session.Appraise(customer.OfferedItem);
        }

        private void BeginBuyFromCustomer()
        {
            var haggle = Session.BeginHaggle();
            if (haggle == null) return;
            _view.PriceInput = Mathf.RoundToInt(haggle.Item.GetKnownValue(Session.Market) * BuySuggestRatio).ToString();
            Refresh();
        }

        private void BeginSellToCustomer(ItemInstance item)
        {
            var haggle = Session.BeginHaggle(item);
            if (haggle == null) return;
            _view.PriceInput = Mathf.RoundToInt(item.GetKnownValue(Session.Market) * SellSuggestMarkup).ToString();
            Refresh();
        }

        private void Offer()
        {
            if (!int.TryParse(_view.PriceInput, out int price) || price <= 0)
            {
                Ctx.Log("请输入有效的价格。");
                return;
            }
            if (Session.Offer(price).Outcome == HaggleOutcome.Invalid) Ctx.Log("报价无效：现金不够。");
        }

        private void Accept()
        {
            if (Session.AcceptCounter().Outcome == HaggleOutcome.Invalid) Ctx.Log("现金不够，无法接受。");
        }

        // ---------------- 刷新 ----------------

        private void Refresh()
        {
            var customer = Session.CurrentCustomer;
            if (Session.Phase != DayPhase.Business || customer == null) return;

            var haggle = Session.ActiveHaggle;
            bool isBuyer = customer.Intent == CustomerIntent.Buy;

            _view.SetCustomer(customer.DisplayName,
                isBuyer ? $"想买点{DisplayText.Category(customer.WantedCategory)}类的东西"
                        : $"想卖掉一件{customer.OfferedItem.Definition.DisplayName}",
                UIColors.Primary.WithAlpha(0.55f));

            if (haggle != null) _view.SetMood(DisplayText.Mood(haggle.Mood), MoodColor(haggle.Mood));
            else _view.SetMood("等你开口……", UIColors.Dim);

            _view.ShowSeller(!isBuyer);
            _view.ShowBuyer(isBuyer);
            if (isBuyer) RefreshBuyer(customer, haggle);
            else RefreshSeller(customer, haggle);

            _view.ShowHaggle(haggle != null);
            if (haggle != null)
            {
                _view.SetHaggle(haggle.CustomerIsBuying ? "对方出价" : "对方要价", haggle.CurrentCounter,
                    haggle.CustomerIsBuying ? "你的要价" : "你的出价");
            }
        }

        private void RefreshSeller(Customer customer, HaggleSession haggle)
        {
            var item = customer.OfferedItem;
            var def = item.Definition;

            string appraisal;
            Color appraisalColor;
            if (!item.IsAppraised)
            {
                appraisal = "未鉴定：真伪和品质未知";
                appraisalColor = UIColors.Dim;
            }
            else if (item.IsFake)
            {
                appraisal = "鉴定结果：赝品！几乎一文不值";
                appraisalColor = UIColors.Danger;
            }
            else
            {
                appraisal = $"鉴定结果：正品 · 品质 {item.Quality:0.00} · 估值 {item.GetTrueValue(Session.Market)}";
                appraisalColor = UIColors.Positive;
            }

            _view.SetItem(Ctx.ItemIcon(def), UIContext.ItemColor(def), def.DisplayName,
                $"{DisplayText.Category(def.Category)}　·　标准市价 {Session.Market.GetPrice(def)}", appraisal, appraisalColor);

            int cost = Session.Rules.AppraiseMinutes;
            _view.SetAppraiseButton($"鉴定（{cost} 分钟）", !item.IsAppraised, Session.MinutesLeft >= cost);

            bool full = Session.Inventory.IsFull;
            _view.SetBeginHaggleButton(full ? "仓库已满" : "开始谈价", haggle == null, !full);
        }

        private void RefreshBuyer(Customer customer, HaggleSession haggle)
        {
            if (haggle != null)
            {
                // 已选定商品：只显示正在推销的那一件
                _view.SetWanted($"想买：{DisplayText.Category(customer.WantedCategory)}类　·　正在推销", false);
                _view.Choices.SetCount(1);
                FillChoice(_view.Choices[0], haggle.Item, selectable: false);
                return;
            }

            var matches = Session.Inventory.Items.Where(i => i.Definition.Category == customer.WantedCategory).ToList();
            _view.SetWanted($"想买：{DisplayText.Category(customer.WantedCategory)}类　·　从仓库挑一件给他看", matches.Count == 0);
            _view.Choices.SetCount(matches.Count);
            for (int i = 0; i < matches.Count; i++) FillChoice(_view.Choices[i], matches[i], selectable: true);
        }

        private void FillChoice(InventoryRowView row, ItemInstance item, bool selectable)
        {
            var def = item.Definition;
            row.Set(Ctx.ItemIcon(def), UIContext.ItemColor(def), def.DisplayName,
                $"成本 {item.CostBasis}　·　市价约 {item.GetKnownValue(Session.Market)}", "", UIColors.Dim);
            row.SetSelectable("拿给他看", selectable ? () => BeginSellToCustomer(item) : (UnityEngine.Events.UnityAction)null);
            row.SetTooltip(() => ItemTooltip.Build(Ctx, item));
        }

        private static Color MoodColor(float mood) =>
            mood > 0.5f ? UIColors.Neutral : (mood > 0.25f ? UIColors.Accent : UIColors.Danger);
    }
}
