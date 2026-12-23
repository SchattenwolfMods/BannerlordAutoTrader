using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using AutoTrader.Report;
using Xunit;

namespace SpeedTradingTests
{
    /// <summary>Layout rules of the trade report window, read from its prefab and view model sources. Engine-free.</summary>
    public class TradeReportWindowTests
    {
        // Every brush the window may use, with the font size the vanilla brush file (v1.5.7) gives it; 0 = the brush
        // draws no text in this window. A new brush needs its size looked up there first. The sizes allowed for text
        // are 20, 24 and 36.
        private static readonly Dictionary<string, int> BrushFontSizes = new Dictionary<string, int>
        {
            { "Popup.Title.Text", 36 },
            { "Popup.Button.Text", 24 },
            { "Clan.Stat.Name.Text", 24 },
            { "Clan.Stat.Value.Text", 24 },
            { "Popup.Description.Text", 20 },
            { "Clan.Subtitle.Text", 20 },
            { "InventoryWeightFont", 20 },
            { "ButtonLeftBigArrowBrush1", 0 },
            { "ButtonRightBigArrowBrush1", 0 },
            { "Crafting.History.Tuple", 0 },
            { "Header.Tab.Left", 0 },
            { "Header.Tab.Center", 0 },
            { "Header.Tab.Right", 0 },
            { "Popup.CloseButton", 0 },
            { "Popup.Done.Button.NineGrid", 0 },
        };

        // Bound by the vanilla item image view model, not by ours.
        private static readonly string[] ImageBindings = { "Id", "AdditionalArgs", "TextureProviderName" };

        private static XDocument Prefab()
        {
            return XDocument.Load(Path.Combine(ModStrings.Root(), "AutoTrader", "GUI", "Prefabs", "AutoTraderSpeedTradeReport.xml"));
        }

        private static XElement ById(XDocument prefab, string id)
        {
            return prefab.Descendants().Single(e => (string)e.Attribute("Id") == id);
        }

        private static string Source(params string[] path)
        {
            return File.ReadAllText(Path.Combine(new[] { ModStrings.Root(), "AutoTrader", "src" }.Concat(path).ToArray()));
        }

        [Fact]
        public void Window_UsesOnlyAllowlistedBrushes()
        {
            string[] used = Prefab().Descendants().Attributes()
                .Where(a => a.Name.LocalName == "Brush" || a.Name.LocalName == "BrushName")
                .Select(a => a.Value)
                .Distinct()
                .ToArray();

            Assert.Empty(used.Where(brush => !BrushFontSizes.ContainsKey(brush)));
            Assert.All(BrushFontSizes.Values, size => Assert.Contains(size, new[] { 0, 20, 24, 36 }));
        }

        [Fact]
        public void Window_ShowsNoArrowText()
        {
            var texts = new List<string>();
            texts.AddRange(Prefab().Descendants().Attributes().Select(a => a.Value));
            texts.AddRange(typeof(ReportTexts).GetFields().Select(f => (string)f.GetRawConstantValue()));
            // Log lines ("click tab 1 -> run 2") are not part of the window.
            string code = string.Join("\n", (Source("UI", "TradeReportVM.cs") + "\n" + Source("Report", "TradeReportPresenter.cs"))
                .Split('\n').Where(line => !line.Contains("AutoTraderHelpers.") && !line.TrimStart().StartsWith("//")));
            texts.AddRange(Regex.Matches(code, "\"[^\"\r\n]*\"").Cast<Match>().Select(m => m.Value));

            Assert.Empty(texts.Where(t => t.Contains("->")));
        }

        [Theory]
        [InlineData("SummaryPanel")]
        [InlineData("GoodsPanel")]
        public void Section_HasAtLeastTwelvePixelsInnerPadding(string id)
        {
            XElement frame = ById(Prefab(), id).Element("Children").Elements()
                .Single(e => (string)e.Attribute("Sprite") == "frame_small_9");
            XElement content = frame.Element("Children").Elements().Single();

            foreach (string side in new[] { "MarginLeft", "MarginRight", "MarginTop", "MarginBottom" })
            {
                int margin = (int?)content.Attribute(side) ?? 0;
                Assert.True(margin >= 12, id + " " + side + " is " + margin);
            }
        }

        [Fact]
        public void Popup_TakesItsHeightFromTheRows_InsideAFixedFrameSoItsTopStaysPut()
        {
            XElement popup = ById(Prefab(), "PopupContainer");
            Assert.Equal("@PopupHeight", (string)popup.Attribute("SuggestedHeight"));
            Assert.Equal("Top", (string)popup.Attribute("VerticalAlignment"));

            XElement anchor = popup.Parent.Parent;
            Assert.Equal("Fixed", (string)anchor.Attribute("HeightSizePolicy"));
            Assert.Equal(ReportListSize.PopupFullHeight, (int)anchor.Attribute("SuggestedHeight"));
            Assert.Equal("Center", (string)anchor.Attribute("VerticalAlignment"));
        }

        [Fact]
        public void EveryBinding_ExistsOnAViewModel()
        {
            string source = Source("UI", "TradeReportVM.cs") + Source("UI", "TradeReportRowVM.cs");
            var declared = new HashSet<string>(Regex.Matches(source, @"\[DataSourceProperty\]\s+public [\w<>\.]+ (\w+)")
                .Cast<Match>().Select(m => m.Groups[1].Value));
            var methods = new HashSet<string>(Regex.Matches(source, @"public void (Execute\w+)\(")
                .Cast<Match>().Select(m => m.Groups[1].Value));
            // HintViewModel's own commands, behind the HintWidgets.
            methods.Add("ExecuteBeginHint");
            methods.Add("ExecuteEndHint");

            string[] bound = Prefab().Descendants("Window").Descendants().Attributes()
                .Select(a => Regex.Match(a.Value, @"^(?:@(\w+)|\{(\w+)\})$"))
                .Where(m => m.Success)
                .Select(m => m.Groups[1].Value + m.Groups[2].Value)
                .Distinct()
                .ToArray();
            string[] commands = Prefab().Descendants().Attributes()
                .Where(a => a.Name.LocalName.StartsWith("Command."))
                .Select(a => a.Value)
                .Distinct()
                .ToArray();

            Assert.NotEmpty(bound);
            Assert.Empty(bound.Where(name => !declared.Contains(name) && !ImageBindings.Contains(name)));
            Assert.Empty(commands.Where(name => !methods.Contains(name)));
        }

        [Fact]
        public void TradeTable_ShowsBeforeAndAfterSeparately()
        {
            var recorder = new TradeReportRecorder();
            recorder.Begin("Ortysia", 412, false, 10000, 320f, 1.0f);
            recorder.RecordUnit(ReportAction.Bought, "g", "grain", "Grain", 18, ReportReason.GrainReserve);
            recorder.SetGrainReserve(19, 5);
            TradeReportView view = TradeReportPresenter.Present(recorder.Close(9982, 20f, 30f, 6.4f, false), 1, 1,
                new CultureInfo("en-US"));

            Assert.Equal("320", view.CargoBeforeText);
            Assert.Equal("20", view.CargoAfterText);
            Assert.Equal("30", view.CapacityText);
            Assert.Equal(ReportStatus.Neutral, view.CargoStatus);
            Assert.Equal("19", view.GrainDaysText);
            Assert.Equal("5", view.GrainTargetText);
        }

        [Fact]
        public void TradeTable_MarksOverCapacityAtTheAfterValue()
        {
            var recorder = new TradeReportRecorder();
            recorder.Begin("Ortysia", 412, false, 10000, 20f, 6.4f);
            recorder.RecordUnit(ReportAction.Bought, "g", "grain", "Grain", 18, ReportReason.GrainReserve);
            TradeReportView view = TradeReportPresenter.Present(recorder.Close(9982, 40f, 30f, 6.4f, false), 1, 1,
                new CultureInfo("en-US"));

            Assert.True(view.CargoOverCapacity);
            Assert.Equal(ReportStatus.Negative, view.CargoStatus);
        }

        [Fact]
        public void TradeTable_ShowsADashForGrainThatWasNotRecorded()
        {
            var recorder = new TradeReportRecorder();
            recorder.Begin("Ortysia", 412, false, 10000, 20f, 6.4f);
            recorder.RecordUnit(ReportAction.Bought, "g", "grain", "Grain", 18, ReportReason.GrainReserve);
            TradeReportView view = TradeReportPresenter.Present(recorder.Close(9982, 21f, 30f, 6.4f, false), 1, 1,
                new CultureInfo("en-US"));

            Assert.Equal("-", view.GrainDaysText);
            Assert.Equal("-", view.GrainTargetText);
        }

        [Fact]
        public void LongestList_IsTheFullestOfTheThreeTabs()
        {
            var recorder = new TradeReportRecorder();
            recorder.Begin("Ortysia", 412, false, 10000, 20f, 6.4f);
            recorder.RecordUnit(ReportAction.Bought, "g", "grain", "Grain", 18, ReportReason.GrainReserve);
            recorder.RecordKept("q", "iron", "Iron", ReportReason.QuestGoods, "Bring iron");
            recorder.RecordStored("s", "silk", "Silk", 3, ReportReason.MerchantOutOfGold);
            TradeReportView view = TradeReportPresenter.Present(recorder.Close(9982, 21f, 30f, 6.4f, false), 1, 1,
                new CultureInfo("en-US"));

            Assert.Equal(2, view.LongestList);
        }
    }
}
