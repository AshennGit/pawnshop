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
            Listen<ItemAppraisedEvent>(e => Ctx.Log($"  鉴定了{e.Item.Definition.DisplayName}：" +
                (e.Item.IsFake ? Colored("赝品！", UIColors.Danger) : $"正品，品质 {e.Item.Quality:0.00}")));
            Listen<DayEndedEvent>(e => Ctx.Log($"第 {e.Report.Day} 天打烊，资金 {e.Report.EndMoney}（{e.Report.NetChange:+0;-0;0}）"));
            Listen<PhaseChangedEvent>(e =>
            {
                if (e.Phase == DayPhase.Morning) Ctx.Log(Colored($"—— 第 {e.Day} 天 ——", UIColors.Primary));
            });

            Ctx.Log(Colored($"—— 第 {Session.Day} 天 ——", UIColors.Primary));
            Ctx.Log("先去批发市场进点货吧。");
        }

        private void OnCustomerArrived(CustomerArrivedEvent e)
        {
            var c = e.Customer;
            Ctx.Log(c.Intent == CustomerIntent.Buy
                ? $"【{c.DisplayName}】想买点{DisplayText.Category(c.WantedCategory)}类的东西。"
                : $"【{c.DisplayName}】想卖掉一件{c.OfferedItem.Definition.DisplayName}。");
        }

        private void OnHaggleRound(HaggleRoundEvent e)
        {
            switch (e.Result.Outcome)
            {
                case HaggleOutcome.Countered:
                    Ctx.Log($"  对方还价 {e.Result.Price}（{DisplayText.Mood(e.Result.Mood)}）");
                    break;
                case HaggleOutcome.Left:
                    Ctx.Log(Colored("  对方摇摇头走了。", UIColors.Danger));
                    break;
            }
        }

        private void OnDealClosed(DealClosedEvent e)
        {
            Ctx.Log(e.Customer.Intent == CustomerIntent.Buy
                ? Colored($"  成交！卖出{e.Item.Definition.DisplayName}，收入 {e.Price}，利润 {e.Profit:+0;-0;0}", UIColors.Positive)
                : Colored($"  成交！以 {e.Price} 收下{e.Item.Definition.DisplayName}", UIColors.Positive));
        }

        private static string Colored(string text, UnityEngine.Color color) => $"<color={UIColors.Tag(color)}>{text}</color>";
    }
}
