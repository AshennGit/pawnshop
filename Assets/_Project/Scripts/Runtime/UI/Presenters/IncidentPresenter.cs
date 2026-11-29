using System.Text;
using Pawnshop.Core;

namespace Pawnshop.Runtime.UI
{
    /// <summary>早上的事件：弹窗显示对话和选项，把选择交给 GameSession，效果写进日志。</summary>
    public sealed class IncidentPresenter : Presenter
    {
        private readonly IncidentView _view;

        public IncidentPresenter(UIContext context, IncidentView view) : base(context)
        {
            _view = view;
            Listen<IncidentStartedEvent>(e =>
            {
                Ctx.Log($"<color={UIColors.Tag(UIColors.Accent)}>【事件】{e.Run.Title}</color>");
                _view.SetTitle(e.Run.Title);
                _view.SetOutcomes(null);
                _view.ShowClose(false);
                _view.Show(true);
            });
            Listen<IncidentUpdatedEvent>(e => ShowStep(e.Run));
            Listen<IncidentEndedEvent>(e => ShowEnd(e.Run));
            Listen<PhaseChangedEvent>(e => { if (e.Phase != DayPhase.Morning) _view.Show(false); });
            OnClick(_view.CloseButton, () => _view.Show(false));

            // 重新绑定界面时（例如回主菜单再读档）事件可能正停在某个对话节点
            var active = Session.ActiveIncident;
            if (active != null && !active.IsFinished)
            {
                _view.SetTitle(active.Title);
                _view.Show(true);
                ShowStep(active);
            }
            else _view.Show(false);
        }

        private void ShowStep(IncidentRun run)
        {
            LogOutcomes(run);
            _view.SetOutcomes(FormatOutcomes(run));
            _view.SetDialogue(run.Current.Speaker, run.Current.Text);
            _view.ShowClose(false);

            var choices = run.Choices;
            _view.Choices.SetCount(choices.Count);
            for (int i = 0; i < choices.Count; i++)
            {
                int index = i;
                string label = choices[i];
                var button = _view.Choices[i];
                button.onClick.RemoveAllListeners(); // 模板克隆出来的按钮在每一步复用，先清掉上一步的回调
                button.onClick.AddListener(() =>
                {
                    Ctx.Log($"<color={UIColors.Tag(UIColors.Dim)}>  > {label}</color>");
                    Session.ChooseIncidentOption(index);
                });
                _view.SetChoiceLabel(i, label);
            }
        }

        private void ShowEnd(IncidentRun run)
        {
            LogOutcomes(run);
            _view.Choices.SetCount(0);
            string outcomes = FormatOutcomes(run);
            _view.SetOutcomes(outcomes);
            if (string.IsNullOrEmpty(outcomes)) _view.SetDialogue("", "事情就这样过去了。");
            _view.ShowClose(true);
        }

        private void LogOutcomes(IncidentRun run)
        {
            foreach (var o in run.Outcomes) Ctx.Log("  " + Colored(o));
        }

        private static string FormatOutcomes(IncidentRun run)
        {
            if (run.Outcomes.Count == 0) return null;
            var sb = new StringBuilder();
            foreach (var o in run.Outcomes)
            {
                if (sb.Length > 0) sb.Append('\n');
                sb.Append("· ").Append(Colored(o));
            }
            return sb.ToString();
        }

        private static string Colored(IncidentOutcome o)
        {
            int sign = DisplayText.IncidentOutcomeSign(o);
            var color = sign > 0 ? UIColors.Positive : sign < 0 ? UIColors.Danger : UIColors.Accent;
            return $"<color={UIColors.Tag(color)}>{DisplayText.IncidentOutcome(o)}</color>";
        }

        public override void Dispose()
        {
            if (_view != null)
                for (int i = 0; i < _view.Choices.Count; i++) _view.Choices[i].onClick.RemoveAllListeners();
            base.Dispose();
        }
    }
}
