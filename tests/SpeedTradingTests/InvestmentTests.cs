using System.Globalization;
using AutoTrader.Diagnostics;
using AutoTrader.Report;
using Xunit;

namespace SpeedTradingTests
{
    /// <summary>T-0626: animals bought for speed, cargo or the herd are an investment, not a trade loss.</summary>
    public class InvestmentTests
    {
        private static TradeRunReport Run()
        {
            var r = new TradeReportRecorder();
            r.Begin("Ortysia", 412, false, 10000, 310f, 5.0f);
            r.RecordUnit(ReportAction.Bought, "h", "horse", "Horse", 1000, ReportReason.RidingMountForSpeed);
            r.RecordUnit(ReportAction.Bought, "m", "mule", "Mule", 200, ReportReason.PackAnimalForCargo);
            r.RecordUnit(ReportAction.Bought, "c", "cow", "Cow", 84, ReportReason.LivestockForHerd);
            r.RecordUnit(ReportAction.Bought, "s", "sheep", "Sheep", 40, ReportReason.LivestockForTrade);
            r.RecordUnit(ReportAction.Bought, "w", "sword", "Sword", 30, ReportReason.HardwoodForSmithing);
            r.RecordUnit(ReportAction.Bought, "g", "grain", "Grain", 10, ReportReason.GrainReserve);
            r.RecordUnit(ReportAction.Sold, "h", "horse", "Horse", 500, ReportReason.SpareMount);
            return r.Close(10000 - 1364 + 500, 20f, 30f, 5.5f, false);
        }

        [Fact]
        public void InvestedGold_SumsOnlyMountsPackAnimalsAndHerdLivestock()
        {
            TradeRunReport report = Run();
            Assert.Equal(1284, report.InvestedGold);
            Assert.Equal(-864, report.NetGold);
        }

        [Fact]
        public void RunBreakdown_SumsTheSameInvestment()
        {
            var b = new RunBreakdown();
            b.AddBuy(ReportReason.RidingMountForSpeed, 1000);
            b.AddBuy(ReportReason.PackAnimalForCargo, 200);
            b.AddBuy(ReportReason.LivestockForHerd, 84);
            b.AddBuy(ReportReason.LivestockForTrade, 40);
            b.AddBuy(ReportReason.HardwoodForSmithing, 30);
            b.AddBuy(ReportReason.ResaleProfit, 7);
            Assert.Equal(1284, b.Invested);
            Assert.Contains(" invested=1284 margin=", ProofLines.RunEnd(0, 6, -1361, 2000, 639, 6, 5, 9, false, 1, b));
        }

        [Fact]
        public void Presenter_ShowsInvestmentAndCargoAgainstCapacityOnBothSides()
        {
            TradeReportView view = TradeReportPresenter.Present(Run(), 1, 1, new CultureInfo("en-US"));
            Assert.Equal("1,284", view.InvestedText);
            Assert.Equal("-864", view.NetGold.Text);
            Assert.Equal("310", view.CargoBeforeText);
            Assert.Equal("20", view.CargoAfterText);
            Assert.Equal("30", view.CapacityText);
        }
    }
}
