using System;
using System.IO;
using System.Text.RegularExpressions;
using Xunit;

namespace SpeedTradingTests
{
    /// <summary>
    /// The parts of the warehouse protection that need the game and so cannot run here: source checks that both
    /// stash walks ask the rules, that all nine crafting materials count as smithing material, and that the
    /// default warehouse mode never sells by itself.
    /// </summary>
    public class WarehouseSaleWiringTests
    {
        [Fact]
        public void ConsignmentAndCaravanLoading_AskTheSaleFilter()
        {
            string source = Source("Warehouse", "WarehouseBehavior.cs");

            Assert.Equal(2, Regex.Matches(source, @"!maySell\(element\)").Count);
        }

        [Fact]
        public void SaleFilter_ReadsOwnWorkshopInputsAndLocks()
        {
            string source = Source("AutoTraderLogicConnector.Warehouse.cs");

            Assert.Contains("OwnedWorkshops", source);
            Assert.Contains("production.Inputs", source);
            Assert.Contains("GetLocks()", source);
            Assert.Contains("WarehouseSaleRules.MayLeave(", source);
        }

        [Fact]
        public void SaleFilter_RefusesEverythingWhenTheQuestsCannotBeRead()
        {
            string source = Source("AutoTraderLogicConnector.Warehouse.cs");

            Assert.Contains("QuestReadFailure", source);
            Assert.Contains("_questDemands.ReadError", source);
            Assert.Contains("bool questsUnreadable = questWarning != null;", source);
            Assert.Contains("AutoTraderHelpers.PrintMessage(WarehouseQuestsUnreadableText());", source);
            Assert.Contains("shownKey != _shownQuestWarning", source);
        }

        // Changed MCM settings must count before the mode is checked, not only after the next trade run.
        [Theory]
        [InlineData("private void OnDailyTickSettlement", "WarehouseConsign")]
        [InlineData("private void OnSettlementEntered", "WarehouseCaravans")]
        public void Handler_AppliesTheSettingsBeforeTheModeCheck(string handler, string mode)
        {
            string source = Source("Warehouse", "WarehouseBehavior.cs");
            string body = source.Substring(source.IndexOf(handler, StringComparison.Ordinal));
            int apply = body.IndexOf("AutoTraderMcmSettings.Apply();", StringComparison.Ordinal);
            int check = body.IndexOf("WarehouseModeValue < AutoTraderConfig." + mode, StringComparison.Ordinal);
            int end = body.IndexOf("(party, settlement);", StringComparison.Ordinal);
            if (handler.EndsWith("OnDailyTickSettlement", StringComparison.Ordinal))
            {
                end = body.IndexOf("ConsignSlice(settlement);", StringComparison.Ordinal);
            }

            Assert.InRange(apply, 0, check);
            Assert.InRange(check, apply, end);
        }

        [Theory]
        [InlineData("IronOre")]
        [InlineData("IronIngot1")]
        [InlineData("IronIngot2")]
        [InlineData("IronIngot3")]
        [InlineData("IronIngot4")]
        [InlineData("IronIngot5")]
        [InlineData("IronIngot6")]
        [InlineData("Charcoal")]
        [InlineData("HardWood")]
        public void CraftingMaterial_CountsAsSmithingMaterial(string material)
        {
            Assert.Matches(@"DefaultItems\." + material + @"\b", Source("AutoTraderHelpers.cs"));
        }

        [Fact]
        public void DefaultWarehouseMode_IsStoreOnly()
        {
            Assert.Contains("int WarehouseModeValue { get; set; } = WarehouseDeposit;", Source("AutoTraderConfig.cs"));
            Assert.Contains("WarehouseMode { get; set; } = Choice(WarehouseModes, 1);", Source("AutoTraderMcmSettings.cs"));
        }

        private static string Source(params string[] relative)
        {
            for (DirectoryInfo dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
            {
                string src = Path.Combine(dir.FullName, "AutoTrader", "src");
                if (Directory.Exists(src))
                {
                    return File.ReadAllText(Path.Combine(src, Path.Combine(relative)));
                }
            }
            throw new DirectoryNotFoundException("AutoTrader/src not found above " + AppContext.BaseDirectory);
        }
    }
}
