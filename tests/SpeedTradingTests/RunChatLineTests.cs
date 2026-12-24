using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AutoTrader.Report;
using Xunit;

namespace SpeedTradingTests
{
    /// <summary>T-0631: one run gives at most one chat line, at most 90 characters long, filled in order of priority.
    /// What does not fit reaches the mod log once, with the proof log on or off.</summary>
    public class RunChatLineTests
    {
        private static RunChatParts Parts()
        {
            var parts = new RunChatParts
            {
                Summary = "SUMMARY",
                NothingTraded = "NOTHING",
                NoFleet = "NOFLEET",
                QuestsUnreadable = "UNREADABLE",
                Pointer = "POINTER",
                Stored = "STORED",
                WageSale = "WAGES",
                QuestKept = "QUEST"
            };
            parts.Details.Add("HELD");
            parts.Details.Add(null);
            return parts;
        }

        private static string Text(int length, char fill = 'x')
        {
            return new string(fill, length);
        }

        [Fact]
        public void Traded_WithAWindow_PointsToItLastAndLeavesTheDetailsOut()
        {
            Assert.Equal("SUMMARY UNREADABLE NOFLEET WAGES QUEST STORED POINTER",
                RunChatLine.Compose(true, true, Parts()));
        }

        [Fact]
        public void Traded_WithoutAWindow_AppendsTheDetailsAndHasNoPointer()
        {
            Assert.Equal("SUMMARY UNREADABLE NOFLEET WAGES QUEST STORED HELD",
                RunChatLine.Compose(true, false, Parts()));
        }

        [Fact]
        public void NoTrade_WithNews_SaysThatNothingWasTraded()
        {
            Assert.Equal("NOTHING UNREADABLE NOFLEET WAGES QUEST STORED POINTER",
                RunChatLine.Compose(false, true, Parts()));

            var warningOnly = new RunChatParts { NothingTraded = "NOTHING", NoFleet = "NOFLEET", Pointer = "POINTER" };
            Assert.Equal("NOTHING NOFLEET", RunChatLine.Compose(false, false, warningOnly));

            var detailOnly = new RunChatParts { NothingTraded = "NOTHING", Pointer = "POINTER" };
            detailOnly.Details.Add("HELD");
            Assert.Equal("NOTHING POINTER", RunChatLine.Compose(false, true, detailOnly));
        }

        [Fact]
        public void NoTrade_NothingToTell_GivesNoLine()
        {
            var parts = new RunChatParts { Summary = "SUMMARY", Pointer = "POINTER", NothingTraded = "NOTHING" };

            Assert.Null(RunChatLine.Compose(false, true, parts));
        }

        [Fact]
        public void TheLine_HoldsExactlyNinetyCharacters()
        {
            var parts = new RunChatParts { Summary = Text(40), Stored = Text(49, 's') };
            Assert.Equal(90, RunChatLine.Compose(true, true, parts).Length);

            parts.Stored = Text(50, 's');
            Assert.Equal(parts.Summary, RunChatLine.Compose(true, true, parts));
        }

        [Fact]
        public void WhatIsListedFirst_GetsTheRoomFirst_AndASmallerLaterPieceStillFits()
        {
            var parts = new RunChatParts
            {
                Summary = Text(50),
                NoFleet = Text(10, 'f'),
                Pointer = Text(20, 'p'),
                Stored = Text(5, 's'),
                WageSale = Text(20, 'w')
            };

            string line = RunChatLine.Compose(true, true, parts);

            // 50 + fleet 11 + wage sale 21 = 82; the pointer would make 103, stored makes 88.
            Assert.Equal(parts.Summary + " " + parts.NoFleet + " " + parts.WageSale + " " + parts.Stored, line);
        }

        [Fact]
        public void Aborted_KeepsTheWarningsWhileTheyFit()
        {
            Assert.Equal("FAILED QUESTS NOFLEET", RunChatLine.Aborted("FAILED", "NOFLEET", "QUESTS"));
            Assert.Equal(Text(60) + " " + Text(20, 'q'), RunChatLine.Aborted(Text(60), Text(20, 'f'), Text(20, 'q')));
            Assert.Equal("FAILED QUESTS", RunChatLine.Aborted("FAILED", null, "QUESTS"));
            Assert.Equal("FAILED", RunChatLine.Aborted("FAILED", null, null));

            string failure = Text(80);
            Assert.Equal(failure, RunChatLine.Aborted(failure, Text(12, 'f'), Text(20, 'q')));
        }

        [Fact]
        public void Unshown_IsEveryNoteTheLineDoesNotCarry()
        {
            var notes = new[] { "Held: Wine", "Sold 2 Wine", null, "Kept: Fish" };

            Assert.Equal(new[] { "Sold 2 Wine", "Kept: Fish" }, RunChatLine.Unshown("Trade: 1 Held: Wine", notes));
            Assert.Equal(new[] { "Held: Wine", "Sold 2 Wine", "Kept: Fish" }, RunChatLine.Unshown(null, notes));
        }

        private static string Source(params string[] path)
        {
            return File.ReadAllText(Path.Combine(new[] { ModStrings.Root(), "AutoTrader", "src" }.Concat(path).ToArray()));
        }

        [Fact]
        public void RunWithoutTradeScreen_SaysWageSaleAndKeptQuestGoods_AndPointsToTheTownMenu()
        {
            string source = Source("AutoTraderLogic.cs");
            string behavior = Source("AutoTraderBehavior.cs");

            Assert.Contains("if (!TradeScreenOpened)", source);
            Assert.Contains("parts.WageSale = ", source);
            Assert.Contains("parts.QuestKept = ", source);
            // The pieces without a longer log line of their own are logged when the line has no room for them.
            Assert.Contains("_logNotes.Add(_fleetWarning);", source);
            // The pointer is no news: a line without room for it does not send it to the log.
            Assert.DoesNotContain("_logNotes.Add(parts.Pointer)", source);
            Assert.Contains("parts.Pointer = new TextObject(ReportTexts.ChatSuffixTown).ToString();", source);
            Assert.Contains("MenuOptionAnchors.TownReport", behavior);
            Assert.Contains("_reportHistory.Reports.Count > 0", behavior);
        }

        [Fact]
        public void LogOnlyNotes_DoNotRelyOnTheProofLog()
        {
            string source = Source("AutoTraderLogic.cs");

            // Only the two chat lines themselves may leave the logging to the [chat] proof line.
            string[] covered = source.Split('\n').Where(l => l.Contains("coveredByProofLog: true")).Select(l => l.Trim()).ToArray();
            Assert.Equal(new[]
            {
                "AutoTraderHelpers.PrintMessage(takenBack, coveredByProofLog: true);",
                "AutoTraderHelpers.PrintMessage(_chatLine, coveredByProofLog: true);"
            }, covered);
            // Also a run that throws keeps the notes it had collected.
            // The trading state is unset first, so a failing log write cannot leave it set.
            Assert.Matches(@"finally\s*\{[^}]*IsTradingActive = false;[^}]*LogUnshownNotes\(\);", source);
        }

        [Fact]
        public void NoExceptionText_ReachesTheChat()
        {
            Assert.DoesNotContain("{ERROR}", Source("AutoTraderLogic.cs"));

            string screen = Source("UI", "TradeReportScreen.cs");
            Assert.Contains("PrintMessage(new TextObject(ReportTexts.OpenFailed).ToString());", screen);
            Assert.Contains("LogErrorText(\"report open failed: \" + reason);", screen);

            string warehouse = Source("AutoTraderLogicConnector.Warehouse.cs");
            Assert.DoesNotContain("PrintMessage(questWarning)", warehouse);
        }
    }

    /// <summary>Run lines put together from the shipped English and German texts with typical numbers.</summary>
    public class RunLineCompositionTests
    {
        private static Func<string, string> Texts(string language)
        {
            bool german = language == "DE";
            var samples = new Dictionary<string, string>
            {
                { "SOLD", "124" }, { "BOUGHT", "138" }, { "NET", german ? "+1.250" : "+1,250" }, { "LOSS", "350" }
            };
            return id => samples.Aggregate(german ? ModStrings.German(id) : ModStrings.English(id),
                (text, sample) => text.Replace("{" + sample.Key + "}", sample.Value));
        }

        private static RunChatParts TownRun(Func<string, string> text)
        {
            return new RunChatParts
            {
                Summary = text("AutoTrader_Msg_TradeSummary"),
                Pointer = text("AutoTrader_Report_ChatSuffixTown")
            };
        }

        [Theory]
        [InlineData("EN", "Trade: sold 124, bought 138, +1,250 gold. Sold for wages (-350).")]
        [InlineData("DE", "Handel: 124 verkauft, 138 gekauft, +1.250 Gold. Für Löhne verkauft (-350).")]
        public void TownRun_WithAWageSale_SaysItInsteadOfPointingToTheReport(string language, string expected)
        {
            Func<string, string> text = Texts(language);
            RunChatParts parts = TownRun(text);
            parts.WageSale = text("AutoTrader_Msg_ChatWageSale");

            Assert.Equal(expected, RunChatLine.Compose(true, true, parts));
        }

        [Theory]
        [InlineData("EN", "Trade: sold 124, bought 138, +1,250 gold. Quest goods kept.")]
        [InlineData("DE", "Handel: 124 verkauft, 138 gekauft, +1.250 Gold. Questwaren behalten.")]
        public void TownRun_WithKeptQuestGoods_SaysItInsteadOfPointingToTheReport(string language, string expected)
        {
            Func<string, string> text = Texts(language);
            RunChatParts parts = TownRun(text);
            parts.QuestKept = text("AutoTrader_Msg_ChatQuestKept");

            Assert.Equal(expected, RunChatLine.Compose(true, true, parts));
        }

        [Theory]
        [InlineData("EN", "Trade: sold 124, bought 138, +1,250 gold. Quest goods unprotected. No fleet.")]
        [InlineData("DE", "Handel: 124 verkauft, 138 gekauft, +1.250 Gold. Questwaren ungeschützt. Keine Flotte.")]
        public void Run_WithoutFleetAndUnreadableQuests_SaysBoth(string language, string expected)
        {
            Func<string, string> text = Texts(language);
            var parts = new RunChatParts
            {
                Summary = text("AutoTrader_Msg_TradeSummary"),
                NoFleet = text("AutoTrader_Msg_NoFleet"),
                QuestsUnreadable = text("AutoTrader_Msg_ChatQuestsUnreadable"),
                Pointer = text("AutoTrader_Report_ChatSuffix")
            };

            Assert.Equal(expected, RunChatLine.Compose(true, true, parts));
        }

        // German has no room for both warnings; the fleet warning then reaches the mod log.
        [Theory]
        [InlineData("EN", "AutoTrader: trading failed (details in AutoTrader.log). Quest goods unprotected. No fleet.")]
        [InlineData("DE", "AutoTrader: Handel fehlgeschlagen (siehe AutoTrader.log). Questwaren ungeschützt.")]
        public void AbortedRun_WithBothWarnings_KeepsTheQuestWarning(string language, string expected)
        {
            Func<string, string> text = Texts(language);

            string line = RunChatLine.Aborted(text("AutoTrader_Msg_RunFailed"), text("AutoTrader_Msg_NoFleet"),
                text("AutoTrader_Msg_ChatQuestsUnreadable"));

            Assert.Equal(expected, line);
        }
    }
}
