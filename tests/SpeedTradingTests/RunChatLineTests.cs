using System;
using AutoTrader.Report;
using Xunit;

namespace SpeedTradingTests
{
    /// <summary>T-0631: one run gives at most one chat line.</summary>
    public class RunChatLineTests
    {
        [Fact]
        public void FailureDetail_IsOneLineWithTypeAndMessageAndNoStackTrace()
        {
            Exception thrown;
            try
            {
                throw new InvalidOperationException("first\r\nsecond");
            }
            catch (InvalidOperationException e)
            {
                thrown = e;
            }

            string detail = RunChatLine.FailureDetail(thrown);

            Assert.StartsWith("InvalidOperationException: first", detail);
            Assert.EndsWith("second", detail);
            Assert.DoesNotContain("\n", detail);
            Assert.DoesNotContain("\r", detail);
        }

        [Fact]
        public void KeptInChat_IsSaidBesideTheHint_AndNeverTwice()
        {
            var parts = Parts();
            parts.KeptInChat.Add("QUEST");

            Assert.Equal("SUMMARY INVESTED STORED QUEST HINT", RunChatLine.Compose(true, true, parts));
            Assert.Equal("SUMMARY INVESTED STORED HELD QUEST", RunChatLine.Compose(true, false, parts));
            Assert.Equal("NOTHING STORED HELD QUEST", RunChatLine.Compose(false, true, parts));
        }

        [Fact]
        public void RunWithoutTradeScreen_KeepsReleaseAndQuestNotes_AndPointsToTheTownMenu()
        {
            string dir = System.AppContext.BaseDirectory;
            while (!System.IO.File.Exists(System.IO.Path.Combine(dir, "AutoTrader", "src", "AutoTraderLogic.cs")))
            {
                dir = System.IO.Path.GetDirectoryName(dir);
            }
            string source = System.IO.File.ReadAllText(System.IO.Path.Combine(dir, "AutoTrader", "src", "AutoTraderLogic.cs"));
            string behavior = System.IO.File.ReadAllText(System.IO.Path.Combine(dir, "AutoTrader", "src", "AutoTraderBehavior.cs"));

            Assert.Contains("if (!TradeScreenOpened)", source);
            Assert.Contains("parts.KeptInChat.Add(_releaseNote);", source);
            Assert.Contains("parts.KeptInChat.Add(questNote);", source);
            Assert.Contains("parts.Hint = new TextObject(ReportTexts.ChatSuffixTown).ToString();", source);
            Assert.Contains("MenuOptionAnchors.TownReport", behavior);
            Assert.Contains("_reportHistory.Reports.Count > 0", behavior);
        }

        private static RunChatParts Parts()
        {
            var parts = new RunChatParts
            {
                Summary = "SUMMARY",
                Invested = "INVESTED",
                Stored = "STORED",
                Hint = "HINT",
                NothingTraded = "NOTHING"
            };
            parts.Details.Add("HELD");
            parts.Details.Add(null);
            parts.Details.Add("QUEST");
            return parts;
        }

        [Fact]
        public void Traded_LeavesTheDetailsToTheWindow()
        {
            Assert.Equal("SUMMARY INVESTED STORED HINT", RunChatLine.Compose(true, true, Parts()));
        }

        [Fact]
        public void Traded_WithoutAWindow_KeepsTheDetailsInTheLineAndDropsTheHint()
        {
            Assert.Equal("SUMMARY INVESTED STORED HELD QUEST", RunChatLine.Compose(true, false, Parts()));
        }

        [Fact]
        public void NoTrade_KeepsHeldGoodsInOneLineWithoutTheHint()
        {
            Assert.Equal("NOTHING STORED HELD QUEST", RunChatLine.Compose(false, true, Parts()));
        }

        [Fact]
        public void NoTrade_NothingToTell_GivesNoLine()
        {
            Assert.Null(RunChatLine.Compose(false, true, new RunChatParts { Summary = "SUMMARY", Hint = "HINT", NothingTraded = "NOTHING" }));
        }

        [Fact]
        public void StoredGoodsAreNamedWhereTheLineCarriesTheDetails()
        {
            var parts = Parts();
            parts.StoredWithNames = "NAMES";
            Assert.Equal("SUMMARY INVESTED STORED HINT", RunChatLine.Compose(true, true, parts));
            Assert.Equal("SUMMARY INVESTED NAMES HELD QUEST", RunChatLine.Compose(true, false, parts));
            Assert.Equal("NOTHING NAMES HELD QUEST", RunChatLine.Compose(false, true, parts));
        }

        [Fact]
        public void Aborted_KeepsTheWarningsInTheFailureMessage()
        {
            Assert.Equal("FAILED\nTRACE NOFLEET QUESTS", RunChatLine.Aborted("FAILED\nTRACE", "NOFLEET", "QUESTS"));
            Assert.Equal("FAILED QUESTS", RunChatLine.Aborted("FAILED", null, "QUESTS"));
            Assert.Equal("FAILED", RunChatLine.Aborted("FAILED", null, null));
        }

        [Fact]
        public void Warnings_JoinTheSameLine()
        {
            var parts = Parts();
            parts.Warnings.Add("NOFLEET");
            Assert.Equal("SUMMARY INVESTED STORED NOFLEET HINT", RunChatLine.Compose(true, true, parts));

            var only = new RunChatParts { NothingTraded = "NOTHING" };
            only.Warnings.Add("NOFLEET");
            Assert.Equal("NOFLEET", RunChatLine.Compose(false, true, only));
        }
    }
}
