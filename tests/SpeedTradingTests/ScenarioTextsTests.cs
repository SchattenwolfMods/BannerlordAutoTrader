using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using AutoTrader.Diagnostics;
using Xunit;

namespace SpeedTradingTests
{
    /// <summary>
    /// The in-game scenarios read the mod log and repeat mod texts, and only the rig builds them. A marker, pattern or
    /// sample that no longer matches what the mod writes would let an absence check pass without looking at anything,
    /// so their sources are read here.
    /// </summary>
    public class ScenarioTextsTests
    {
        private static readonly string RunErrorLine =
            ProofLines.Error("AutoTraderLogic.PerformAutoTrade", "NullReferenceException", "boom");

        private static string ScenarioDir()
        {
            return Path.Combine(ModStrings.Root(), "tests", "InGame", "AutoTraderSpeed.Scenarios");
        }

        private static IEnumerable<string> ScenarioSources()
        {
            return Directory.GetFiles(ScenarioDir(), "*.cs").Select(File.ReadAllText);
        }

        private static string Source(string scenario)
        {
            return File.ReadAllText(Path.Combine(ScenarioDir(), scenario + ".cs"));
        }

        private static string Constant(string source, string name)
        {
            Match match = Regex.Match(source, "const string " + name + " = \"([^\"]*)\";");
            Assert.True(match.Success, "no constant " + name);
            return match.Groups[1].Value;
        }

        [Fact]
        public void CrashMarkersMatchTheErrorLineOfAFailedRun()
        {
            List<string> markers = ScenarioSources()
                .SelectMany(source => Regex.Matches(source, "const string CrashLogMarker = \"([^\"]*)\";").Cast<Match>())
                .Select(m => m.Groups[1].Value)
                .ToList();

            Assert.True(markers.Count >= 13, "only " + markers.Count + " crash markers found");
            Assert.All(markers, marker => Assert.StartsWith(marker, RunErrorLine));
            Assert.Contains("LogError(\"AutoTraderLogic.PerformAutoTrade\"",
                File.ReadAllText(Path.Combine(ModStrings.Root(), "AutoTrader", "src", "AutoTraderLogic.cs")));
        }

        [Fact]
        public void HealthLooksForTheErrorLineOfAFailedRun()
        {
            Match list = Regex.Match(Source("HealthScenario"), @"ErrorMarkers =\s*\{([^}]*)\}");
            IEnumerable<string> markers = Regex.Matches(list.Groups[1].Value, "\"([^\"]*)\"").Cast<Match>()
                .Select(m => m.Groups[1].Value);

            Assert.Contains(markers, marker => RunErrorLine.StartsWith(marker) && marker.Contains("PerformAutoTrade"));
        }

        [Theory]
        [InlineData("Something terrible")]
        [InlineData("AutoTrader: sold")]
        public void NoScenarioLooksForARemovedChatText(string removed)
        {
            Assert.All(ScenarioSources(), source => Assert.DoesNotContain(removed, source));
        }

        [Fact]
        public void LocalizationSamplesRepeatTheMessagesOfTheMod()
        {
            List<Match> samples = Regex.Matches(Source("LocalizationDeScenario"),
                "Key = \"(AutoTrader_Msg_[A-Za-z_]+)\", English = \"([^\"]*)\"").Cast<Match>().ToList();

            Assert.Equal(3, samples.Count);
            Assert.All(samples, m => Assert.Equal(ModStrings.English(m.Groups[1].Value), m.Groups[2].Value));
        }

        [Fact]
        public void EarlyGameLogsTheSummaryLineOfARun()
        {
            Match pattern = Regex.Match(Source("EarlyGameScenario"), "Regex SummaryLine = new Regex\\(@\"([^\"]*)\"");
            string line = ModStrings.English("AutoTrader_Msg_TradeSummary")
                .Replace("{SOLD}", "12").Replace("{BOUGHT}", "30").Replace("{NET}", "+1,240");

            Assert.True(pattern.Success, "no SummaryLine pattern");
            Assert.Matches(pattern.Groups[1].Value, line);
        }

        [Fact]
        public void GermanUiCheckLooksForTheGermanTexts()
        {
            string source = Source("TradeReportUiScenario");

            Assert.StartsWith(Constant(source, "GermanSummaryStart"), ModStrings.German("AutoTrader_Msg_TradeSummary"));
            Assert.Contains(Constant(source, "GermanSoldFragment"), ModStrings.German("AutoTrader_Msg_TradeSummary"));
            Assert.EndsWith(Constant(source, "GermanInvestedEnd"), ModStrings.German("AutoTrader_Msg_TradeSummaryInvested"));
        }
    }
}
