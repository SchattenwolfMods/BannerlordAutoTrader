using AutoTrader.Report;
using Xunit;

namespace SpeedTradingTests
{
    /// <summary>T-0631: one run gives at most one chat line.</summary>
    public class RunChatLineTests
    {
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
