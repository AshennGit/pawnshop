namespace Pawnshop.Core.Simulation
{
    /// <summary>模拟器用的「虚拟玩家」，只能通过 GameSession 的公开 API 操作，和真人玩家看到的信息一致。</summary>
    public interface IPlayerStrategy
    {
        string Name { get; }

        /// <summary>处理早上的事件（session.ActiveIncident 不为空时调用），应选到事件结束。</summary>
        void PlayIncident(GameSession session);

        /// <summary>早上进货，结束后由模拟器调用 OpenShop。</summary>
        void PlayMorning(GameSession session);

        /// <summary>处理当前顾客，应以成交、顾客离开或 DismissCustomer 结束。</summary>
        void PlayCustomer(GameSession session);

        /// <summary>打烊结算后升级店铺（买鉴定工具、推广），结束后由模拟器调用 StartNextDay。</summary>
        void PlayEvening(GameSession session);
    }
}
