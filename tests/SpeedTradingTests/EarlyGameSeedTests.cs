using System;
using System.Linq;
using AutoTraderSpeed.Scenarios;
using Xunit;

namespace SpeedTradingTests
{
    /// <summary>
    /// The premises of the in-game scenario autotrader.early-game: its starting figures follow the cash floor C of the rig
    /// party. Figures from rig run 20261226-144750-2000 (C about 3580, where the former fixed figures no longer fitted).
    /// </summary>
    public class EarlyGameSeedTests
    {
        // Variant B of that run: the price of each of the 15 pottery units sold, in order.
        private static readonly int[] LoggedPotteryPrices = { 198, 188, 179, 172, 165, 158, 153, 148, 143, 139, 135, 131, 128, 125, 122 };

        // Vanilla's trade good price falls as the market's stock grows; this curve fits the logged prices.
        private static double PotteryPrice(int unitsSoldBefore)
        {
            return 198 * Math.Pow(11.3 / (11.3 + unitsSoldBefore), 0.6);
        }

        [Fact]
        public void PriceCurve_FitsTheLoggedSales()
        {
            for (int i = 0; i < LoggedPotteryPrices.Length; i++)
            {
                Assert.InRange(PotteryPrice(i) - LoggedPotteryPrices[i], -1.0, 1.0);
            }
        }

        // Variants A and C: short at the start, above C once salt and loot are sold (2765 gold in A, 2708 in C's prices).
        [Theory]
        [InlineData(3580, 2800, 2765)]
        [InlineData(3591, 2750, 2708)]
        [InlineData(328, 2800, 2765)]
        public void ShortGold_IsBelowTheFloorAndCoveredByTheOrdinarySales(int floor, int expectedSales, int realSales)
        {
            int gold = EarlyGameSeed.ShortGold(floor, expectedSales);

            Assert.InRange(gold, 1, floor - 1);
            Assert.True(gold + realSales >= floor, "gold " + gold + " + sales " + realSales + " < C " + floor);
        }

        // Variant B: the release can take the gold from half of C to 2C, with stock to spare.
        [Theory]
        [InlineData(3580, 1790)]
        [InlineData(3591, 1795)]
        [InlineData(5000, 2500)]
        public void TrapUnits_ReachTwiceTheFloorAtFallingPrices(int floor, int gold)
        {
            int units = EarlyGameSeed.TrapUnits(floor, gold, 198, 15);

            double proceeds = Enumerable.Range(0, units).Sum(i => Math.Floor(PotteryPrice(i)));
            Assert.True(gold + proceeds >= 1.05 * (2 * floor), units + " units bring " + proceeds + " on top of " + gold + ", 2C=" + (2 * floor));
        }

        [Fact]
        public void TrapUnits_NeverFewerThanTheBaseStock()
        {
            Assert.Equal(15, EarlyGameSeed.TrapUnits(328, 164, 198, 15));
        }
    }
}
