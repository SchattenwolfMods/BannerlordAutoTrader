using System;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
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

        // A locked stack cannot be bought, so it must not block the stand-in food or price the reserve.
        [Theory]
        [InlineData("public int GetCheapestFoodPrice()", "public int GetGrainPrice()", "|| IsLocked(element.EquipmentElement, locks))")]
        [InlineData("public int GetGrainPrice()", "public int GetAveragePurchasePrice()", "&& !IsLocked(element.EquipmentElement, locks))")]
        public void FoodPrices_CountOnlyStacksThatAreNotLocked(string from, string to, string lockCheck)
        {
            string body = Between(Source("AutoTraderLogicConnector.Market.cs"), from, to);

            Assert.Contains(lockCheck, body);
        }

        // The sell gate must judge "Comfortable" by the band the buy gate tops food up with.
        [Theory]
        [InlineData("private BuySettings BuildBuySettings()", "private void ConsumeBuyBudget(", "RunBand() == CashBand.Comfortable")]
        [InlineData("private SellSettings BuildSellSettings()", "private int EffectiveSellUpToTier()", "comfortable: RunBand() == CashBand.Comfortable")]
        public void BothGates_ReadTheRunBand(string from, string to, string wiring)
        {
            Assert.Contains(wiring, Between(Source("AutoTraderLogic.cs"), from, to));
        }

        // The urgent-food exception needs the food days of the unit being bought, and the ranking the same gold.
        [Theory]
        [InlineData("private bool CanBuy(", "private bool CanBuyTradeLivestock(",
            "CashFloor.WageReserveSpendable(_foodOnly, decision.Code, settings.GrainDays, settings.KeepGrainDays,")]
        [InlineData("private bool CanBuy(", "private bool CanBuyTradeLivestock(", "settings.FoodDaysRemaining)")]
        [InlineData("private void BuyProcess(", "private bool RestockFilter()", "RankGold(foodDays, grainDays)")]
        [InlineData("private int RankGold(", "private bool SkipByReleaseBudget(",
            "CashFloor.FoodIsUrgent(foodDays, grainDays, AutoTraderConfig.KeepGrainDaysValue)")]
        public void UrgentFood_IsPaidFromTheWholeGold(string from, string to, string wiring)
        {
            Assert.Contains(wiring, Between(Source("AutoTraderLogic.cs"), from, to));
        }

        [Fact]
        public void UpgradeReserve_ReadsTheRequirementOfTheUpgradeTargets()
        {
            string body = Between(Source("AutoTraderLogicConnector.Party.cs"), "int CountUpgradeDemand(", "public int GetWarMountUpgradeReserve()");

            Assert.Contains("troop => troop.UpgradeTargets", body);
            Assert.Contains("target.UpgradeRequiresItemFromCategory == category", body);
        }

        // A broke party needs the gold for food. The run's band is known only after the cash floor, so the mount
        // plan is figured again then.
        [Fact]
        public void UpgradeHorses_AreHeldOnlyWhileTheGoldIsComfortable()
        {
            string logic = Source("AutoTraderLogic.cs");

            Assert.Contains("ReserveUpgradeMountsValue && _startBand == CashBand.Comfortable", logic);
            Assert.Matches(@"ComputeCashFloor\(\);\s*(//[^\n]*\s*)*if \(_startBand != CashBand\.Comfortable\)\s*\{\s*ComputeMountBudgets\(\);", logic);
        }

        [Fact]
        public void HeldCharcoal_ReachesTheBuyRankingAndTheBuyGate()
        {
            string logic = Source("AutoTraderLogic.cs");

            Assert.Contains("hardwoodCount, _carriedHardwoodYield + _charcoalAsWood, hardwoodTarget", logic);
            Assert.Matches(@"EffectiveSellUpToTier\(\),\s*_charcoalAsWood\);", logic);
        }

        [Fact]
        public void RefinableMaterials_LeaveOutTheLastIngot()
        {
            // IronIngot6 is no input of any refining formula, so it burns no charcoal.
            string body = Between(Source("AutoTraderLogicConnector.Party.cs"), "int GetRefinableMaterialCount()", "GetPlayerItemRosterKeys()");

            Assert.Contains("DefaultItems.IronIngot5", body);
            Assert.DoesNotContain("DefaultItems.IronIngot6", body);
        }

        [Fact]
        public void FailedRun_PutsOneLineInChatAndTheStackTraceInTheLog()
        {
            string body = Between(Source("AutoTraderLogic.cs"), "catch ( Exception e)", "private TradeRunReport CloseReport(");

            Assert.Contains("AutoTraderHelpers.LogErrorText(e.ToString())", body);
            Assert.Contains("_chatLine = RunChatLine.Aborted(", body);
            Assert.Single(Regex.Matches(body, @"PrintMessage\("));
            Assert.DoesNotContain("+ e.ToString()", body);
            // The chat says that it failed, the log says why.
            Assert.DoesNotContain("e.Message", body);
            Assert.Contains("AutoTraderHelpers.LogError(\"AutoTraderLogic.PerformAutoTrade\", e)", body);
        }

        [Fact]
        public void UpgradeReserve_CoversOrdinaryHorses()
        {
            Assert.Contains("CountUpgradeDemand(DefaultItemCategories.Horse)", Source("AutoTraderLogicConnector.Party.cs"));
            Assert.Contains("_logicConnector.GetRegularMountUpgradeReserve()", Source("AutoTraderLogic.cs"));
        }

        [Theory]
        [InlineData("DefaultPerks.Scouting.BeastWhisperer")]
        [InlineData("DefaultPerks.Riding.DeeperSacks")]
        [InlineData("DefaultPerks.Steward.ArenicosMules")]
        [InlineData("DefaultPerks.Trade.CaravanMaster")]
        public void PackAnimalCapacity_CountsThePerk(string perk)
        {
            string body = Between(Source("AutoTraderLogicConnector.Party.cs"), "public float GetPackAnimalCapacity()", "public float GetInventoryCapacity()");

            Assert.Contains(perk, body);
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
