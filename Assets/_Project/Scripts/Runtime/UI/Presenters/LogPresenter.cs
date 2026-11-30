using Pawnshop.Core;

namespace Pawnshop.Runtime.UI
{
    /// <summary>把游戏事件翻译成日志文字。</summary>
    public sealed class LogPresenter : Presenter
    {
        public LogPresenter(UIContext context) : base(context)
        {
            Listen<CustomerArrivedEvent>(OnCustomerArrived);
            Listen<HaggleRoundEvent>(OnHaggleRound);
            Listen<DealClosedEvent>(OnDealClosed);
            Listen<GiftReceivedEvent>(OnGiftReceived);
            Listen<ItemAppraisedEvent>(OnAppraised);
            Listen<FakeExposedEvent>(OnExposed);
            Listen<CustomerWalkedOutEvent>(OnWalkedOut);
            Listen<ShopUpgradedEvent>(OnUpgraded);
            Listen<DayEndedEvent>(OnDayEnded);
            Listen<PhaseChangedEvent>(e =>
            {
                if (e.Phase == DayPhase.Business)
                {
                    Ctx.Log($"开门营业，今天有 {Session.CustomersToday} 位客人上门。");
                    return;
                }
                if (e.Phase != DayPhase.Morning) return;
                Ctx.Log(Colored($"—— 第 {e.Day} 天 ——", UIColors.Primary));
                var history = Session.History;
                if (history.Count > 0 && history[history.Count - 1].Jailed)
                    Ctx.Log(Colored("你从拘留所里出来了。行情已经变了，先去批发市场看看吧。", UIColors.Accent));
            });

            Ctx.Log(Colored($"—— 第 {Session.Day} 天 ——", UIColors.Primary));
            if (Session.Phase == DayPhase.Morning)
                Ctx.Log("先去批发市场进点货吧。");
            else
                Ctx.Log(Colored($"读取存档：第 {Session.Day} 天打烊后，资金 {Session.Money:N0}。", UIColors.Accent));
        }

        private void OnAppraised(ItemAppraisedEvent e)
        {
            string name = e.Item.Definition.DisplayName;
            if (!e.Success)
            {
                Ctx.Log(Colored($"  鉴定{name}：翻来覆去看了半天，没看出门道。", UIColors.Dim));
                return;
            }
            Ctx.Log($"  鉴定了{name}：" +
                    (e.Item.IsFake ? Colored("赝品！", UIColors.Danger) : $"正品，品质 {e.Item.Quality:0.00}"));
        }

        private void OnWalkedOut(CustomerWalkedOutEvent e)
        {
            if (e.Reason == WalkOutReason.AppraisalFailures)
            {
                Ctx.Log(Colored("  对方看你接连鉴定失手，摇摇头走了：「这店的眼力不行啊。」", UIColors.Danger));
                if (e.CustomersLostTomorrow > 0)
                    Ctx.Log(Colored($"  店铺声誉下降，明天少来 {e.CustomersLostTomorrow} 位客人。", UIColors.Danger));
            }
            else
            {
                Ctx.Log(Colored("  对方等得不耐烦，转身走了。", UIColors.Danger));
            }
        }

        private void OnUpgraded(ShopUpgradedEvent e)
        {
            if (e.Upgrade == ShopUpgrade.AppraiseTool)
                Ctx.Log(Colored($"购入{DisplayText.ToolName(e.Value)}（-{e.Price}），鉴定难度降低 {Session.Rules.ToolDifficultyCut(e.Value):0%}。", UIColors.Accent));
            else
                Ctx.Log(Colored($"花 {e.Price} 做了店铺推广，明天多来 {e.Value} 位客人。", UIColors.Accent));
        }

        private void OnExposed(FakeExposedEvent e)
        {
            Ctx.Log(Colored("  " + DisplayText.Exposed(e.Customer.Class, $"【{e.Customer.DisplayName}】", e.Item.Definition.DisplayName),
                UIColors.Danger));
            Ctx.Log(Colored($"  {e.Item.Definition.DisplayName}被没收，你将被拘留 {e.JailDays} 天。今天提前打烊。", UIColors.Danger));
        }

        private void OnDayEnded(DayEndedEvent e)
        {
            var r = e.Report;
            if (r.Jailed)
            {
                string rent = r.RentMissed ? Colored("房租没交上！", UIColors.Danger) : $"房租 -{r.RentPaid}";
                Ctx.Log(Colored($"第 {r.Day} 天 · 在拘留所里度过，{rent}，资金 {r.EndMoney}", UIColors.Dim));
                return;
            }
            Ctx.Log($"第 {r.Day} 天打烊，资金 {r.EndMoney}（{r.NetChange:+0;-0;0}）");
        }

        private void OnCustomerArrived(CustomerArrivedEvent e)
        {
            var c = e.Customer;
            string classTag = DisplayText.ClassTag(c);
            string who = classTag.Length == 0 ? $"【{c.DisplayName}】"
                : $"【{c.DisplayName}<size=80%><color={UIColors.Tag(UIColors.ForClass(c.Class))}>·{classTag}</color></size>】";
            if (!string.IsNullOrEmpty(c.Archetype.Greeting))
                Ctx.Log($"{who}：“{c.Archetype.Greeting}”");
            else if (c.Intent == CustomerIntent.Buy)
                Ctx.Log($"{who}想买点{DisplayText.Category(c.WantedCategory)}类的东西。");
            else if (c.OfferedItem.IsTreasure)
                Ctx.Log($"{who}神神秘秘地拿出一件珍品：{Colored(c.OfferedItem.Definition.DisplayName, UIColors.Rare)}。");
            else
                Ctx.Log($"{who}想卖掉一件{c.OfferedItem.Definition.DisplayName}。");
        }

        private void OnHaggleRound(HaggleRoundEvent e)
        {
            switch (e.Result.Outcome)
            {
                case HaggleOutcome.Countered:
                    Ctx.Log(e.Haggle.AcceptsFreeOffer
                        ? $"  对方翻遍了口袋，一个子儿也掏不出来……（{DisplayText.Mood(e.Result.Mood)}）"
                        : $"  对方还价 {e.Result.Price}（{DisplayText.Mood(e.Result.Mood)}）");
                    break;
                case HaggleOutcome.Left:
                    Ctx.Log(Colored("  对方摇摇头走了。", UIColors.Danger));
                    break;
            }
        }

        private void OnDealClosed(DealClosedEvent e)
        {
            if (e.Customer.Intent == CustomerIntent.Buy && e.Price == 0)
            {
                Ctx.Log(Colored($"  你把{e.Item.Definition.DisplayName}白送给了对方。", UIColors.Accent));
                return;
            }
            Ctx.Log(e.Customer.Intent == CustomerIntent.Buy
                ? Colored($"  成交！卖出{e.Item.Definition.DisplayName}，收入 {e.Price}，利润 {e.Profit:+0;-0;0}", UIColors.Positive)
                : Colored($"  成交！以 {e.Price} 收下{e.Item.Definition.DisplayName}", UIColors.Positive));
        }

        private void OnGiftReceived(GiftReceivedEvent e)
        {
            string thanks = e.Customer.Archetype.FreeFoodThanks;
            if (!string.IsNullOrEmpty(thanks)) Ctx.Log(Colored($"  【{e.Customer.DisplayName}】“{thanks}”", UIColors.Accent));
            Ctx.Log(Colored($"  获得特殊物品：{e.Item.Definition.DisplayName}", UIColors.Rare));
        }

        private static string Colored(string text, UnityEngine.Color color) => $"<color={UIColors.Tag(color)}>{text}</color>";
    }
}
