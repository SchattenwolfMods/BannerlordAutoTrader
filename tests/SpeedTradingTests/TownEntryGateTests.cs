using AutoTrader.Diagnostics;
using AutoTrader.Trading;
using Xunit;

namespace SpeedTradingTests
{
    public class TownEntryGateTests
    {
        private const string Town = "town_a";

        [Fact]
        public void SwitchOff_EntryIsSkippedAndNoMenuRuns()
        {
            var gate = new TownEntryGate();

            Assert.Equal(TownEntryResult.SkipOff, gate.Entered(Town, false));
            Assert.False(gate.IsWaiting);
            Assert.Equal(TownEntryResult.None, gate.TradeMenuOpened(Town, true));
            Assert.Equal(TownEntryResult.None, gate.Left());
        }

        [Fact]
        public void RunsOncePerVisit_AndAgainAfterLeaving()
        {
            var gate = new TownEntryGate();

            Assert.Equal(TownEntryResult.Wait, gate.Entered(Town, true));
            Assert.Equal(TownEntryResult.Run, gate.TradeMenuOpened(Town, true));
            // Menu reopen, back from the trade screen or tavern, and a repeated entry event.
            Assert.Equal(TownEntryResult.None, gate.TradeMenuOpened(Town, true));
            Assert.Equal(TownEntryResult.None, gate.Entered(Town, true));
            Assert.Equal(TownEntryResult.None, gate.TradeMenuOpened(Town, true));

            Assert.Equal(TownEntryResult.None, gate.Left());
            Assert.Equal(TownEntryResult.Wait, gate.Entered(Town, true));
            Assert.Equal(TownEntryResult.Run, gate.TradeMenuOpened(Town, true));
        }

        [Fact]
        public void OptionNotAllowed_SkipsForTheWholeVisit()
        {
            var gate = new TownEntryGate();
            gate.Entered(Town, true);

            Assert.Equal(TownEntryResult.SkipNotAllowed, gate.TradeMenuOpened(Town, false));
            Assert.Equal(TownEntryResult.None, gate.TradeMenuOpened(Town, true));
        }

        [Fact]
        public void LeavingBeforeAnyTradeMenu_IsReported()
        {
            var gate = new TownEntryGate();
            gate.Entered(Town, true);

            Assert.Equal(TownEntryResult.SkipNoTradeMenu, gate.Left());
            Assert.False(gate.IsWaiting);
        }

        [Fact]
        public void MenuOfAnotherSettlement_DoesNotRun()
        {
            var gate = new TownEntryGate();
            gate.Entered(Town, true);

            Assert.Equal(TownEntryResult.None, gate.TradeMenuOpened("town_b", true));
            Assert.True(gate.IsWaiting);
        }

        [Fact]
        public void LoadedInsideTown_NeverRunsForThatVisit()
        {
            var gate = new TownEntryGate();
            gate.AlreadyInside(Town);

            Assert.Equal(TownEntryResult.None, gate.Entered(Town, true));
            Assert.Equal(TownEntryResult.None, gate.TradeMenuOpened(Town, true));
            Assert.False(gate.SawEntry(Town));
        }

        [Fact]
        public void SawEntry_OnlyForTheEnteredTownUntilLeaving()
        {
            var gate = new TownEntryGate();
            Assert.False(gate.SawEntry(Town));

            gate.Entered(Town, false);
            Assert.True(gate.SawEntry(Town));
            Assert.False(gate.SawEntry("town_b"));

            gate.Left();
            Assert.False(gate.SawEntry(Town));
        }

        [Theory]
        // autoTradeOn, isTown, isVirtualPort, entrySeen, shown
        [InlineData(false, true, false, true, true)]
        [InlineData(false, true, true, true, true)]
        [InlineData(true, true, false, true, false)]
        [InlineData(true, true, false, false, false)]
        [InlineData(true, true, true, true, false)]
        [InlineData(true, true, true, false, true)]
        [InlineData(true, false, false, false, true)]
        public void MenuOption_IsHiddenWhereTheAutomaticRunReplacesIt(bool autoTradeOn, bool isTown, bool isVirtualPort,
            bool entrySeen, bool shown)
        {
            Assert.Equal(shown, TownEntryGate.ShowMenuOption(autoTradeOn, isTown, isVirtualPort, entrySeen));
        }

        [Theory]
        [InlineData(null, "[auto] town=Epicrotea ran")]
        [InlineData("Off", "[auto] town=Epicrotea skipped reason=Off")]
        public void ProofLine_StatesRunOrReason(string skipReason, string expected)
        {
            Assert.Equal(expected, ProofLines.AutoTrade("Epicrotea", skipReason));
        }
    }
}
