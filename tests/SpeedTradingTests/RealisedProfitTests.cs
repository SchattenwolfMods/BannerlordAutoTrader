using System.Collections.Generic;
using AutoTrader.Diagnostics;
using AutoTrader.Report;
using Xunit;

namespace SpeedTradingTests
{
    /// <summary>Loot in a sold stack has no purchase price: profit counts only the units the game recorded as bought.</summary>
    public class RealisedProfitTests
    {
        private static TradeRunReport SellEleven(int purchasedUnits)
        {
            var r = new TradeReportRecorder();
            r.Begin("Town", 1, false, 0, 0f, 0f);
            for (int i = 0; i < 11; i++)
            {
                // Later units pass another count: the one of the first sold unit counts.
                r.RecordUnit(ReportAction.Sold, "v", "velvet", "Velvet", 100, ReportReason.ProfitTargetReached, 60,
                    i == 0 ? purchasedUnits : 99);
            }
            return r.Close(1100, 0f, 0f, 0f, false);
        }

        [Fact]
        public void BoughtOne_SoldEleven_ProfitCountsTheOneBoughtUnit()
        {
            Assert.Equal(40, SellEleven(1).Lines[0].Profit);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        public void NoRecordedUnit_OrUnreadableRecord_GivesNoProfit(int purchasedUnits)
        {
            Assert.Null(SellEleven(purchasedUnits).Lines[0].Profit);
        }

        [Fact]
        public void RunMargin_CountsOnlyRecordedUnits_AtTheAverageSalePrice()
        {
            var b = new RunBreakdown();
            b.AddSell("v", 130, 60, 1);
            b.AddSell("v", 70, 60, 1);
            b.AddSell("loot", 500, 80, 0);
            Assert.Equal(40, b.Margin);
            Assert.Equal(1, b.MarginUnits);
        }

        private struct FakeEntry
        {
            public readonly int NumItemsPurchased;
            public FakeEntry(int units) { NumItemsPurchased = units; }
        }

        private sealed class FakeBehavior
        {
            private readonly Dictionary<string, FakeEntry> ItemsTradeData = new Dictionary<string, FakeEntry> { { "velvet", new FakeEntry(3) } };
            public int Count { get { return ItemsTradeData.Count; } }
        }

        [Fact]
        public void PurchaseRecords_ReadTheCount_ZeroWithoutAnEntry()
        {
            var records = new PurchaseRecords(message => Assert.Fail(message));
            Assert.Equal(3, records.Units(new FakeBehavior(), "velvet"));
            Assert.Equal(0, records.Units(new FakeBehavior(), "grain"));
        }

        [Fact]
        public void PurchaseRecords_UnreadableData_IsUnknownAndLoggedOnce()
        {
            var logged = new List<string>();
            var records = new PurchaseRecords(logged.Add);
            Assert.Equal(PurchaseRecords.Unknown, records.Units(new object(), "velvet"));
            Assert.Equal(PurchaseRecords.Unknown, records.Units(null, "velvet"));
            Assert.Single(logged);
        }
    }
}
