using System;
using System.IO;
using AutoTrader.Trading;
using Xunit;

namespace SpeedTradingTests
{
    public class WaitRestockTests
    {
        private const string Town = "town_a";

        [Theory]
        [InlineData(5, 14, 7)]
        [InlineData(5, 0, 5)]
        [InlineData(10, 14, 10)]
        [InlineData(0, 15, 8)]
        [InlineData(0, 0, 0)]
        public void Threshold_IsHalfTheFoodDaysButNeverBelowTheGrainReserve(int grainDays, int foodDays, int expected)
        {
            Assert.Equal(expected, WaitRestockGate.Threshold(grainDays, foodDays));
        }

        [Theory]
        [InlineData(5, 5)]
        [InlineData(0, 1)]
        public void WarningFloor_IsTheGrainReserveButAtLeastOneDay(int grainDays, int expected)
        {
            Assert.Equal(expected, WaitRestockGate.WarningFloor(grainDays));
        }

        [Theory]
        [InlineData(6, true)]
        [InlineData(0, true)]
        [InlineData(7, false)]
        [InlineData(30, false)]
        public void Due_OnlyBelowTheThreshold(int foodDays, bool expected)
        {
            Assert.Equal(expected, new WaitRestockGate().Due(Town, true, foodDays, 7, 100));
        }

        [Fact]
        public void Due_NotWithRestockOff()
        {
            Assert.False(new WaitRestockGate().Due(Town, false, 0, 7, 100));
        }

        [Fact]
        public void Due_NotOutsideATown()
        {
            Assert.False(new WaitRestockGate().Due(null, true, 0, 7, 100));
        }

        [Fact]
        public void AfterAnAttemptThatLeftTheFoodShort_TheNextOneWaitsADay()
        {
            var gate = new WaitRestockGate();
            Assert.True(gate.Due(Town, true, 3, 7, 100));
            gate.Attempted(100);
            gate.Finished(3, 7, 5);

            Assert.False(gate.Due(Town, true, 3, 7, 101));
            Assert.False(gate.Due(Town, true, 0, 7, 123));
            Assert.True(gate.Due(Town, true, 0, 7, 124));
        }

        [Fact]
        public void AfterASuccessfulAttempt_TheNextShortageIsServedAtOnce()
        {
            var gate = new WaitRestockGate();
            gate.Due(Town, true, 3, 7, 100);
            gate.Attempted(100);
            gate.Finished(14, 7, 5);

            Assert.True(gate.Due(Town, true, 6, 7, 110));
        }

        [Fact]
        public void TheShortageIsReportedOncePerVisit()
        {
            var gate = new WaitRestockGate();
            gate.Due(Town, true, 3, 7, 100);
            gate.Attempted(100);
            Assert.True(gate.Finished(3, 7, 5));

            gate.Due(Town, true, 2, 7, 124);
            gate.Attempted(124);
            Assert.False(gate.Finished(2, 7, 5));
        }

        [Fact]
        public void NoReportWhileTheGrainReserveIsStillThere()
        {
            var gate = new WaitRestockGate();
            gate.Due(Town, true, 6, 7, 100);
            gate.Attempted(100);
            Assert.False(gate.Finished(6, 7, 5));
        }

        [Fact]
        public void LeavingTheTownStartsOver()
        {
            var gate = new WaitRestockGate();
            gate.Due(Town, true, 3, 7, 100);
            gate.Attempted(100);
            gate.Finished(3, 7, 5);
            gate.Left();

            Assert.True(gate.Due(Town, true, 3, 7, 101));
            gate.Attempted(101);
            Assert.True(gate.Finished(3, 7, 5));
        }

        [Fact]
        public void AnotherTownStartsOverEvenWithoutALeftEvent()
        {
            var gate = new WaitRestockGate();
            gate.Due(Town, true, 3, 7, 100);
            gate.Attempted(100);
            gate.Finished(3, 7, 5);

            Assert.True(gate.Due("town_b", true, 3, 7, 101));
        }

        // The run needs the game, so its two guards are checked in the source: a waiting run returns before anything is
        // sold, stored or bought for resale, and CanBuy accepts food reserve buys only.
        [Fact]
        public void TheWaitingRunOnlyBuysFoodForTheReserve()
        {
            string source = Source("AutoTraderLogic.cs");
            int restock = source.IndexOf("BuyProcess(RestockFilter);", StringComparison.Ordinal);
            int skip = source.IndexOf("if (!_restockOnly)", restock, StringComparison.Ordinal);
            int resale = source.IndexOf("BuyProcess(BuyFilter);", StringComparison.Ordinal);
            int sell = source.IndexOf("Sell();", restock, StringComparison.Ordinal);

            Assert.True(restock >= 0 && skip > restock && resale > skip && sell > skip);
            Assert.Contains("_restockOnly && !(decision.Verdict == BuyVerdict.Buy && CashFloor.IsFoodReserveBuy(decision.Code))", source);
        }

        // Grain that runs out or gets too dear mid-pass must not leave the stand-in food to the try a day later:
        // a second restock pass counts grain as not on sale.
        [Fact]
        public void GrainThatCannotBeBought_LeavesTheStandInToTheSameWaitingRun()
        {
            string source = Source("AutoTraderLogic.cs");

            Assert.Matches(@"BuyProcess\(RestockFilter\);\s*if \(_restockOnly\)\s*\{\s*(//[^\n]*\s*)*_grainPassDone = true;\s*BuyProcess\(RestockFilter\);", source);
            Assert.Contains("_grainOnSale = !_grainPassDone && _logicConnector.GetGrainPrice() > 0;", source);
            Assert.Contains("_grainPassDone = false;", source);
        }

        private static string Source(string file)
        {
            string dir = AppContext.BaseDirectory;
            while (!string.IsNullOrEmpty(dir))
            {
                string path = Path.Combine(dir, "AutoTrader", "src", file);
                if (File.Exists(path))
                {
                    return File.ReadAllText(path);
                }
                dir = Path.GetDirectoryName(dir);
            }
            throw new InvalidOperationException("repo root not found");
        }
    }
}
