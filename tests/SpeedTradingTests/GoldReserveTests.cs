using System;
using System.Collections.Generic;
using AutoTrader;
using AutoTrader.Config;
using AutoTrader.Report;
using AutoTrader.Trading;
using Xunit;

namespace SpeedTradingTests
{
    /// <summary>
    /// The gold reserve rule of T-0789: no automation may bankrupt the player. E = daily clan expenses, I = daily
    /// running clan income, U = max(0, E - I), R = max(7*U, 3*E) + missing food cost + T, S = 3*E + missing food cost.
    /// T is the pending one-off top-up of clan parties and garrisons; E is what recurs, without T.
    /// The table is shared verbatim by every Schattenwolf mod; each mod computes R itself.
    ///
    /// | # | E | I | missingFood | R | S | comfort allowed |
    /// | T1 | 40 | 0 | 0 | 280 | 120 | no |
    /// | T2 | 40 | 0 | 50 | 330 | 170 | no |
    /// | T3 | 2000 | 2500 | 0 | 6000 | 6000 | yes |
    /// | T4 | 2000 | 1000 | 0 | 7000 | 6000 | yes |
    /// | T5 | 2000 | 2000 | 0 | 6000 | 6000 | yes |
    /// | T6 | 0 | 0 | 0 | 0 | 0 | no |
    /// | T7 | 40 | 30 | 0 | 120 | 120 | yes |
    /// | T8 | 100 | 40 | 0 | 420 | 300 | yes |
    /// | T9 | -5 | -5 | -5 | 0 | 0 | no |
    /// | T10 | 40 | 0 | 0 | 5280 | 120 | no | with T = 5000
    /// | T11 | 2000 | 2500 | 0 | 11000 | 6000 | yes | with T = 5000
    ///
    /// "Comfort allowed" is the income gate; the gold-above-R check applies on top.
    /// </summary>
    [Collection("AutoTraderConfig")]   // writes the static settings
    public class GoldReserveTests
    {
        private const int Covered = 3;
        private const int Uncovered = 7;

        private static GoldReserve Reserve(int expenses, int income, int missingFood = 0)
        {
            return CashFloor.ReserveFor(expenses, 0, income, missingFood, Covered, Uncovered);
        }

        /// <summary>The gold one automatic purchase of this kind may spend; urgent food opens the whole gold.</summary>
        private static int Spendable(ReportReason reason, long gold, GoldReserve reserve, bool equipment = false)
        {
            return CashFloor.SpendableGold(CashFloor.SpendKindOf(reason, equipment), gold, reserve);
        }

        [Theory]
        [InlineData("T1", 40, 0, 0, 280, 120, false)]
        [InlineData("T2", 40, 0, 50, 330, 170, false)]
        [InlineData("T3", 2000, 2500, 0, 6000, 6000, true)]
        [InlineData("T4", 2000, 1000, 0, 7000, 6000, true)]
        [InlineData("T5", 2000, 2000, 0, 6000, 6000, true)]
        [InlineData("T6", 0, 0, 0, 0, 0, false)]
        [InlineData("T7", 40, 30, 0, 120, 120, true)]
        [InlineData("T8", 100, 40, 0, 420, 300, true)]
        [InlineData("T9", -5, -5, -5, 0, 0, false)]
        [InlineData("T10", 40, 0, 0, 5280, 120, false, 5000)]
        [InlineData("T11", 2000, 2500, 0, 11000, 6000, true, 5000)]
        public void SharedTable(string row, int expenses, int income, int missingFood, int reserve, int floor, bool comfort, int topUp = 0)
        {
            GoldReserve result = CashFloor.ReserveFor(expenses, topUp, income, missingFood, Covered, Uncovered);

            Assert.Equal((row, reserve, floor, comfort), (row, result.Reserve, result.EmergencyFloor, result.HasIncome));
        }

        [Fact]
        public void HugeValues_Saturate()
        {
            GoldReserve result = CashFloor.ReserveFor(int.MaxValue, 0, 0, int.MaxValue, 30, 30);

            Assert.Equal(int.MaxValue, result.Reserve);
            Assert.Equal(int.MaxValue, result.EmergencyFloor);
        }

        [Fact]
        public void AHugeTopUp_Saturates_AndANegativeOneCountsAsNothing()
        {
            Assert.Equal(int.MaxValue, CashFloor.ReserveFor(100, int.MaxValue, 0, 50, Covered, Uncovered).Reserve);
            Assert.Equal(700, CashFloor.ReserveFor(100, -5000, 0, 0, Covered, Uncovered).Reserve);
        }

        // The top-up is money vanilla will take once: purchases keep it, the emergency sale and food buys do not.
        [Fact]
        public void TheTopUp_HoldsBackPurchases_ButNeitherSellsNorStarves()
        {
            GoldReserve reserve = CashFloor.ReserveFor(40, 5000, 0, 0, Covered, Uncovered);

            Assert.Equal(0, Spendable(ReportReason.None, 5280, reserve));
            Assert.Equal(1, Spendable(ReportReason.None, 5281, reserve));
            Assert.Equal(880, Spendable(ReportReason.GrainReserve, 1000, reserve));
            Assert.Equal(120, reserve.EmergencyFloor);
        }

        // --- splitting what vanilla reports into E and T ----------------------

        [Theory]
        [InlineData(-12040, new[] { 0, 4000, 9000 }, 6040, 6000)]   // vanilla reports expenses as a negative number
        [InlineData(12040, new[] { 0, 4000, 9000 }, 6040, 6000)]
        [InlineData(-40, new int[0], 40, 0)]
        [InlineData(-40, new[] { 5000, 20000 }, 40, 0)]             // nobody below the threshold
        [InlineData(-3000, new[] { 0 }, 0, 5000)]                   // never below zero
        public void Split_TakesTheTopUpOutOfTheExpenses(int expenses, int[] partyGold, int daily, int topUp)
        {
            ClanExpenses split = ClanExpenses.Split(expenses, partyGold, 5000);

            Assert.Equal((daily, topUp), (split.Daily, split.PendingTopUp));
        }

        [Fact]
        public void Split_Saturates()
        {
            ClanExpenses split = ClanExpenses.Split(int.MinValue, new[] { int.MinValue, int.MinValue }, int.MaxValue);

            Assert.Equal((1, int.MaxValue), (split.Daily, split.PendingTopUp));   // |MinValue| is one above MaxValue
        }

        [Fact]
        public void TheHorizonsAreThePlayersSettings()
        {
            GoldReserve result = CashFloor.ReserveFor(100, 0, 40, 0, 5, 10);

            Assert.Equal(600, result.Reserve);          // max(10 x 60, 5 x 100)
            Assert.Equal(500, result.EmergencyFloor);   // 5 x 100
        }

        // --- which gold a purchase may spend ----------------------------------

        [Theory]
        [InlineData(ReportReason.HardwoodForSmithing, false, SpendKind.Comfort)]   // hardwood and smelting weapons
        [InlineData(ReportReason.RidingMountForSpeed, false, SpendKind.Comfort)]
        [InlineData(ReportReason.None, true, SpendKind.Comfort)]                   // equipment, also bought for resale
        [InlineData(ReportReason.None, false, SpendKind.Earning)]                  // trade goods
        [InlineData(ReportReason.LivestockForTrade, false, SpendKind.Earning)]
        [InlineData(ReportReason.LivestockForHerd, false, SpendKind.Earning)]
        [InlineData(ReportReason.PackAnimalForCargo, false, SpendKind.Earning)]
        [InlineData(ReportReason.GrainReserve, false, SpendKind.Food)]
        [InlineData(ReportReason.FoodStopgap, false, SpendKind.Food)]
        [InlineData(ReportReason.FoodReserveRestock, false, SpendKind.Earning)]  // the top-up: not "food short"
        public void EveryBuyHasOneSpendKind(ReportReason reason, bool equipment, SpendKind expected)
        {
            Assert.Equal(expected, CashFloor.SpendKindOf(reason, equipment));
        }

        [Fact]
        public void WithoutIncome_NoComfortPurchase_HoweverRichTheParty()
        {
            GoldReserve reserve = Reserve(40, 0);

            Assert.Equal(0, Spendable(ReportReason.HardwoodForSmithing, 50000, reserve));
            Assert.Equal(0, Spendable(ReportReason.RidingMountForSpeed, 50000, reserve));
            Assert.Equal(0, Spendable(ReportReason.None, 50000, reserve, equipment: true));
            Assert.Equal(49720, Spendable(ReportReason.None, 50000, reserve));
        }

        // --- report cases, early game: E = 40, I = 0, so R = 280 and S = 120 --

        [Fact]
        public void F1_Gold500_GoodsForAtMost220_NoHardwoodNoRidingHorse()
        {
            GoldReserve reserve = Reserve(40, 0);

            Assert.Equal(220, Spendable(ReportReason.None, 500, reserve));
            Assert.Equal(0, Spendable(ReportReason.HardwoodForSmithing, 500, reserve));
            Assert.Equal(0, Spendable(ReportReason.RidingMountForSpeed, 500, reserve));
        }

        [Fact]
        public void F2_Gold250_NoGoodsAndNoEmergencySale()
        {
            GoldReserve reserve = Reserve(40, 0);

            Assert.Equal(0, Spendable(ReportReason.None, 250, reserve));
            Assert.False(CashFloor.ReleaseNeeded(true, 250, 0, reserve.EmergencyFloor));
        }

        [Fact]
        public void F3_Gold100_WithGoods_EmergencySaleUpTo240()
        {
            GoldReserve reserve = Reserve(40, 0);
            var hold = new Hold { Gold = 100, Units = 20, UnitPrice = 25 };

            Assert.True(CashFloor.ReleaseNeeded(true, hold.Gold, 0, reserve.EmergencyFloor));
            Sell(hold, reserve.EmergencyFloor);

            Assert.InRange(hold.Gold, 240, 264);
        }

        [Fact]
        public void F4_Gold60_TwoFoodDays_FoodIsBought()
        {
            Assert.True(CashFloor.WageReserveSpendable(false, ReportReason.GrainReserve, 2, 5, 2));
        }

        [Fact]
        public void FoodThatIsNotUrgent_KeepsTheCoveredExpenses()
        {
            // As before the rule: the food part of S is what food buys spend, the covered expenses stay.
            Assert.Equal(380, Spendable(ReportReason.GrainReserve, 500, Reserve(40, 0, 50)));
            Assert.Equal(0, Spendable(ReportReason.GrainReserve, 100, Reserve(40, 0, 50)));
        }

        [Fact]
        public void TheFoodTopUp_KeepsTheWholeReserve_WhileTheGrainReserveKeepsOnlyTheExpenses()
        {
            // E = 40, I = 0: R = 280, S = 120. Food for 5 days, gold 300.
            GoldReserve reserve = Reserve(40, 0);
            var item = new ItemView(6, 1, 1, false, false, false, 0, false, false, false, false, false, true, false, false);
            var settings = new BuySettings(true, true, false, false, false, false, 0, 0, 0, 0, true, 5, 5, 5, 14,
                true, 1.0, false, 100, 20, 6);

            BuyDecision topUp = BuyGate.Evaluate(item, settings, new BuyBudgets(0, 0), 0);

            Assert.Equal((BuyVerdict.Buy, ReportReason.FoodReserveRestock), (topUp.Verdict, topUp.Code));
            Assert.Equal(20, Spendable(topUp.Code, 300, reserve));
            Assert.Equal(180, Spendable(ReportReason.GrainReserve, 300, reserve));
        }

        [Fact]
        public void F7_TenDaysWithoutIncome_WagesArePaid_AndNoPurchaseCrossesTheReserve()
        {
            const int wage = 40;
            const int foodPrice = 5;
            var hold = new Hold { Gold = 500, UnitPrice = 9 };
            var restocked = new List<ReportReason>();
            int foodDays = 4;

            for (int day = 1; day <= 10; day++)
            {
                GoldReserve reserve = Reserve(wage, 0, CashFloor.FoodNeed(5, foodDays, 1.0, foodPrice));
                if (CashFloor.ReleaseNeeded(true, hold.Gold, 0, reserve.EmergencyFloor))
                {
                    Sell(hold, reserve.EmergencyFloor);
                }

                // Waiting in town, then one visit: comfort first, then goods for as long as the automation may.
                Restock(hold, reserve, ref foodDays, foodPrice, restocked);
                Buy(hold, reserve, ReportReason.HardwoodForSmithing, 30);
                Buy(hold, reserve, ReportReason.RidingMountForSpeed, 200);
                while (Buy(hold, reserve, ReportReason.None, 10))
                {
                    hold.Units++;
                }

                Assert.True(hold.Gold >= wage, "day " + day + ": the wage cannot be paid from " + hold.Gold);
                hold.Gold -= wage;
                foodDays--;
            }

            Assert.Contains(ReportReason.GrainReserve, restocked);
            Assert.Contains(ReportReason.FoodReserveRestock, restocked);
        }

        // --- report cases, late game ------------------------------------------

        [Theory]
        [InlineData(2500, 20000, 6000, 14000)]  // E1
        [InlineData(1000, 20000, 7000, 13000)]  // E2
        [InlineData(2500, 5000, 6000, 0)]       // E3
        public void E1ToE3_AutomationSpendsOnlyAboveTheReserve(int income, int gold, int reserveGold, int spendable)
        {
            GoldReserve reserve = Reserve(2000, income);

            Assert.Equal(reserveGold, reserve.Reserve);
            Assert.Equal(spendable, Spendable(ReportReason.None, gold, reserve));
            Assert.Equal(spendable, Spendable(ReportReason.RidingMountForSpeed, gold, reserve));
            Assert.Equal(spendable, Spendable(ReportReason.None, gold, reserve, equipment: true));
        }

        // --- the settings ------------------------------------------------------

        [Fact]
        public void TheHorizonsDefaultToThreeAndSevenDays_AndFollowTheMenu()
        {
            var menu = new MenuValues();
            Assert.Equal((Covered, Uncovered), (menu.KeepWages, menu.KeepUncoveredDays));

            menu.KeepWages = 4;
            menu.KeepUncoveredDays = 12;
            EffectiveSettings.Apply(menu, new AutoTraderTuning(), false);
            Assert.Equal((4, 12), (AutoTraderConfig.KeepWagesValue, AutoTraderConfig.KeepUncoveredDaysValue));

            EffectiveSettings.Apply(new MenuValues(), new AutoTraderTuning(), false);
            Assert.Equal((Covered, Uncovered), (AutoTraderConfig.KeepWagesValue, AutoTraderConfig.KeepUncoveredDaysValue));
        }

        // --- a tiny trade screen ----------------------------------------------

        /// <summary>One stack of held goods and the party's gold.</summary>
        private sealed class Hold : CashFloor.IReleaseMarket
        {
            public long Gold { get; set; }
            public int Units;
            public long MerchantGold { get { return 100000; } }
            public int Amount { get { return Units; } }
            public int UnitPrice { get; set; }

            public bool Select(string stackKey)
            {
                return true;
            }

            public bool SellUnit(string stackKey, int price)
            {
                Units--;
                Gold += price;
                return true;
            }
        }

        private static void Sell(Hold hold, int floor)
        {
            CashFloor.RunRelease(hold, new List<ReleaseCandidate> { new ReleaseCandidate("goods", hold.UnitPrice, 0, 1f) }, floor);
        }

        // The hourly restock while waiting, as CanBuy runs it: only food reserve buys, urgent grain from the whole gold.
        private static void Restock(Hold hold, GoldReserve reserve, ref int foodDays, int price, List<ReportReason> bought)
        {
            var grain = new ItemView(6, 1, 1, false, false, false, 0, false, false, false, false, false, true, true, false);
            bool foodOnly = CashFloor.FoodOnly(hold.Gold, 0, CashFloor.FoodNeed(5, foodDays, 1.0, price), true);
            bool comfortable = CashFloor.BandOf(hold.Gold, reserve.EmergencyFloor) == CashBand.Comfortable;
            while (true)
            {
                var settings = new BuySettings(true, true, false, false, false, false, 0, 0, 0, 0, true, foodDays,
                    foodDays, 5, 14, comfortable, 1.0, true, 100, 20, 6);
                BuyDecision decision = BuyGate.Evaluate(grain, settings, new BuyBudgets(0, 0), 0);
                if (decision.Verdict != BuyVerdict.Buy || !CashFloor.IsFoodReserveBuy(decision.Code))
                {
                    return;
                }
                bool urgent = CashFloor.WageReserveSpendable(foodOnly, decision.Code, foodDays, 5, foodDays);
                if (price >= (urgent ? hold.Gold : Spendable(decision.Code, hold.Gold, reserve)))
                {
                    return;
                }
                hold.Gold -= price;
                foodDays++;
                int kept = urgent ? 0
                    : decision.Code == ReportReason.GrainReserve ? reserve.CoveredExpenses : reserve.Reserve;
                Assert.True(hold.Gold >= kept, decision.Code + " left " + hold.Gold + " below " + kept);
                bought.Add(decision.Code);
            }
        }

        // The engine's rule: a unit is bought while it costs less than what this kind may spend.
        private static bool Buy(Hold hold, GoldReserve reserve, ReportReason reason, int price)
        {
            if (price >= Spendable(reason, hold.Gold, reserve))
            {
                return false;
            }
            hold.Gold -= price;
            Assert.True(hold.Gold >= reserve.Reserve, reason + " left " + hold.Gold + " below R=" + reserve.Reserve);
            return true;
        }
    }
}
