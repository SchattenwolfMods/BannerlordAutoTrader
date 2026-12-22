using System.IO;
using System.Runtime.CompilerServices;
using AutoTrader.Diagnostics;
using AutoTrader.Trading;
using Xunit;

namespace SpeedTradingTests
{
    public class TownEntryGateTests
    {
        private const string Town = "town_a";

        private static TownEntryResult OpenMenu(TownEntryGate gate, bool allowed = true, bool enabled = true,
            string town = Town)
        {
            return gate.TradeMenuOpened(town, enabled, allowed);
        }

        [Fact]
        public void SwitchOff_EntryIsSkippedAndTheOptionStaysForTheWholeVisit()
        {
            var gate = new TownEntryGate();

            Assert.Equal(TownEntryResult.SkipOff, gate.Entered(Town, false));
            Assert.Equal(TownEntryResult.None, OpenMenu(gate, enabled: false));
            // Switched on during the visit: no run any more, so the manual option must not disappear.
            Assert.Equal(TownEntryResult.None, OpenMenu(gate));
            Assert.True(gate.RunRuledOut(Town));
            Assert.Equal(TownEntryResult.None, gate.Left());
        }

        [Fact]
        public void SwitchedOffWhilePending_DoesNotRun()
        {
            var gate = new TownEntryGate();
            gate.Entered(Town, true);

            Assert.Equal(TownEntryResult.SkipOff, OpenMenu(gate, enabled: false));
            Assert.Equal(TownEntryResult.None, OpenMenu(gate));
            Assert.True(gate.RunRuledOut(Town));
        }

        // A member of another lord's army gets neither an entry nor a left event.
        [Fact]
        public void TradeMenuWithoutEntryEvent_RunsOnce()
        {
            var gate = new TownEntryGate();

            Assert.Equal(TownEntryResult.Run, OpenMenu(gate));
            Assert.False(gate.RunRuledOut(Town));
            Assert.Equal(TownEntryResult.None, OpenMenu(gate));
            Assert.Equal(TownEntryResult.None, gate.Entered(Town, true));
        }

        [Fact]
        public void TradeMenuWithoutEntryEvent_SwitchOff_DoesNotRun()
        {
            var gate = new TownEntryGate();

            Assert.Equal(TownEntryResult.SkipOff, OpenMenu(gate, enabled: false));
            Assert.Equal(TownEntryResult.None, OpenMenu(gate));
            Assert.True(gate.RunRuledOut(Town));
        }

        [Theory]
        // where the party is after the army left, without a left event
        [InlineData(null)]
        [InlineData("town_b")]
        public void PartyNoLongerThere_EndsTheVisit(string partyTown)
        {
            var gate = new TownEntryGate();
            OpenMenu(gate);
            Assert.Equal(TownEntryResult.None, gate.PartyAt(Town, Town));

            // The encounter may still point at the town; the party's own position decides.
            Assert.Equal(TownEntryResult.None, gate.PartyAt(partyTown, Town));
            Assert.Null(gate.VisitTown);
            Assert.Equal(TownEntryResult.Run, OpenMenu(gate));
        }

        [Fact]
        public void PartyGoneBeforeAnyTradeMenu_IsReported()
        {
            var gate = new TownEntryGate();
            gate.Entered(Town, true);

            Assert.Equal(TownEntryResult.SkipNoTradeMenu, gate.PartyAt(null, null));
        }

        // A trade menu reached through the encounter alone, the party itself never inside.
        [Fact]
        public void EncounterOnlyVisit_LastsAsLongAsTheEncounter()
        {
            var gate = new TownEntryGate();
            OpenMenu(gate);

            gate.PartyAt(null, Town);
            Assert.Equal(TownEntryResult.None, OpenMenu(gate));

            gate.PartyAt(null, null);
            Assert.Equal(TownEntryResult.Run, OpenMenu(gate));
        }

        [Fact]
        public void RunsOncePerVisit_AndAgainAfterLeaving()
        {
            var gate = new TownEntryGate();

            Assert.Equal(TownEntryResult.Wait, gate.Entered(Town, true));
            Assert.Equal(TownEntryResult.Run, OpenMenu(gate));
            // Menu reopen, back from the trade screen or tavern, and a repeated entry event.
            Assert.Equal(TownEntryResult.None, OpenMenu(gate));
            Assert.Equal(TownEntryResult.None, gate.Entered(Town, true));
            Assert.Equal(TownEntryResult.None, OpenMenu(gate));

            Assert.Equal(TownEntryResult.None, gate.Left());
            Assert.Equal(TownEntryResult.Wait, gate.Entered(Town, true));
            Assert.Equal(TownEntryResult.Run, OpenMenu(gate));
        }

        [Fact]
        public void OptionNotAllowed_SkipsForTheWholeVisit()
        {
            var gate = new TownEntryGate();
            gate.Entered(Town, true);

            Assert.Equal(TownEntryResult.SkipNotAllowed, OpenMenu(gate, allowed: false));
            Assert.Equal(TownEntryResult.None, OpenMenu(gate));
            Assert.True(gate.RunRuledOut(Town));
        }

        [Fact]
        public void LeavingBeforeAnyTradeMenu_IsReported()
        {
            var gate = new TownEntryGate();
            gate.Entered(Town, true);

            Assert.Equal(TownEntryResult.SkipNoTradeMenu, gate.Left());
            Assert.Null(gate.VisitTown);
        }

        [Fact]
        public void LoadedInsideTown_NeverRunsForThatVisit()
        {
            var gate = new TownEntryGate();
            gate.AlreadyInside(Town);

            Assert.Equal(TownEntryResult.None, gate.Entered(Town, true));
            Assert.Equal(TownEntryResult.None, OpenMenu(gate));
            // No run can happen any more, so the manual option must stay.
            Assert.True(gate.RunRuledOut(Town));
            gate.PartyAt(Town, Town);
            Assert.Equal(TownEntryResult.None, OpenMenu(gate));
        }

        // A save made in an encounter-only visit: the party itself is not inside the town.
        [Fact]
        public void LoadedInEncounterOnlyVisit_LastsAsLongAsTheEncounter()
        {
            var gate = new TownEntryGate();
            gate.AlreadyInside(Town);

            gate.PartyAt(null, Town);
            Assert.Equal(TownEntryResult.None, OpenMenu(gate));

            gate.PartyAt(null, null);
            Assert.Equal(TownEntryResult.Run, OpenMenu(gate));
        }

        [Theory]
        // autoTradeOn, isTown, runRuledOut, shown
        [InlineData(false, true, false, true)]
        [InlineData(true, true, false, false)]
        [InlineData(true, true, true, true)]
        [InlineData(true, false, false, true)]
        public void MenuOption_IsHiddenWhereTheAutomaticRunReplacesIt(bool autoTradeOn, bool isTown, bool runRuledOut,
            bool shown)
        {
            Assert.Equal(shown, TownEntryGate.ShowMenuOption(autoTradeOn, isTown, runRuledOut));
        }

        // The behaviour itself needs the engine, so its wiring is checked in the source.
        [Fact]
        public void Behavior_DecidesAtEveryTradeMenuWithTheCurrentSetting()
        {
            string source = File.ReadAllText(Path.Combine(Path.GetDirectoryName(ThisFile()), "..", "..", "AutoTrader", "src",
                "AutoTraderBehavior.cs"));

            Assert.DoesNotContain("IsWaiting", source);
            Assert.Contains("_townEntry.TradeMenuOpened(settlement.StringId, TradesOnTownEntry(), allowed)", source);
            Assert.Contains("_townEntry.PartyAt(MobileParty.MainParty?.CurrentSettlement?.StringId", source);
            Assert.Contains("CampaignEvents.TickEvent.AddNonSerializedListener", source);
            Assert.Contains("Settlement.CurrentSettlement ?? MobileParty.MainParty?.CurrentSettlement", source);
        }

        private static string ThisFile([CallerFilePath] string path = null)
        {
            return path;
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
