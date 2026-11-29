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

        private const float JailLineInterval = 0.7f;

        private void Next()
        {
            if (_view.IsPlaying) return;

            if (Session.Phase == DayPhase.Evening)
            {
                if (Session.JailDaysRemaining > 0) PlayJail();
                else Session.StartNextDay();
            }
            else if (Session.Phase == DayPhase.GameOver) Ctx.ReturnToMenu();
        }

        /// <summary>
        /// 拘留快进：先逐行显示被关押的每一天，再让 Core 一次性结算这些天（房租、行情）。
        /// 动画只是表现，实际结果以 Core 为准（房租明细会写进日志）。
        /// </summary>
        private void PlayJail()
        {
            int days = Session.JailDaysRemaining;
            int last = System.Math.Min(Session.Day + days, Session.Rules.TotalDays);
            string dim = UIColors.Tag(UIColors.Dim);

            var lines = new System.Collections.Generic.List<string>();
            string[] flavor = { "铁门关上了。", "隔壁的人整夜都在咳嗽。", "你数着墙上的裂缝。", "看守说你的店门口贴了封条。" };
            for (int d = Session.Day + 1; d <= last; d++)
                lines.Add($"第 {d} 天　·　拘留中　<color={dim}>{flavor[(d - Session.Day - 1) % flavor.Length]}</color>");
            lines.Add($"<color={dim}>……</color>");

            _view.PlaySequence("拘留所", UIColors.Danger, lines, JailLineInterval, Session.StartNextDay);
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

            string exposed = "";
            if (r.ExposedItem != null)
            {
                string who = $"【{r.ExposedBy.DisplayName}】";
                exposed =
                    $"<size=85%><color={down}>{DisplayText.Exposed(r.ExposedBy.Class, who, r.ExposedItem.Definition.DisplayName)}\n" +
                    $"{r.ExposedItem.Definition.DisplayName}被没收。接下来 {Session.JailDaysRemaining} 天你将在拘留所里度过：" +
                    $"店铺歇业，房租照交。</color></size>\n\n";
            }

            string incident = "";
            if (!string.IsNullOrEmpty(r.IncidentTitle))
            {
                string money = r.IncidentMoney == 0 ? ""
                    : r.IncidentMoney > 0 ? $"　<color={up}>+{r.IncidentMoney}</color>" : $"　<color={down}>{r.IncidentMoney}</color>";
                incident = $"今日事件　{r.IncidentTitle}{money}\n";
            }

            string body = exposed + incident +
                $"卖货收入　<color={up}>+{r.Revenue}</color>\n" +
                $"进货 / 收购　<color={down}>-{r.Spent}</color>\n" +
                $"卖出毛利　{r.GrossProfit}\n" +
                $"{rent}\n\n" +
                $"成交 {r.Deals} 单　·　接待 {r.CustomersServed} 人　·　<color={dim}>错过 {r.CustomersMissed} 人</color>\n\n" +
                $"资金　{r.StartMoney} → {r.EndMoney}　（{net}）\n" +
                $"<color={dim}>距目标 {Session.Rules.TargetMoney} 还剩 {Session.Rules.TotalDays - r.Day} 天</color>";

            int jail = Session.JailDaysRemaining;
            if (jail > 0)
                _view.Set($"第 {r.Day} 天 · 东窗事发", UIColors.Danger, body, $"服刑 {jail} 天");
            else
                _view.Set($"第 {r.Day} 天 · 打烊结算", UIColors.Primary, body, "进入下一天");
        }

        private void ShowGameOver()
        {
            var color = Session.Result == GameResult.Won ? UIColors.Positive : UIColors.Danger;
            var history = Session.History;
            var last = history.Count > 0 ? history[history.Count - 1] : null;
            string jailNote = last != null && (last.Jailed || last.ExposedItem != null)
                ? $"<color={UIColors.Tag(UIColors.Dim)}>（最后的日子是在拘留所里度过的）</color>\n" : "";
            string body =
                $"{DisplayText.Result(Session.Result)}\n{jailNote}\n" +
                $"最终资金　{Session.Money}\n目标资金　{Session.Rules.TargetMoney}\n经营天数　{Session.History.Count}\n\n" +
                $"<color={UIColors.Tag(UIColors.Dim)}>本局种子 {Session.Seed}</color>";
            _view.Set(Session.Result == GameResult.Won ? "经营成功" : "经营结束", color, body, "回到主菜单");
        }
    }
}
