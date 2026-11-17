using System.Linq;
using NUnit.Framework;
using Pawnshop.Core;
using Pawnshop.Core.Simulation;

namespace Pawnshop.Tests
{
    public class MarketTests
    {
        [Test]
        public void Prices_StayWithinClamp_AfterManyDays()
        {
            var content = SampleContent.Create();
            var market = new Market(content);
            var rng = new SeededRandom(42);

            for (int day = 0; day < 365; day++) market.AdvanceDay(rng);

            foreach (var item in content.Items)
            {
                float m = market.GetMultiplier(item);
                Assert.That(m, Is.InRange(Market.MinMultiplier, Market.MaxMultiplier), item.Id);
            }
        }

        [Test]
        public void WholesalePrice_IsCheaperThanMarketPrice()
        {
            var content = SampleContent.Create();
            var market = new Market(content);
            foreach (var item in content.Items)
                Assert.That(market.GetWholesalePrice(item), Is.LessThanOrEqualTo(market.GetPrice(item)), item.Id);
        }
    }

    public class SessionTests
    {
        private static GameSession NewSession(int seed = 1) => new GameSession(SampleContent.Create(), seed);

        [Test]
        public void SampleContent_PassesValidation()
        {
            CollectionAssert.IsEmpty(SampleContent.Create().Validate());
        }

        [Test]
        public void BuyWholesale_DeductsMoney_AndAddsItem()
        {
            var s = NewSession();
            var item = s.Content.Items[0];
            int price = s.Market.GetWholesalePrice(item);

            Assert.IsTrue(s.BuyWholesale(item));
            Assert.AreEqual(s.Rules.StartingMoney - price, s.Money);
            Assert.AreEqual(1, s.Inventory.Count);
            Assert.AreEqual(price, s.Inventory.Items[0].CostBasis);
        }

        [Test]
        public void BuyWholesale_FailsOutsideMorning()
        {
            var s = NewSession();
            s.OpenShop();
            Assert.IsFalse(s.BuyWholesale(s.Content.Items[0]));
        }

        [Test]
        public void DismissingEveryone_EndsDay_AndPaysRent()
        {
            var s = NewSession();
            s.OpenShop();
            while (s.Phase == DayPhase.Business) s.DismissCustomer();

            Assert.AreEqual(DayPhase.Evening, s.Phase);
            Assert.AreEqual(s.Rules.StartingMoney - s.Rules.DailyRent, s.Money);
            Assert.AreEqual(1, s.History.Count);
        }

        [Test]
        public void SameSeed_ProducesSameCustomers()
        {
            var a = NewSession(7);
            var b = NewSession(7);
            a.OpenShop();
            b.OpenShop();
            Assert.AreEqual(a.CurrentCustomer.Archetype.Id, b.CurrentCustomer.Archetype.Id);
            Assert.AreEqual(a.CurrentCustomer.Intent, b.CurrentCustomer.Intent);
        }
    }

    public class HaggleTests
    {
        /// <summary>找到第一位来卖东西的顾客并开始谈价。</summary>
        private static (GameSession session, HaggleSession haggle) StartSellerHaggle()
        {
            for (int seed = 0; seed < 100; seed++)
            {
                var s = new GameSession(SampleContent.Create(), seed);
                s.OpenShop();
                while (s.Phase == DayPhase.Business && s.CurrentCustomer.Intent != CustomerIntent.Sell) s.DismissCustomer();
                if (s.Phase == DayPhase.Business) return (s, s.BeginHaggle());
            }
            Assert.Fail("没有找到来卖东西的顾客");
            return default;
        }

        [Test]
        public void OfferAtReservation_IsAccepted_AndItemEntersInventory()
        {
            var (s, h) = StartSellerHaggle();
            int moneyBefore = s.Money;
            int price = h.ReservationPrice;

            var result = s.Offer(price);

            Assert.AreEqual(HaggleOutcome.Accepted, result.Outcome);
            Assert.AreEqual(moneyBefore - price, s.Money);
            Assert.IsTrue(s.Inventory.Contains(h.Item));
            Assert.AreEqual(price, h.Item.CostBasis);
        }

        [Test]
        public void Lowball_DrainsPatience_UntilCustomerLeaves()
        {
            var (s, h) = StartSellerHaggle();
            HaggleResult result = default;
            for (int i = 0; i < 20 && !h.IsFinished; i++) result = s.Offer(1);

            Assert.AreEqual(HaggleOutcome.Left, result.Outcome);
            Assert.IsFalse(s.Inventory.Contains(h.Item));
        }

        [Test]
        public void CounterOffer_MovesTowardReservation()
        {
            var (s, h) = StartSellerHaggle();
            int opening = h.CurrentCounter;
            var result = s.Offer(System.Math.Max(1, h.ReservationPrice - 1));
            if (result.Outcome != HaggleOutcome.Countered) Assert.Inconclusive("顾客直接离开，换种子再测");

            // 卖方顾客：开口价高于心理价，还价应下降但不低于心理价
            Assert.That(h.CurrentCounter, Is.LessThanOrEqualTo(opening));
            Assert.That(h.CurrentCounter, Is.GreaterThanOrEqualTo(h.ReservationPrice));
        }

        [Test]
        public void CannotOfferMoreThanCash()
        {
            var (s, h) = StartSellerHaggle();
            var result = s.Offer(s.Money + 1);
            Assert.AreEqual(HaggleOutcome.Invalid, result.Outcome);
            Assert.IsFalse(h.IsFinished);
        }
    }

    public class SimulationTests
    {
        [Test]
        public void Simulation_RunsToCompletion_AndIsDeterministic()
        {
            var content = SampleContent.Create();
            var a = SimulationRunner.Run(content, () => new BaselineStrategy(), 50, 100);
            var b = SimulationRunner.Run(content, () => new BaselineStrategy(), 50, 100);

            Assert.AreEqual(50, a.FinalMoney.Count);
            Assert.AreEqual(50, a.Wins + a.TargetMissed + a.Bankruptcies);
            Assert.IsTrue(a.FinalMoney.SequenceEqual(b.FinalMoney));
        }
    }
}
