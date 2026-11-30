using System;
using System.Collections.Generic;
using System.Linq;

namespace Pawnshop.Core.Simulation
{
    public sealed class ItemStats
    {
        public string ItemId;
        public string DisplayName;
        public int SoldCount;
        public long TotalProfit;
        public int BoughtFromCustomers;
        public int FakesBought;

        public float AverageProfit => SoldCount > 0 ? (float)TotalProfit / SoldCount : 0f;
    }

    public sealed class SimulationReport
    {
        public string StrategyName;
        public int Runs;
        public int Days;
        public int Wins;
        public int TargetMissed;
        public int Bankruptcies;
        public double ElapsedMilliseconds;

        /// <summary>每局的最终资金。</summary>
        public readonly List<int> FinalMoney = new List<int>();

        /// <summary>下标 0 为开局资金，下标 d 为第 d 天结束时的资金。</summary>
        public float[] AverageMoneyByDay;
        public float[] P10MoneyByDay;
        public float[] P90MoneyByDay;

        /// <summary>每局结束时的净资产 = 现金 + 库存按市价估值。</summary>
        public readonly List<int> FinalNetWorth = new List<int>();

        public readonly Dictionary<string, ItemStats> Items = new Dictionary<string, ItemStats>();

        // ---- 顾客漏斗 ----
        public int CustomersServed;
        public int SalesClosed;     // 卖给顾客
        public int PurchasesClosed; // 从顾客收购
        public int Walkouts;        // 砍价砍跑了

        // ---- 珍品 ----
        public int TreasuresBought;
        public int TreasuresSold;
        public long TreasureProfit;
        public int Exposures;       // 卖赝品珍品败露（每次拘留 JailDays 天）

        // ---- 每日事件 ----
        public int IncidentsTriggered;

        public float WinRate => Runs > 0 ? (float)Wins / Runs : 0f;
        public float BankruptRate => Runs > 0 ? (float)Bankruptcies / Runs : 0f;
        public float AverageFinalMoney => FinalMoney.Count > 0 ? (float)FinalMoney.Average() : 0f;
        public float AverageFinalNetWorth => FinalNetWorth.Count > 0 ? (float)FinalNetWorth.Average() : 0f;
    }

    /// <summary>
    /// 批量模拟：用指定策略跑 N 局完整游戏并汇总统计。不依赖 Unity，可在编辑器工具、单元测试或命令行中运行。
    /// </summary>
    public static class SimulationRunner
    {
        /// <summary>单局最多处理的步数，防止策略写错导致死循环。</summary>
        private const int MaxStepsPerRun = 100000;

        public static SimulationReport Run(GameContent content, Func<IPlayerStrategy> strategyFactory, int runs, int baseSeed)
        {
            if (content == null) throw new ArgumentNullException(nameof(content));
            if (strategyFactory == null) throw new ArgumentNullException(nameof(strategyFactory));

            var watch = System.Diagnostics.Stopwatch.StartNew();
            int days = content.Rules.TotalDays;
            var report = new SimulationReport { Runs = runs, Days = days };
            var curves = new List<float[]>(runs);

            foreach (var item in content.Items)
            {
                report.Items[item.Id] = new ItemStats { ItemId = item.Id, DisplayName = item.DisplayName };
            }

            for (int run = 0; run < runs; run++)
            {
                var strategy = strategyFactory();
                report.StrategyName = strategy.Name;

                var session = new GameSession(content, baseSeed + run);
                session.Events.Subscribe<DealClosedEvent>(e => RecordDeal(report, e));
                session.Events.Subscribe<CustomerLeftEvent>(e => report.CustomersServed++);
                session.Events.Subscribe<HaggleRoundEvent>(e =>
                {
                    if (e.Result.Outcome == HaggleOutcome.Left) report.Walkouts++;
                });
                session.Events.Subscribe<FakeExposedEvent>(e => report.Exposures++);
                session.Events.Subscribe<IncidentStartedEvent>(e => report.IncidentsTriggered++);

                PlayToEnd(session, strategy);

                switch (session.Result)
                {
                    case GameResult.Won: report.Wins++; break;
                    case GameResult.TargetMissed: report.TargetMissed++; break;
                    case GameResult.Bankrupt: report.Bankruptcies++; break;
                }
                report.FinalMoney.Add(session.Money);
                report.FinalNetWorth.Add(session.Money + session.Inventory.Items.Sum(i => i.GetKnownValue(session.Market)));
                curves.Add(BuildMoneyCurve(session, days));
            }

            report.AverageMoneyByDay = new float[days + 1];
            report.P10MoneyByDay = new float[days + 1];
            report.P90MoneyByDay = new float[days + 1];
            var column = new float[curves.Count];
            for (int d = 0; d <= days; d++)
            {
                for (int i = 0; i < curves.Count; i++) column[i] = curves[i][d];
                Array.Sort(column);
                report.AverageMoneyByDay[d] = column.Length > 0 ? column.Average() : 0f;
                report.P10MoneyByDay[d] = Percentile(column, 0.1f);
                report.P90MoneyByDay[d] = Percentile(column, 0.9f);
            }

            report.ElapsedMilliseconds = watch.Elapsed.TotalMilliseconds;
            return report;
        }

        private static void PlayToEnd(GameSession session, IPlayerStrategy strategy)
        {
            for (int step = 0; step < MaxStepsPerRun && session.Phase != DayPhase.GameOver; step++)
            {
                switch (session.Phase)
                {
                    case DayPhase.Morning:
                        if (session.ActiveIncident != null)
                        {
                            strategy.PlayIncident(session);
                            // 策略没把事件处理完时一直选第一个，保证流程推进
                            for (int guard = 0; guard < 64 && session.ActiveIncident != null; guard++)
                                session.ChooseIncidentOption(0);
                        }
                        strategy.PlayMorning(session);
                        session.OpenShop();
                        break;

                    case DayPhase.Business:
                        var before = session.CurrentCustomer;
                        strategy.PlayCustomer(session);
                        // 策略没有处理完顾客时强制送走，保证流程推进
                        if (session.Phase == DayPhase.Business && session.CurrentCustomer == before)
                            session.DismissCustomer();
                        break;

                    case DayPhase.Evening:
                        strategy.PlayEvening(session);
                        session.StartNextDay();
                        break;
                }
            }

            if (session.Phase != DayPhase.GameOver)
                throw new InvalidOperationException($"种子 {session.Seed} 的模拟超过最大步数仍未结束，检查策略或规则。");
        }

        private static void RecordDeal(SimulationReport report, DealClosedEvent e)
        {
            if (e.Customer.Intent == CustomerIntent.Buy) report.SalesClosed++;
            else report.PurchasesClosed++;

            if (e.Item.IsTreasure)
            {
                if (e.Customer.Intent == CustomerIntent.Buy) { report.TreasuresSold++; report.TreasureProfit += e.Profit; }
                else report.TreasuresBought++;
            }

            if (!report.Items.TryGetValue(e.Item.Definition.Id, out var stats)) return;

            if (e.Customer.Intent == CustomerIntent.Buy)
            {
                stats.SoldCount++;
                stats.TotalProfit += e.Profit;
            }
            else
            {
                stats.BoughtFromCustomers++;
                if (e.Item.IsFake) stats.FakesBought++;
            }
        }

        private static float[] BuildMoneyCurve(GameSession session, int days)
        {
            var curve = new float[days + 1];
            curve[0] = session.Rules.StartingMoney;
            float last = curve[0];
            for (int d = 1; d <= days; d++)
            {
                var day = session.History.FirstOrDefault(h => h.Day == d);
                if (day != null) last = day.EndMoney;
                curve[d] = last; // 提前破产的局，之后的天数沿用最后的资金
            }
            return curve;
        }

        private static float Percentile(float[] sorted, float p)
        {
            if (sorted.Length == 0) return 0f;
            int index = (int)Math.Round((sorted.Length - 1) * p);
            return sorted[index];
        }
    }
}
