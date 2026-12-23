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
        // Rows of the fullest tab, at most 4 (3 with a note line), at least 1. The popup loses one row height for
        // each row the list does not need.
        [Theory]
        [InlineData(0, false, false, 1, 751)]
        [InlineData(1, false, false, 1, 751)]
        [InlineData(2, false, false, 2, 814)]
        [InlineData(4, false, false, 4, 940)]
        [InlineData(9, false, false, 4, 940)]
        [InlineData(1, true, false, 1, 814)]
        [InlineData(5, false, true, 3, 940)]
        [InlineData(3, true, true, 3, 940)]
        public void Height_ShowsTheRowsOfTheFullestTab(int fullestTab, bool aborted, bool pending, int rows, int popup)
        {
            Assert.Equal(rows, ReportListSize.Rows(fullestTab, aborted, pending));
            Assert.Equal(rows * (ReportListSize.RowHeight + ReportListSize.RowGap) + ReportListSize.ScrollMargins,
                ReportListSize.Height(fullestTab, aborted, pending));
            Assert.Equal(popup, ReportListSize.PopupHeight(fullestTab, aborted, pending));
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
