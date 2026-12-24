using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using AutoTrader.Report;
using Xunit;

namespace SpeedTradingTests
{
    /// <summary>
    /// The agreed wording of the trade report summary and the chat lines, in both languages: the English default in the source and the
    /// German entry of the language file, matched by string id.
    /// </summary>
    public class SpecTextsTests
    {
        [Theory]
        [InlineData("AutoTrader_Report_NetGold", "Net gold", "Netto-Gold")]
        [InlineData("AutoTrader_Report_RealisedProfit", "Realised profit", "Realisierter Gewinn")]
        [InlineData("AutoTrader_Report_Invested", "Investments", "Investitionen")]
        [InlineData("AutoTrader_Report_CashFloor", "Cash floor", "Bargeldgrenze")]
        [InlineData("AutoTrader_Report_Before", "Before", "Vorher")]
        [InlineData("AutoTrader_Report_After", "After", "Nachher")]
        [InlineData("AutoTrader_Report_Cargo", "Cargo (max {N})", "Laderaum (max. {N})")]
        [InlineData("AutoTrader_Report_Speed", "Speed", "Tempo")]
        [InlineData("AutoTrader_Report_GrainReserve", "Grain days (target {N})", "Getreidetage (Soll {N})")]
        [InlineData("AutoTrader_Msg_TradeSummary", "Trade: sold {SOLD}, bought {BOUGHT}, {NET} gold.", "Handel: {SOLD} verkauft, {BOUGHT} gekauft, {NET} Gold.")]
        [InlineData("AutoTrader_Msg_NothingTraded", "Trade: nothing traded.", "Handel: nichts gehandelt.")]
        [InlineData("AutoTrader_Msg_NoFleet", "No fleet.", "Keine Flotte.")]
        [InlineData("AutoTrader_Msg_ChatQuestsUnreadable", "Quest goods unprotected.", "Questwaren ungeschützt.")]
        [InlineData("AutoTrader_Report_ChatSuffix", "Details: Trade report", "Details: Handelsbericht")]
        [InlineData("AutoTrader_Report_ChatSuffixTown", "Details: Trade report (town menu)", "Details: Handelsbericht (Stadtmenü)")]
        [InlineData("AutoTrader_Msg_TradeSummaryStored", "{COUNT} stored.", "{COUNT} eingelagert.")]
        [InlineData("AutoTrader_Msg_ChatWageSale", "Sold for wages (-{LOSS}).", "Für Löhne verkauft (-{LOSS}).")]
        [InlineData("AutoTrader_Msg_ChatQuestKept", "Quest goods kept.", "Questwaren behalten.")]
        [InlineData("AutoTrader_Msg_RunFailed", "AutoTrader: trading failed (details in AutoTrader.log).", "AutoTrader: Handel fehlgeschlagen (siehe AutoTrader.log).")]
        [InlineData("AutoTrader_Msg_WarehouseQuestsUnreadable", "Warehouse: quests unreadable, nothing sold or loaded.", "Lager: Quests nicht lesbar, nichts verkauft oder geladen.")]
        [InlineData("AutoTrader_Msg_WaitFoodShort", "Trade: not enough food while waiting ({DAYS} days left).", "Handel: beim Warten zu wenig Nahrung (noch {DAYS} Tage).")]
        [InlineData("AutoTrader_Msg_WarehouseLoaded", "Warehouse {TOWN}: {PARTY} loaded {COUNT} for {GOLD} gold, {LEFT} left.", "Lager {TOWN}: {PARTY} lud {COUNT} für {GOLD} Gold, {LEFT} übrig.")]
        [InlineData("AutoTrader_Msg_WarehouseConsigned", "Warehouse {TOWN}: consigned {COUNT} for {GOLD} gold, {LEFT} left.", "Lager {TOWN}: {COUNT} in Kommission für {GOLD} Gold, {LEFT} übrig.")]
        [InlineData("AutoTrader_Msg_WarehouseUndoFailed", "Warehouse: {COUNT} items may be duplicated. Check Keep, Open stash.", "Lager: {COUNT} Waren evtl. doppelt. Prüft Festung, Offenes Versteck.")]
        [InlineData("AutoTrader_Msg_VersionMismatch", "AutoTrader is built for {MOD_VERSION}, game is {GAME_VERSION}. Check the mod page.", "AutoTrader ist für {MOD_VERSION}, Spiel ist {GAME_VERSION}. Mod-Seite prüfen.")]
        [InlineData("AutoTrader_Msg_DebugActive", "AutoTrader debug logging is on: autotrading is much slower.", "AutoTrader-Debug-Protokoll an: Autohandel ist deutlich langsamer.")]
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

    /// <summary>Every text the mod puts into the chat, filled with large but realistic values, fits one line.</summary>
    public class ChatTextLengthTests
    {
        private static readonly Dictionary<string, string> Samples = new Dictionary<string, string>
        {
            { "SOLD", "1,240" }, { "BOUGHT", "1,380" }, { "NET", "+125,400" }, { "LOSS", "12,500" }, { "COUNT", "1240" },
            { "DAYS", "12" }, { "TOWN", "Ortysia Castle" }, { "PARTY", "Caravan of Derthert" }, { "GOLD", "125400" },
            { "LEFT", "1240" }, { "MOD_VERSION", "v1.5.7" }, { "GAME_VERSION", "v1.5.10" }
        };

        [Theory]
        [InlineData("AutoTrader_Msg_TradeSummary")]
        [InlineData("AutoTrader_Msg_NothingTraded")]
        [InlineData("AutoTrader_Msg_NoFleet")]
        [InlineData("AutoTrader_Msg_ChatQuestsUnreadable")]
        [InlineData("AutoTrader_Report_ChatSuffix")]
        [InlineData("AutoTrader_Report_ChatSuffixTown")]
        [InlineData("AutoTrader_Msg_TradeSummaryStored")]
        [InlineData("AutoTrader_Msg_ChatWageSale")]
        [InlineData("AutoTrader_Msg_ChatQuestKept")]
        [InlineData("AutoTrader_Msg_TakenBack")]
        [InlineData("AutoTrader_Msg_RunFailed")]
        [InlineData("AutoTrader_Msg_ReportFailed")]
        [InlineData("AutoTrader_Msg_WaitFoodShort")]
        [InlineData("AutoTrader_Msg_WarehouseLoaded")]
        [InlineData("AutoTrader_Msg_WarehouseConsigned")]
        [InlineData("AutoTrader_Msg_WarehouseUndoFailed")]
        [InlineData("AutoTrader_Msg_WarehouseQuestsUnreadable")]
        [InlineData("AutoTrader_Msg_VersionMismatch")]
        [InlineData("AutoTrader_Msg_DebugActive")]
        public void ChatText_FitsOneLineInBothLanguages(string id)
        {
            foreach (string template in new[] { ModStrings.English(id), ModStrings.German(id) })
            {
                Assert.False(string.IsNullOrEmpty(template), id);
                string text = Samples.Aggregate(template, (t, sample) => t.Replace("{" + sample.Key + "}", sample.Value));
                Assert.DoesNotContain("{", text);
                Assert.True(text.Length <= RunChatLine.MaxLength, text.Length + ": " + text);
            }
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
