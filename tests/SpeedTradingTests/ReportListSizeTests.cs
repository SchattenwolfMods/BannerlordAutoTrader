using System;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using AutoTrader.Report;
using Xunit;

namespace SpeedTradingTests
{
    public class ReportListSizeTests
    {
        [Theory]
        [InlineData(false, false, 4)]
        [InlineData(true, false, 3)]
        [InlineData(false, true, 3)]
        [InlineData(true, true, 3)]
        public void Height_ShowsWholeRowsOnly(bool aborted, bool pending, int rows)
        {
            Assert.Equal(rows, ReportListSize.VisibleRows(aborted, pending));
            Assert.Equal(rows * (ReportListSize.RowHeight + ReportListSize.RowGap) + ReportListSize.ScrollMargins, ReportListSize.Height(aborted, pending));
        }

        [Fact]
        public void RowHeight_MatchesThePrefabConstant()
        {
            string dir = AppContext.BaseDirectory;
            while (dir != null && !File.Exists(Path.Combine(dir, "AutoTrader", "src", "AutoTrader.csproj")))
                dir = Path.GetDirectoryName(dir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            Assert.NotNull(dir);

            XDocument prefab = XDocument.Load(Path.Combine(dir, "AutoTrader", "GUI", "Prefabs", "AutoTraderSpeedTradeReport.xml"));
            XElement constant = prefab.Descendants("Constant").Single(c => (string)c.Attribute("Name") == "Row.Height");
            Assert.Equal(ReportListSize.RowHeight, (int)constant.Attribute("Value"));

            XElement row = prefab.Descendants("BrushWidget").Single(w => (string)w.Attribute("Id") == "RowTemplate");
            Assert.Equal(ReportListSize.RowGap, (int)row.Attribute("MarginBottom"));
        }
    }
}
