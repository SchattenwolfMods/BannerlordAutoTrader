using System;

namespace AutoTraderSpeed.Scenarios
{
    /// <summary>
    /// The starting figures of autotrader.early-game, derived from the cash floor C the rig party really has: C follows the
    /// clan's daily expenses, so fixed amounts go stale with the fixture. Engine-free for the unit tests.
    /// </summary>
    internal static class EarlyGameSeed
    {
        /// <summary>
        /// Gold of the variants whose ordinary sales cover the floor (A, C): below C by half of what those sales are
        /// expected to bring, so the run starts short and is above C after the sell pass. At least 1.
        /// </summary>
        public static int ShortGold(int floor, int expectedSales) => Math.Max(1, floor - expectedSales / 2);

        /// <summary>
        /// Units of the trap's good (B): enough for the release to lift <paramref name="gold"/> to 2C. The price falls with
        /// every unit sold (rig: 198 down to 122 over 15 units, about 70 by the 50th), so a unit is counted at two fifths
        /// of the starting price. Never fewer than <paramref name="minimum"/>.
        /// </summary>
        public static int TrapUnits(int floor, int gold, int unitPrice, int minimum)
        {
            long missing = Math.Max(0L, 2L * floor - gold);
            long price = Math.Max(1, unitPrice);
            long units = (5 * missing + 2 * price - 1) / (2 * price);
            return (int)Math.Max(minimum, units);
        }
    }
}
