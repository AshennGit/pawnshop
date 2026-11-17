namespace Pawnshop.Core.Simulation
{
    /// <summary>模拟器用的「虚拟玩家」，只能通过 GameSession 的公开 API 操作，和真人玩家看到的信息一致。</summary>
    public interface IPlayerStrategy
    {
        string Name { get; }

        /// <summary>早上进货，结束后由模拟器调用 OpenShop。</summary>
        void PlayMorning(GameSession session);

        /// <summary>处理当前顾客，应以成交、顾客离开或 DismissCustomer 结束。</summary>
        void PlayCustomer(GameSession session);
    }
}
