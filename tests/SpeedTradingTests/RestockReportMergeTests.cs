using System.Linq;
using AutoTrader.Report;
using Xunit;

namespace SpeedTradingTests
{
    /// <summary>Waiting restocks in one town share one entry of the report history (only five are kept).</summary>
    public class RestockReportMergeTests
    {
        private static TradeRunReport Restock(string town, int day, int goldBefore, int units, string item = "grain", float weightAfter = 20f)
        {
            var recorder = new TradeReportRecorder();
            recorder.Begin(town, day, false, goldBefore, 10f, 5f);
            for (int i = 0; i < units; i++)
            {
                recorder.RecordUnit(ReportAction.Bought, item, item, item, 10, ReportReason.None);
            }
            return recorder.Close(goldBefore - 10 * units, weightAfter, 100f, 4f + day, false);
        }

        [Fact]
        public void SecondRestock_MergesLinesAndAddsTheGoldDelta()
        {
            var history = new TradeReportHistory();
            history.AddRestock(Restock("A", 1, 1000, 3));
            // Gold changed between the restocks (wages): only what the second one spent is added.
            history.AddRestock(Restock("A", 2, 500, 2, weightAfter: 25f));

            TradeRunReport report = Assert.Single(history.Reports);
            ReportLine line = Assert.Single(report.Lines);
            Assert.Equal(5, line.Quantity);
            Assert.Equal(50, line.Total);
            Assert.Equal(1000, report.GoldBefore);
            Assert.Equal(950, report.GoldAfter);
            Assert.Equal(report.NetGold, report.TradedGold);
            Assert.Equal(2, report.Day);
            Assert.Equal(25f, report.WeightAfter);
            Assert.Equal(6f, report.SpeedAfter);
        }

        [Fact]
        public void NewItem_IsAppended()
        {
            var history = new TradeReportHistory();
            history.AddRestock(Restock("A", 1, 1000, 1));
            history.AddRestock(Restock("A", 1, 990, 1, "fish"));

            Assert.Equal(new[] { "grain", "fish" }, history.Reports[0].Lines.Select(l => l.ItemId));
        }

        [Fact]
        public void OtherTown_OtherRunInBetween_OrLoadedHistory_DoesNotMerge()
        {
            var history = new TradeReportHistory();
            history.AddRestock(Restock("A", 1, 1000, 1));
            history.AddRestock(Restock("B", 1, 990, 1));
            Assert.Equal(2, history.Reports.Count);

            history.Add(Restock("B", 1, 980, 1));
            history.AddRestock(Restock("B", 1, 970, 1));
            Assert.Equal(4, history.Reports.Count);

            TradeReportHistory loaded = TradeReportHistory.Deserialize(history.Serialize());
            loaded.AddRestock(Restock("B", 2, 960, 1));
            Assert.Equal(5, loaded.Reports.Count);
        }

        [Fact]
        public void RestockWithoutLines_ChangesNothing()
        {
            var history = new TradeReportHistory();
            history.AddRestock(Restock("A", 1, 1000, 1));

            Assert.False(history.AddRestock(Restock("A", 2, 990, 0)));
            Assert.Equal(1, Assert.Single(history.Reports).Day);
        }

        [Fact]
        public void PendingRestock_IsMergedIntoTheLastOne()
        {
            var history = new TradeReportHistory();
            var pending = new PendingTradeReport(history);
            for (int day = 1; day <= 2; day++)
            {
                int token = pending.Begin();
                pending.Hold(token, Restock("A", day, 1000, 1));
                Assert.True(pending.Finish(token, true, restock: true));
            }

            Assert.Equal(2, Assert.Single(history.Reports).Lines[0].Quantity);
        }
    }
}
