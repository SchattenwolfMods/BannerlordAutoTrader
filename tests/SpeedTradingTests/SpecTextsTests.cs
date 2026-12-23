using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Xunit;

namespace SpeedTradingTests
{
    /// <summary>
    /// The agreed wording of the trade report summary, in both languages: the English default in the source and the
    /// German entry of the language file, matched by string id.
    /// </summary>
    public class SpecTextsTests
    {
        [Theory]
        [InlineData("AutoTrader_Report_NetGold", "Net gold", "Netto-Gold")]
        [InlineData("AutoTrader_Report_RealisedProfit", "Realised profit", "Realisierter Gewinn")]
        [InlineData("AutoTrader_Report_Invested", "Investments", "Investitionen")]
        [InlineData("AutoTrader_Report_CashFloor", "Cash floor", "Goldreserve")]
        [InlineData("AutoTrader_Report_Before", "Before", "Vorher")]
        [InlineData("AutoTrader_Report_After", "After", "Nachher")]
        [InlineData("AutoTrader_Report_Cargo", "Cargo (max {N})", "Laderaum (max. {N})")]
        [InlineData("AutoTrader_Report_Speed", "Speed", "Tempo")]
        [InlineData("AutoTrader_Report_GrainReserve", "Grain days (target {N})", "Getreidetage (Soll {N})")]
        public void Text_IsAsAgreed(string id, string english, string german)
        {
            Assert.Equal(english, ModStrings.English(id));
            Assert.Equal(german, ModStrings.German(id));
        }

        [Fact]
        public void SpeedHint_CarriesTheUnitAndTheChange()
        {
            Assert.Contains("map units/h", ModStrings.English("AutoTrader_Report_HintSpeed"));
            Assert.Contains("{DELTA}", ModStrings.English("AutoTrader_Report_HintSpeed"));
            Assert.Contains("Karteneinheiten/h", ModStrings.German("AutoTrader_Report_HintSpeed"));
            Assert.Contains("{DELTA}", ModStrings.German("AutoTrader_Report_HintSpeed"));
        }
    }

    /// <summary>The mod's localised strings, read from the files: English from the source literals, German from the XML.</summary>
    internal static class ModStrings
    {
        public static string Root()
        {
            string dir = AppContext.BaseDirectory;
            while (dir != null && !File.Exists(Path.Combine(dir, "AutoTrader", "src", "AutoTrader.csproj")))
            {
                dir = Path.GetDirectoryName(dir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            }
            Assert.NotNull(dir);
            return dir;
        }

        /// <summary>The English default of a string id, or null when no literal carries the id.</summary>
        public static string English(string id)
        {
            var literal = new Regex("\"\\{=" + Regex.Escape(id) + "\\}((?:\\\\.|[^\"\\\\])*)\"");
            return Directory.GetFiles(Path.Combine(Root(), "AutoTrader", "src"), "*.cs", SearchOption.AllDirectories)
                .SelectMany(file => literal.Matches(File.ReadAllText(file)).Cast<Match>())
                .Select(m => m.Groups[1].Value)
                .FirstOrDefault();
        }

        /// <summary>The German text of a string id, or null when the language file has none.</summary>
        public static string German(string id)
        {
            string file = Path.Combine(Root(), "AutoTrader", "ModuleData", "Languages", "DE", "std_autotrader_strings_de.xml");
            return XDocument.Load(file).Descendants("string")
                .Where(s => (string)s.Attribute("id") == id)
                .Select(s => (string)s.Attribute("text"))
                .SingleOrDefault();
        }
    }
}
