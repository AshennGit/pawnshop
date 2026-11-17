using Pawnshop.Core;

namespace Pawnshop.Runtime.UI
{
    public sealed class ReportPresenter : Presenter
    {
        private readonly ReportView _view;

        public ReportPresenter(UIContext context, ReportView view) : base(context)
        {
            _view = view;
            Listen<PhaseChangedEvent>(_ => Refresh());
            OnClick(_view.NextButton, Next);
            Refresh();
        }

        private void Next()
        {
            if (Session.Phase == DayPhase.Evening) Session.StartNextDay();
            else if (Session.Phase == DayPhase.GameOver) Ctx.Restart();
        }

        private void Refresh()
        {
            if (Session.Phase == DayPhase.Evening) ShowDay(Session.Today);
            else if (Session.Phase == DayPhase.GameOver) ShowGameOver();
        }

        private void ShowDay(DayReport r)
        {
            string up = UIColors.Tag(UIColors.Positive), down = UIColors.Tag(UIColors.Danger), dim = UIColors.Tag(UIColors.Dim);
            string rent = r.RentMissed
                ? $"<color={down}>没交上房租！连续 {Session.MissedRentStreak}/{Session.Rules.MaxMissedRentDays} 天就会破产</color>"
                : $"房租　-{r.RentPaid}";
            string net = r.NetChange >= 0 ? $"<color={up}>+{r.NetChange}</color>" : $"<color={down}>{r.NetChange}</color>";

            string body =
                $"卖货收入　<color={up}>+{r.Revenue}</color>\n" +
                $"进货 / 收购　<color={down}>-{r.Spent}</color>\n" +
                $"卖出毛利　{r.GrossProfit}\n" +
                $"{rent}\n\n" +
                $"成交 {r.Deals} 单　·　接待 {r.CustomersServed} 人　·　<color={dim}>错过 {r.CustomersMissed} 人</color>\n\n" +
                $"资金　{r.StartMoney} → {r.EndMoney}　（{net}）\n" +
                $"<color={dim}>距目标 {Session.Rules.TargetMoney} 还剩 {Session.Rules.TotalDays - r.Day} 天</color>";

            _view.Set($"第 {r.Day} 天 · 打烊结算", UIColors.Primary, body, "进入下一天");
        }

        private void ShowGameOver()
        {
            var color = Session.Result == GameResult.Won ? UIColors.Positive : UIColors.Danger;
            string body =
                $"{DisplayText.Result(Session.Result)}\n\n" +
                $"最终资金　{Session.Money}\n目标资金　{Session.Rules.TargetMoney}\n经营天数　{Session.History.Count}\n\n" +
                $"<color={UIColors.Tag(UIColors.Dim)}>本局种子 {Session.Seed}</color>";
            _view.Set(Session.Result == GameResult.Won ? "经营成功" : "经营结束", color, body, "重新开始");
        }
    }
}
