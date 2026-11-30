using Pawnshop.Core;

namespace Pawnshop.Runtime.UI
{
    public sealed class HudPresenter : Presenter
    {
        private readonly HudView _view;

        public HudPresenter(UIContext context, HudView view) : base(context)
        {
            _view = view;
            Listen<PhaseChangedEvent>(_ => Refresh(false));
            Listen<MoneyChangedEvent>(e => _view.SetMoney(e.NewValue, animate: true));
            Listen<CustomerArrivedEvent>(_ => RefreshCustomers());
            Listen<InventoryChangedEvent>(_ => _view.SetInventory(Session.Inventory.Count, Session.Inventory.Capacity));
            OnConfirm(_view.MenuButton, Ctx.ReturnToMenu);
            Refresh(false);
        }

        private void Refresh(bool animateMoney)
        {
            var s = Session;
            _view.SetPhase(DisplayText.Phase(s.Phase));
            _view.SetDay(s.Day, s.Rules.TotalDays);
            _view.SetMoney(s.Money, animateMoney);
            _view.SetGoal(s.Rules.TargetMoney);
            _view.SetRent(s.Rules.DailyRent);
            _view.SetInventory(s.Inventory.Count, s.Inventory.Capacity);
            _view.SetCustomersVisible(s.Phase == DayPhase.Business);
            RefreshCustomers();
        }

        private void RefreshCustomers()
        {
            int left = Session.CustomersWaiting + (Session.CurrentCustomer != null ? 1 : 0);
            _view.SetCustomers(left, Session.CustomersToday);
        }
    }
}
