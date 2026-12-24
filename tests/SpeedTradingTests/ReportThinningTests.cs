using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using AutoTrader.Report;
using Xunit;

namespace SpeedTradingTests
{
    /// <summary>Menu thinning of the trade report window: three figures (net gold, realised profit, speed), no unit
    /// price column, one way to close it.</summary>
    public class ReportThinningTests
    {
        private static XDocument Prefab()
        {
            return XDocument.Load(Path.Combine(ModStrings.Root(), "AutoTrader", "GUI", "Prefabs", "AutoTraderSpeedTradeReport.xml"));
        }

        private static string[] Bound(XElement root)
        {
            return root.DescendantsAndSelf().Attributes().Select(a => a.Value).Where(v => v.StartsWith("@") || v.StartsWith("{")).ToArray();
        }

        [Fact]
        public void Summary_ShowsThreeFigures_EachWithItsHover()
        {
            XElement summary = Prefab().Descendants().Single(e => (string)e.Attribute("Id") == "SummaryPanel");

            Assert.Equal(new[] { "{NetGoldHint}", "{ProfitHint}", "{SpeedHint}" },
                summary.Descendants("HintWidget").Select(h => (string)h.Attribute("DataSource")).ToArray());
            Assert.Equal(new[] { "@NetGoldText", "@ProfitText", "@SpeedAfterText", "@SpeedBeforeText" },
                Bound(summary).Where(v => v.EndsWith("Text"))
                    .Where(v => v != "@AbortedText" && v != "@PendingText").OrderBy(v => v, System.StringComparer.Ordinal).ToArray());
        }

        [Fact]
        public void Table_HasNoUnitPriceColumn()
        {
            string[] bound = Bound(Prefab().Root);

            Assert.DoesNotContain("@PriceText", bound);
            Assert.DoesNotContain("@ColumnPrice", bound);
        }

        [Fact]
        public void Window_ClosesWithOneButtonOnly()
        {
            Assert.Single(Prefab().Descendants().Where(e => (string)e.Attribute("Command.Click") == "ExecuteClose"));
        }

        [Theory]
        [InlineData(0, null)]
        [InlineData(1284, "1,284")]
        public void GoldPutIntoAnimals_IsToldOnlyWhenThereIsSome(int gold, string expected)
        {
            var recorder = new TradeReportRecorder();
            recorder.Begin("Ortysia", 412, false, 10000, 20f, 6.4f);
            if (gold > 0)
            {
                recorder.RecordUnit(ReportAction.Bought, "h", "sumpter_horse", "Sumpter Horse", gold, ReportReason.PackAnimalForCargo);
            }
            TradeReportView view = TradeReportPresenter.Present(recorder.Close(10000 - gold, 20f, 30f, 6.4f, false), 1, 1,
                new CultureInfo("en-US"));

            Assert.Equal(expected, view.InvestedText);
        }

        [Fact]
        public void NetGoldHover_CarriesTheAnimalInvestment()
        {
            string vm = File.ReadAllText(Path.Combine(ModStrings.Root(), "AutoTrader", "src", "UI", "TradeReportVM.cs"));

            Assert.Contains("ReportTexts.HintInvested", vm);
            Assert.Contains("\"GOLD\", _view.InvestedText", vm);
        }
    }
}
