using System.IO;
using System.Linq;
using AutoTrader.Warehouse;
using Xunit;

namespace SpeedTradingTests
{
    /// <summary>Menu thinning: fewer kinds of chat message. No pointer to the report, no "quest goods kept", long
    /// texts only in the mod log, and one warehouse line per game day.</summary>
    public class ChatKindsTests
    {
        private static string Source(params string[] path)
        {
            return File.ReadAllText(Path.Combine(new[] { ModStrings.Root(), "AutoTrader", "src" }.Concat(path).ToArray()));
        }

        [Theory]
        [InlineData("AutoTrader_Report_ChatSuffix")]
        [InlineData("AutoTrader_Report_ChatSuffixTown")]
        [InlineData("AutoTrader_Msg_ChatQuestKept")]
        public void RemovedMessage_IsGoneFromBothLanguages(string id)
        {
            Assert.True(string.IsNullOrEmpty(ModStrings.English(id)), id);
            Assert.True(string.IsNullOrEmpty(ModStrings.German(id)), id);
        }

        [Fact]
        public void TheRunLine_GetsNoLongText()
        {
            string logic = Source("AutoTraderLogic.cs");

            Assert.DoesNotContain("parts.Details", logic);
            Assert.DoesNotContain("Pointer", Source("Report", "RunChatLine.cs"));
            // The long texts still reach the mod log.
            Assert.Contains("_logNotes.Add(heldNote);", logic);
            Assert.Contains("_logNotes.Add(questNote);", logic);
            Assert.Contains("_logNotes.Add(_releaseNote);", logic);
            Assert.Contains("_logNotes.Add(note);", logic);
        }

        [Fact]
        public void WarehouseSales_OfOneDay_AddUpToOneLine()
        {
            var tally = new WarehouseDayTally();
            tally.Add(12, 340);
            tally.Add(5, 60);

            Assert.True(tally.TryTake(out int units, out int gold));
            Assert.Equal(17, units);
            Assert.Equal(400, gold);
            Assert.False(tally.TryTake(out units, out gold));
        }

        [Fact]
        public void WarehouseSales_AreLoggedEachAndSaidOncePerDay()
        {
            string source = Source("Warehouse", "WarehouseBehavior.cs");

            Assert.Equal(1, source.Split(new[] { "PrintMessage(" }, System.StringSplitOptions.None).Length - 1);
            Assert.Contains("CampaignEvents.DailyTickEvent.AddNonSerializedListener(this, OnDailyTick);", source);
            Assert.Contains("{=AutoTrader_Msg_WarehouseDay}", source);
            Assert.Contains("LogMessage(", source);
        }
    }
}
