using System.Linq;
using AutoTrader.Report;
using AutoTrader.Trading;
using Xunit;

namespace SpeedTradingTests
{
    /// <summary>T-0743: only the game's trade rumours and the current market count as known prices.</summary>
    public class KnownPricesTests
    {
        private const string Note = "No price known elsewhere, item value used.";

        [Fact]
        public void Describe_NamesTownPricesAndDaysLeft_ForTheProofLog()
        {
            var book = new KnownPriceBook(new[] { new PriceRumor("town_A", "grain", 14, 12, 7.5) });

            Assert.Equal("rumours: town_A sell=12 buy=14 daysLeft=7.5", book.Describe("grain"));
            Assert.Equal("rumours=none", book.Describe("sheep"));
        }

        [Fact]
        public void Book_DropsExpiredRumoursAndKeepsTheLongestLastingPerTownAndItem()
        {
            var book = new KnownPriceBook(new[]
            {
                new PriceRumor("town_a", "grain", 20, 18, 3.0),
                new PriceRumor("town_a", "grain", 25, 23, 9.5),
                new PriceRumor("town_a", "grain", 30, 28, 4.0),
                new PriceRumor("town_b", "grain", 40, 38, 0.0),
                new PriceRumor("town_b", "salt", 50, 48, 1.0)
            });

            PriceRumor rumor;
            Assert.Equal(2, book.Count);
            Assert.True(book.TryGet("town_a", "grain", out rumor));
            Assert.Equal(23, rumor.SellPrice);
            Assert.Equal(25, rumor.BuyPrice);
            Assert.False(book.TryGet("town_b", "grain", out rumor));
            Assert.False(book.TryGet("town_a", "salt", out rumor));
        }

        [Theory]
        [InlineData(0.1, 1)]
        [InlineData(1.0, 1)]
        [InlineData(6.2, 7)]
        public void WholeDays_RoundsUpAndShowsAtLeastOneDay(double days, int expected)
        {
            Assert.Equal(expected, KnownPriceRules.WholeDays(days));
        }

        [Theory]
        [InlineData(true, 0, true)]
        [InlineData(true, 1, false)]
        [InlineData(false, 0, false)]
        public void ItemValue_ReplacesAnAverageWithoutAKnownMarketOnlyWhileTheSwitchIsOn(bool knownOnly, int markets, bool expected)
        {
            Assert.Equal(expected, KnownPriceRules.NeedsItemValue(knownOnly, markets));
        }

        [Theory]
        [InlineData(80, true)]
        [InlineData(81, false)]
        public void RumourModeBuys_UpToFourFifthsOfTheKnownAverage(int price, bool expected)
        {
            Assert.Equal(expected, KnownPriceRules.RumorBuyAllowed(price, 100f));
        }

        [Fact]
        public void TownPrice_IsLiveWhereThePartyStandsElseRumourElseItemValue()
        {
            Assert.Equal(11, KnownPriceRules.TownPrice(true, 11, true, 22, 33));
            Assert.Equal(22, KnownPriceRules.TownPrice(false, 11, true, 22, 33));
            Assert.Equal(33, KnownPriceRules.TownPrice(false, 11, false, 22, 33));
        }

        [Fact]
        public void SourceLine_NamesTheMarketsOrTheItemValue()
        {
            Assert.Equal("item=Grain source=rumours markets=3", KnownPriceRules.Source("Grain", 3, 10f));
            Assert.Equal("item=Sheep source=item-value value=100", KnownPriceRules.Source("Sheep", 0, 100f));
        }

        [Fact]
        public void Report_BoughtLinesGetNearbyPricesOnlyWhenAskedFor()
        {
            var recorder = Recorder();
            recorder.RecordUnit(ReportAction.Bought, "grain|", "grain", "Grain", 10, ReportReason.ResaleProfit);
            var offers = new[] { new NearbyPrice("Sargot (valid 7 d)", 18, 40f) };

            Assert.False(recorder.NeedsNearbyPrices("grain|"));
            recorder.SetNearbyPrices("grain|", offers);
            Assert.True(recorder.NeedsNearbyPrices("grain|", true));
            recorder.SetNearbyPrices("grain|", offers, true);
            Assert.False(recorder.NeedsNearbyPrices("grain|", true));

            ReportLine line = Close(recorder).Lines.Single();
            Assert.Equal("Sargot (valid 7 d)", line.NearbyBest.Single().TownName);
        }

        [Fact]
        public void Report_PriceNoteReachesPriceBasedLinesOnce()
        {
            var recorder = Recorder();
            recorder.RecordUnit(ReportAction.Bought, "sheep|", "sheep", "Sheep", 100, ReportReason.ResaleProfit);
            recorder.RecordUnit(ReportAction.Bought, "sheep|", "sheep", "Sheep", 100, ReportReason.LivestockForHerd);
            recorder.RecordKept("sheep|", "sheep", "Sheep", ReportReason.NeededForHerd, "Quest");
            recorder.RecordUnit(ReportAction.Bought, "salt|", "salt", "Salt", 40, ReportReason.ResaleProfit);

            recorder.SetPriceNote("sheep|", Note);
            recorder.SetPriceNote("sheep|", Note);

            var lines = Close(recorder).Lines;
            Assert.Equal(new[] { Note, Note }, lines.Where(l => l.ItemId == "sheep" && l.Action == ReportAction.Bought)
                .Select(l => l.ReasonDetail).ToArray());
            // A hold by rule was not decided by a price.
            Assert.Equal("Quest", lines.Single(l => l.Action == ReportAction.Kept).ReasonDetail);
            Assert.Null(lines.Single(l => l.ItemId == "salt").ReasonDetail);
        }

        // AK5: validity and note travel inside fields the save format already has.
        [Fact]
        public void SaveFormat_IsUnchangedAndKeepsValidityAndNote()
        {
            var recorder = Recorder();
            recorder.RecordUnit(ReportAction.Bought, "grain|", "grain", "Grain", 10, ReportReason.ResaleProfit);
            recorder.SetNearbyPrices("grain|", new[] { new NearbyPrice("Sargot (valid 7 d)", 18, 40f) }, true);
            recorder.SetPriceNote("grain|", Note);
            var history = new TradeReportHistory();
            history.Add(Close(recorder));

            string saved = history.Serialize();
            ReportLine line = TradeReportHistory.Deserialize(saved).Reports.Single().Lines.Single();

            Assert.StartsWith("4:ATR3", saved);
            Assert.Equal("Sargot (valid 7 d)", line.NearbyBest.Single().TownName);
            Assert.Equal(Note, line.ReasonDetail);
        }

        private static TradeReportRecorder Recorder()
        {
            var recorder = new TradeReportRecorder();
            recorder.Begin("Ortysia", 412, false, 10000, 400f, 5.6f);
            return recorder;
        }

        private static TradeRunReport Close(TradeReportRecorder recorder)
        {
            return recorder.Close(10000, 400f, 1000f, 5.6f, false);
        }
    }
}
