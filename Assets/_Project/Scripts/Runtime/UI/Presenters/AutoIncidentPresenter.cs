using Pawnshop.Core;

namespace Pawnshop.Runtime.UI
{
    /// <summary>旧版界面没有事件弹窗时的兜底：事件一出现就一路选第一个选项，保证早上能正常开门。</summary>
    public sealed class AutoIncidentPresenter : Presenter
    {
        public AutoIncidentPresenter(UIContext context) : base(context)
        {
            Listen<IncidentStartedEvent>(e => Ctx.Log($"【事件】{e.Run.Title}（界面没有事件弹窗，自动选择。请重新搭建游戏界面）"));
            Listen<IncidentUpdatedEvent>(e => Session.ChooseIncidentOption(0));
        }
    }
}
