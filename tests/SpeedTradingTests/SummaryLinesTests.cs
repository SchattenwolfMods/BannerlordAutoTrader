using AutoTraderSpeed.Scenarios;
using Xunit;

namespace SpeedTradingTests
{
    public class SummaryLinesTests
    {
        private const string Text = "AutoTrader: sold 60, bought 0 items, net +4,415 gold. Details: Trade report button in the trade screen.";
        private const string Proof = "[chat] " + Text;

        [Theory]
        [InlineData(Proof + "\r\n" + Text + "\r\n")] // proof log and Debug logging on
        [InlineData(Proof + "\r\n")]                 // proof log on
        [InlineData(Text + "\r\n")]                  // proof log off (public build)
        public void OneRunCountsOnce(string log)
        {
            var match = Assert.Single(SummaryLines.Matches(log));
            Assert.Equal("60", match.Groups[1].Value);
            Assert.Equal("+4,415", match.Groups[3].Value);
        }

        [Theory]
        [InlineData(Proof + "\n" + Text + "\n" + Proof + "\n" + Text)]
        [InlineData(Proof + "\n" + Proof)]
        [InlineData(Text + "\n" + Text)]
        public void TwoRunsCountTwice(string log)
        {
            Assert.Equal(2, SummaryLines.Matches(log).Count);
        }
    }
}
