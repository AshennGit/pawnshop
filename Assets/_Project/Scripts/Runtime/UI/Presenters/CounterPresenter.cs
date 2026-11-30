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
            Listen<ItemAppraisedEvent>(e =>
            {
                Refresh();
                if (e.Success && e.Item == Session.CurrentCustomer?.OfferedItem) _view.PlayItemReveal();
            });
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
            var customer = Session.CurrentCustomer;
            var haggle = Session.BeginHaggle(item);
            if (haggle == null) return;

            if (haggle.IsSpecialDeal)
            {
                // 点名要的东西：对方直接报出固定价
                _view.PriceInput = haggle.CurrentCounter.ToString();
                string line = item.Definition.SpecialBuyerLine;
                if (!string.IsNullOrEmpty(line)) Ctx.Log(Colored($"  【{customer.DisplayName}】{line}", UIColors.Rare));
                Refresh();
                return;
            }

            // 珍品买家一律按正品估价，所以赝品也按正品价开口
            int value = item.IsTreasure ? Session.Market.GetPrice(item.Definition) : item.GetKnownValue(Session.Market);
            _view.PriceInput = Mathf.RoundToInt(value * SellSuggestMarkup).ToString();
            if (item.IsTreasure) Ctx.Log($"  【{customer.DisplayName}】{DisplayText.TreasureReaction(customer.Class)}");
            Refresh();
        }

        private void Offer()
        {
            // 0 元只对身无分文的买家有意义（白送），其他时候当作没填
            bool free = Session.ActiveHaggle != null && Session.ActiveHaggle.AcceptsFreeOffer;
            if (!int.TryParse(_view.PriceInput, out int price) || price < 0 || (price == 0 && !free))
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

            var classColor = UIColors.ForClass(customer.Class);
            string greeting = customer.Archetype.Greeting;
            string classTag = DisplayText.ClassTag(customer);
            _view.SetCustomer(
                classTag.Length == 0 ? customer.DisplayName
                    : $"{customer.DisplayName} <size=60%><color={UIColors.Tag(classColor)}>· {classTag}</color></size>",
                !string.IsNullOrEmpty(greeting) ? $"“{greeting}”"
                : isBuyer ? $"想买点{DisplayText.Category(customer.WantedCategory)}类的东西"
                          : $"想卖掉一件{customer.OfferedItem.Definition.DisplayName}",
                customer.Archetype.Description,
                classColor.WithAlpha(0.55f));

            // 耐心记在客人身上：还没开始谈价，当面鉴定也会让他不耐烦
            float mood = haggle != null ? haggle.Mood : Mathf.Clamp01(customer.PatienceLeft / Mathf.Max(0.01f, customer.Patience));
            if (haggle != null || mood < 1f) _view.SetMood(DisplayText.Mood(mood), MoodColor(mood));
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
                appraisal = item.IsTreasure ? "真伪标签未揭晓" : "未鉴定：真伪和品质未知";
                float chance = Session.GetAppraiseChance(item);
                if (chance < 1f) appraisal += $"　·　鉴定把握约 {chance:0%}";
                int chancesLeft = Session.Rules.AppraiseFailuresBeforeLeaving - customer.FailedAppraisals;
                if (chance < 1f && chancesLeft == 1)
                    appraisal += $"　·　{Colored("再失手一次对方就走", UIColors.Danger)}";
                else if (item.FailedAppraisals > 0)
                    appraisal += $"（已失手 {item.FailedAppraisals} 次）";
                appraisalColor = UIColors.Dim;
            }
            else if (item.IsFake)
            {
                appraisal = item.IsTreasure
                    ? $"鉴定结果：赝品！只值约 {item.GetTrueValue(Session.Market)}"
                    : "鉴定结果：赝品！几乎一文不值";
                appraisalColor = UIColors.Danger;
            }
            else
            {
                appraisal = $"鉴定结果：正品 · 品质 {item.Quality:0.00} · 估值 {item.GetTrueValue(Session.Market)}";
                appraisalColor = UIColors.Positive;
            }

            string info = item.IsTreasure
                ? $"{DisplayText.Category(def.Category)}　·　<color={UIColors.Tag(UIColors.Rare)}>珍品</color>　·　" +
                  $"正品约 {Session.Market.GetPrice(def)} / 赝品约 {def.FakeReferencePrice(Session.Market)}"
                : $"{DisplayText.Category(def.Category)}　·　标准市价 {Session.Market.GetPrice(def)}";

            _view.SetItem(Ctx.ItemIcon(def), UIContext.ItemColor(def), def.DisplayName, info, appraisal, appraisalColor);
            _view.SetItemShine(item.IsTreasure);

            // 鉴定要让客人干等，会消耗他的耐心
            _view.SetAppraiseButton(item.FailedAppraisals > 0 ? "再鉴定" : "鉴定", !item.IsAppraised, Session.CanAppraise(item));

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

            var matches = Session.Inventory.Items.Where(i => GameSession.WouldLookAt(customer, i)).ToList();
            _view.SetWanted(customer.Archetype.WantsFoodOnly
                ? "想要：吃的　·　从仓库挑一件拿给对方"
                : $"想买：{DisplayText.Category(customer.WantedCategory)}类　·　从仓库挑一件给他看", matches.Count == 0);
            _view.Choices.SetCount(matches.Count);
            for (int i = 0; i < matches.Count; i++) FillChoice(_view.Choices[i], matches[i], selectable: true);
        }

        private void FillChoice(InventoryRowView row, ItemInstance item, bool selectable)
        {
            var def = item.Definition;
            string tag = "";
            Color tagColor = UIColors.Dim;
            if (def.IsSpecialBuyer(Session.CurrentCustomer.Archetype))
            {
                tag = "对方很感兴趣";
                tagColor = UIColors.Rare;
            }
            else if (item.IsTreasure && (!item.IsAppraised || item.IsFake))
            {
                // 只提示「对方会不会验货」这种公开信息，卖不卖由玩家自己决定
                bool checks = Session.Rules.FakeDetectChance(Session.CurrentCustomer.Class) > 0f;
                tag = item.IsAppraised ? (checks ? "赝品·会验货" : "赝品·看不出") : (checks ? "真伪不明·会验货" : "真伪不明");
                tagColor = checks ? UIColors.Danger : UIColors.Accent;
            }

            row.Set(Ctx.ItemIcon(def), UIContext.ItemColor(def), def.DisplayName,
                $"成本 {item.CostBasis}　·　市价约 {item.GetKnownValue(Session.Market)}", tag, tagColor);
            row.SetRare(item.IsTreasure || def.IsUnique);
            row.SetSelectable("拿给他看", selectable ? () => BeginSellToCustomer(item) : (UnityEngine.Events.UnityAction)null);
            row.SetTooltip(() => ItemTooltip.Build(Ctx, item));
        }

        private static string Colored(string text, Color color) => $"<color={UIColors.Tag(color)}>{text}</color>";

        private static Color MoodColor(float mood) =>
            mood > 0.5f ? UIColors.Neutral : (mood > 0.25f ? UIColors.Accent : UIColors.Danger);
    }
}
