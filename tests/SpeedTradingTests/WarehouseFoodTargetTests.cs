using System;
using System.IO;
using System.Runtime.CompilerServices;
using AutoTrader.Trading;
using Xunit;

namespace SpeedTradingTests
{
    public class WarehouseFoodTargetTests
    {
        // T-0754, Sargot day 91982: 5.5 food a day, R=5, target 14 days; 100 grain and 37 other food, 2 days of food debt.
        [Theory]
        [InlineData(true, 100, 100, 137, 0.0, 60)]   // grain: 77 units (14 days) stay
        [InlineData(true, 100, 100, 137, 11.0, 49)]  // the food debt is kept on top
        [InlineData(false, 25, 100, 137, 11.0, 25)]  // other food may go while the target stays covered
        [InlineData(false, 25, 28, 90, 11.0, 2)]     // only the surplus over the target
        [InlineData(false, 25, 28, 60, 0.0, 0)]      // already below the target: nothing leaves
        [InlineData(true, 100, 100, 100, 70.0, 0)]
        public void TheWarehouseLeavesTheFoodTargetWithTheParty(bool grain, int stack, int grainUnits, int total, double debt, int expected)
        {
            Assert.Equal(expected, FoodReserve.DepositableUnits(grain, stack, grainUnits, total, debt, 5.5, 5, 14));
        }

        [Fact]
        public void TheGrainReserveStillHoldsWithASmallTargetAndNothingEatenIsFree()
        {
            Assert.Equal(72, FoodReserve.DepositableUnits(true, 100, 100, 137, 0.0, 5.5, 5, 0));
            Assert.Equal(25, FoodReserve.DepositableUnits(false, 25, 0, 25, 0.0, 0.0, 5, 14));
        }

        [Fact]
        public void TheDepositUsesTheTargetRule()
        {
            string source = File.ReadAllText(Path.Combine(Root(), "AutoTrader", "src", "AutoTraderLogic.cs"));
            Assert.Contains("FoodReserve.DepositableUnits(", source);
        }

        private static string Root([CallerFilePath] string here = "")
        {
            return Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here), "..", ".."));
        }
    }
}
