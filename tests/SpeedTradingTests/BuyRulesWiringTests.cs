using System;
using System.IO;
using System.Runtime.CompilerServices;
using Xunit;

namespace SpeedTradingTests
{
    /// <summary>
    /// Buy-side promises that live in game-facing code and so cannot run here: source checks that the food
    /// restock respects inventory locks and that the "sell loot only" preset switches every buy route off.
    /// </summary>
    public class BuyRulesWiringTests
    {
        [Fact]
        public void FoodRestock_LeavesLockedItemsOnTheMarket()
        {
            string body = Between(Source("AutoTraderLogic.cs"), "private bool RestockFilter()", "private bool BuyFilter()");

            Assert.Contains("_logicConnector.IsItemLocked()", body);
        }

        [Fact]
        public void MinimalistPreset_BuysNoHardwoodAndNoSmeltFodder()
        {
            string body = Between(Source("AutoTraderMcmSettings.cs"), "\"minimalist\"", "// Lightweight built-in preset");

            // Option 0 is "Off"; the default buys hardwood and smeltable weapons.
            Assert.Contains("HardwoodSupply = Choice(HardwoodSupplies, 0)", body);
        }

        [Theory]
        [InlineData("AutoTraderConfig.BuyWeaponsValue = s.BuyWeapons && weapons != 0;")]
        [InlineData("AutoTraderConfig.BuyArmorValue = s.BuyArmor && s.SellArmor;")]
        public void GearIsNotBoughtForResale_WhenSellingItIsOff(string wiring)
        {
            Assert.Contains(wiring, Source("AutoTraderMcmSettings.cs"));
        }

        private static string Between(string source, string from, string to)
        {
            int start = source.IndexOf(from, StringComparison.Ordinal);
            Assert.True(start >= 0, "missing: " + from);
            int end = source.IndexOf(to, start, StringComparison.Ordinal);
            Assert.True(end > start, "missing: " + to);
            return source.Substring(start, end - start);
        }

        private static string Source(string file, [CallerFilePath] string testPath = null)
        {
            string tests = Path.GetDirectoryName(testPath);
            return File.ReadAllText(Path.Combine(tests, "..", "..", "AutoTrader", "src", file));
        }
    }
}
