using System.Linq;
using System.Text;
using AutoTrader.Report;
using AutoTrader.Trading;
using Xunit;

namespace SpeedTradingTests
{
    /// <summary>
    /// The game writes the length of each save entry as a signed 16-bit number, so a saved string whose UTF-8 form
    /// is longer than 32,763 bytes makes the save unloadable. Every string the mod saves must stay below that.
    /// </summary>
    public class SaveStringSizeTests
    {
        private const int Cap = 30000;

        private static int Bytes(string data)
        {
            return Encoding.UTF8.GetByteCount(data);
        }

        private static TradeRunReport Report(int day, int lines, int nearby = 3)
        {
            var report = new TradeRunReport { Town = "Zeonica \u00e4\u00f6\u00fc", Day = day, GoldBefore = 10000, GoldAfter = 12000 };
            for (int i = 0; i < lines; i++)
            {
                report.Lines.Add(new ReportLine
                {
                    ItemId = "item_" + i,
                    // Non-ASCII on purpose: more bytes than characters.
                    ItemName = "\u00d6lige \u017ble\u017ane \u0428\u043b\u0435\u043c " + i,
                    Action = ReportAction.Sold,
                    Quantity = 3,
                    Total = 600,
                    Profit = 100,
                    Reason = ReportReason.ProfitTargetReached,
                    NearbyBest = Enumerable.Range(0, nearby)
                        .Select(n => new NearbyPrice("\u00c7al\u0131\u015fkan \u0413\u043e\u0440\u043e\u0434 " + n, 200 + n, 12.5f))
                        .ToArray()
                });
            }
            return report;
        }

        private static TradeReportHistory History(params TradeRunReport[] oldestFirst)
        {
            var history = new TradeReportHistory();
            foreach (TradeRunReport report in oldestFirst)
            {
                history.Add(report);
            }
            return history;
        }

        [Fact]
        public void FiveLargeReports_AreCappedByDroppingTheOldest()
        {
            TradeReportHistory history = History(Enumerable.Range(1, 5).Select(day => Report(day, 80)).ToArray());

            string data = history.Serialize();
            var read = TradeReportHistory.Deserialize(data).Reports;

            Assert.True(Bytes(data) <= Cap, "bytes: " + Bytes(data));
            Assert.InRange(read.Count, 1, 4);
            Assert.Equal(Enumerable.Range(0, read.Count).Select(i => 5 - i), read.Select(r => r.Day));
            Assert.All(read, r => Assert.Equal(80, r.Lines.Count));
            Assert.All(read, r => Assert.All(r.Lines, l => Assert.Equal(3, l.NearbyBest.Count)));
            // Saving never changes what the running game shows.
            Assert.Equal(5, history.Reports.Count);
        }

        [Fact]
        public void OneReportTooBigWithNearbyPrices_LosesThemButKeepsAllLines()
        {
            TradeReportHistory history = History(Report(1, 10), Report(2, 250));

            string data = history.Serialize();
            TradeRunReport read = Assert.Single(TradeReportHistory.Deserialize(data).Reports);

            Assert.True(Bytes(data) <= Cap, "bytes: " + Bytes(data));
            Assert.Equal(2, read.Day);
            Assert.Equal(250, read.Lines.Count);
            Assert.All(read.Lines, l => Assert.Empty(l.NearbyBest));
            Assert.All(history.Reports[0].Lines, l => Assert.Equal(3, l.NearbyBest.Count));
        }

        [Fact]
        public void OneHugeReport_AlsoLosesLinesFromTheEnd()
        {
            TradeReportHistory history = History(Report(7, 2000));

            string data = history.Serialize();
            TradeRunReport read = Assert.Single(TradeReportHistory.Deserialize(data).Reports);

            Assert.True(Bytes(data) <= Cap, "bytes: " + Bytes(data));
            // As many lines as fit: one more line (below 150 bytes here) would not.
            Assert.True(Bytes(data) > Cap - 150, "bytes: " + Bytes(data));
            Assert.InRange(read.Lines.Count, 1, 1999);
            Assert.Equal(Enumerable.Range(0, read.Lines.Count).Select(i => "item_" + i), read.Lines.Select(l => l.ItemId));
            Assert.Equal(2000, history.Reports[0].Lines.Count);
        }

        [Fact]
        public void ReportThatCannotBeShrunk_GivesAReadableEmptyHistory()
        {
            TradeRunReport report = Report(1, 1);
            report.Town = new string('x', 40000);

            string data = History(report).Serialize();

            Assert.True(Bytes(data) <= Cap, "bytes: " + Bytes(data));
            var messages = new System.Collections.Generic.List<string>();
            Assert.Empty(TradeReportHistory.Deserialize(data, messages.Add).Reports);
            Assert.Empty(messages);
        }

        [Fact]
        public void HistoryUnderTheLimit_RoundTripsUnchanged()
        {
            TradeReportHistory history = History(Enumerable.Range(1, 5).Select(day => Report(day, 8)).ToArray());

            string data = history.Serialize();

            Assert.Equal(TradeReportSerializer.Write(history.Reports), data);
            Assert.Equal(data, TradeReportHistory.Deserialize(data).Serialize());
        }

        [Fact]
        public void OversizedButReadableHistory_LoadsCompletelyAndIsCappedOnTheNextSave()
        {
            string stored = TradeReportSerializer.Write(Enumerable.Range(1, 5).Select(day => Report(day, 80)).ToList());
            Assert.True(Bytes(stored) > 32767);

            TradeReportHistory loaded = TradeReportHistory.Deserialize(stored);

            Assert.Equal(5, loaded.Reports.Count);
            Assert.True(Bytes(loaded.Serialize()) <= Cap);
        }

        private static WorkshopLedger Ledger(int towns, int workshops)
        {
            var ledger = new WorkshopLedger();
            for (int i = 0; i < towns; i++)
            {
                // Town i was visited on day i: the lowest numbers are the oldest.
                ledger.RecordVisit("town_\u00e4_" + i, i);
            }
            for (int i = 0; i < workshops; i++)
            {
                WorkshopState state = WorkshopState.Fresh;
                state.TypeId = "wine_press_\u00e4";
                state.LastEvalDay = i;
                ledger.SetWorkshop("town_\u00e4_" + i, "workshop_1", state);
            }
            return ledger;
        }

        [Fact]
        public void Ledger_WithTooManyTowns_DropsTheOldestVisitsAndKeepsTheWorkshops()
        {
            WorkshopLedger ledger = Ledger(3000, 10);

            string data = ledger.Serialize();
            WorkshopLedger read = WorkshopLedger.Parse(data);

            Assert.True(Bytes(data) <= Cap, "bytes: " + Bytes(data));
            Assert.Null(read.DroppedReason);
            Assert.Equal(10, read.WorkshopCount);
            Assert.InRange(read.TownCount, 1, 2999);
            Assert.Equal(0, read.DaysSinceVisit("town_\u00e4_2999", 2999));
            Assert.Equal(-1, read.DaysSinceVisit("town_\u00e4_0", 2999));
            Assert.Equal(3000 - read.TownCount, Enumerable.Range(0, 3000).Count(i => read.DaysSinceVisit("town_\u00e4_" + i, 3000) < 0));
            Assert.True(read.DaysSinceVisit("town_\u00e4_" + (3000 - read.TownCount), 3000) >= 0);
            Assert.Equal(3000, ledger.TownCount);
        }

        [Fact]
        public void Ledger_WithTooManyWorkshops_DropsTheLongestUnevaluatedOnes()
        {
            WorkshopLedger ledger = Ledger(100, 2000);

            string data = ledger.Serialize();
            WorkshopLedger read = WorkshopLedger.Parse(data);

            Assert.True(Bytes(data) <= Cap, "bytes: " + Bytes(data));
            Assert.Null(read.DroppedReason);
            Assert.Equal(0, read.TownCount);
            Assert.InRange(read.WorkshopCount, 1, 1999);
            Assert.Equal(1999, read.GetWorkshop("town_\u00e4_1999", "workshop_1").LastEvalDay);
            Assert.Equal(WorkshopState.None, read.GetWorkshop("town_\u00e4_0", "workshop_1").LastEvalDay);
            Assert.Equal(2000, ledger.WorkshopCount);
        }

        [Fact]
        public void Ledger_UnderTheLimit_RoundTripsUnchanged()
        {
            string data = Ledger(60, 12).Serialize();

            WorkshopLedger read = WorkshopLedger.Parse(data);

            Assert.Equal(60, read.TownCount);
            Assert.Equal(12, read.WorkshopCount);
            Assert.Equal(data, read.Serialize());
        }
    }
}
