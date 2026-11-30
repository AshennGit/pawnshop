using System;
using System.Linq;

namespace Pawnshop.Core.Simulation
{
    /// <summary>
    /// 基线策略：一个「普通玩家」水平的 AI。用于评估数值——如果基线策略都能轻松通关或必然破产，说明数值需要调整。
    /// 所有参数都是公有字段，可以在经济模拟器窗口里直接调。
    /// </summary>
    [Serializable]
    public sealed class BaselineStrategy : IPlayerStrategy
    {
        /// <summary>早上进货最多花掉（现金 − 房租）的比例。</summary>
        public float MorningBudgetRatio = 0.6f;

        /// <summary>只进价格乘数低于该值的货（越低说明越便宜）。</summary>
        public float MaxBuyMultiplier = 1.1f;

        /// <summary>卖货首次要价 = 估值 × 该系数，之后逐轮降到估值。</summary>
        public float SellMarkup = 1.25f;

        /// <summary>谈判中途顾客还价达到「估值 × 该系数」就接受。</summary>
        public float AcceptCounterRatio = 0.95f;

        /// <summary>卖货底线 = 成本 × 该系数。</summary>
        public float MinSellMargin = 1.05f;

        /// <summary>收货首次出价 / 最高出价相对估值的比例。</summary>
        public float BuyOpenRatio = 0.55f;
        public float BuyMaxRatio = 0.75f;

        /// <summary>估值高于该值的二手货才花时间鉴定。</summary>
        public int AppraiseThreshold = 150;

        public int MaxRounds = 4;

        /// <summary>珍品最多鉴定几次，仍看不出真伪就放弃（不赌）。</summary>
        public int TreasureAppraiseAttempts = 2;

        /// <summary>同一种商品最多囤几件（进货和收货都受限），避免资金压在卖不掉的库存上。</summary>
        public int MaxStockPerItem = 2;

        /// <summary>升级店铺后手里至少要留这么多现金（够进货和交几天房租）。</summary>
        public int UpgradeReserve = 600;

        /// <summary>是否买鉴定工具。工具只对珍品有用，AI 不挑时机地买会拖累资金周转，默认不买。</summary>
        public bool BuyTools = false;

        /// <summary>是否在晚上买店铺推广。</summary>
        public bool BuyPromotion = true;

        public string Name => "基线策略";

        private static int StockOf(GameSession session, ItemDefinition def) =>
            session.Inventory.Items.Count(i => i.Definition == def);

        /// <summary>最后一天只卖不买（清仓）。</summary>
        private static bool IsLastDay(GameSession session) => session.Day >= session.Rules.TotalDays;

        /// <summary>事件选项：-1 = 总是选最后一个（一般是最保守的「婉拒 / 没兴趣」），其他值 = 选第几个（超出范围选最后一个）。</summary>
        public int IncidentChoice = 0;

        public void PlayIncident(GameSession session)
        {
            for (int guard = 0; guard < 64 && session.ActiveIncident != null; guard++)
            {
                int count = session.ActiveIncident.Choices.Count;
                int pick = IncidentChoice < 0 || IncidentChoice >= count ? count - 1 : IncidentChoice;
                session.ChooseIncidentOption(pick);
            }
        }

        public void PlayMorning(GameSession session)
        {
            PlayIncident(session); // 事件处理完才能进货
            if (IsLastDay(session)) return;

            int budget = (int)((session.Money - session.Rules.DailyRent) * MorningBudgetRatio);
            if (budget <= 0) return;

            var candidates = session.Content.Items
                .Where(i => GameSession.IsSoldWholesale(i) && session.Market.GetMultiplier(i) <= MaxBuyMultiplier)
                .OrderBy(i => session.Market.GetMultiplier(i))
                .ToList();

            // 从最便宜的开始轮流各买一件，分散类别
            int spent = 0;
            bool boughtAny = true;
            while (boughtAny && !session.Inventory.IsFull)
            {
                boughtAny = false;
                foreach (var item in candidates)
                {
                    int price = session.Market.GetWholesalePrice(item);
                    if (spent + price > budget || StockOf(session, item) >= MaxStockPerItem) continue;
                    if (!session.BuyWholesale(item)) continue;
                    spent += price;
                    boughtAny = true;
                    if (session.Inventory.IsFull) break;
                }
            }
        }

        public void PlayCustomer(GameSession session)
        {
            var customer = session.CurrentCustomer;
            if (customer == null) return;

            if (customer.Intent == CustomerIntent.Buy) SellToCustomer(session, customer);
            else BuyFromCustomer(session, customer);
        }

        private void SellToCustomer(GameSession session, Customer customer)
        {
            var item = session.Inventory.Items
                .Where(i => i.Definition.Category == customer.WantedCategory && !IsRiskySale(session, i, customer))
                .OrderByDescending(i => i.GetKnownValue(session.Market))
                .FirstOrDefault();

            var haggle = item == null ? null : session.BeginHaggle(item);
            if (haggle == null) { session.DismissCustomer(); return; }

            int value = item.GetKnownValue(session.Market);
            int floor = MathUtil.RoundToInt(item.CostBasis * MinSellMargin);

            for (int round = 0; round < MaxRounds; round++)
            {
                int acceptable = Math.Max(floor, MathUtil.RoundToInt(value * AcceptCounterRatio));
                if (round > 0 && haggle.CurrentCounter >= acceptable) { session.AcceptCounter(); return; }

                float t = MaxRounds > 1 ? round / (MaxRounds - 1f) : 1f;
                int ask = Math.Max(floor, MathUtil.RoundToInt(value * MathUtil.Lerp(SellMarkup, 1f, t)));
                var result = session.Offer(ask);
                if (result.Outcome != HaggleOutcome.Countered) { EnsureDone(session, haggle); return; }
            }

            if (haggle.CurrentCounter >= floor) session.AcceptCounter();
            EnsureDone(session, haggle);
        }

        private void BuyFromCustomer(GameSession session, Customer customer)
        {
            var item = customer.OfferedItem;
            if (IsLastDay(session) || StockOf(session, item.Definition) >= MaxStockPerItem)
            {
                session.DismissCustomer();
                return;
            }

            if (item.IsTreasure)
            {
                // 珍品：真伪不明绝不收，鉴定失败就再试，几次都看不出来就算了
                for (int i = 0; i < TreasureAppraiseAttempts && !item.IsAppraised; i++)
                {
                    if (!session.CanAppraise(item)) break;
                    session.Appraise(item);
                }
                if (session.CurrentCustomer != customer) return; // 鉴定失手或等烦了，客人已经走了
                if (!item.IsAppraised) { session.DismissCustomer(); return; }
            }
            else if (!item.IsAppraised && session.Market.GetPrice(item.Definition) >= AppraiseThreshold)
            {
                session.Appraise(item);
                if (session.CurrentCustomer != customer) return;
            }
            if (item.IsAppraised && item.IsFake) { session.DismissCustomer(); return; }

            var haggle = session.BeginHaggle();
            if (haggle == null) { session.DismissCustomer(); return; }

            int value = item.GetKnownValue(session.Market);
            int ceiling = Math.Min(session.Money, MathUtil.RoundToInt(value * BuyMaxRatio));

            for (int round = 0; round < MaxRounds; round++)
            {
                if (haggle.CurrentCounter <= ceiling) { session.AcceptCounter(); EnsureDone(session, haggle); return; }

                float t = MaxRounds > 1 ? round / (MaxRounds - 1f) : 1f;
                int bid = Math.Min(ceiling, MathUtil.RoundToInt(value * MathUtil.Lerp(BuyOpenRatio, BuyMaxRatio, t)));
                var result = session.Offer(Math.Max(1, bid));
                if (result.Outcome != HaggleOutcome.Countered) { EnsureDone(session, haggle); return; }
            }

            if (haggle.CurrentCounter <= ceiling) session.AcceptCounter();
            EnsureDone(session, haggle);
        }

        /// <summary>手头宽裕就升级店铺（工具默认不买），都要留够 UpgradeReserve 的现金。最后一天打烊直接结束游戏，不会有晚上。</summary>
        public void PlayEvening(GameSession session)
        {
            while (BuyTools && session.CanBuyTool && session.Money - session.NextToolPrice >= UpgradeReserve) session.BuyTool();
            if (BuyPromotion && session.CanBuyPromotion && session.Money - session.Rules.PromotionPrice >= UpgradeReserve)
                session.BuyPromotion();
        }

        /// <summary>真伪不明或已知是赝品的珍品，不卖给能识破的阶级（会被拘留）。</summary>
        private static bool IsRiskySale(GameSession session, ItemInstance item, Customer customer) =>
            item.IsTreasure && (!item.IsAppraised || item.IsFake)
            && session.Rules.FakeDetectChance(customer.Class) > 0f;

        /// <summary>如果这次砍价仍未结束（例如出价无效），就送走顾客，避免卡住。</summary>
        private static void EnsureDone(GameSession session, HaggleSession haggle)
        {
            if (session.ActiveHaggle == haggle) session.DismissCustomer();
        }
    }
}
