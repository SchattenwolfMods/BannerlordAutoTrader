using System.Collections.Generic;
using AutoTrader.SpeedTrading;
using Xunit;

namespace SpeedTradingTests
{
    /// <summary>
    /// The mount an upgrade consumes is named by the troop upgraded to, not by the troop that is upgraded
    /// (vanilla DoesPartyHaveRequiredItemsForUpgrade reads the upgrade target).
    /// </summary>
    public class UpgradeMountDemandTests
    {
        private static readonly Dictionary<string, string[]> Targets = new Dictionary<string, string[]>
        {
            { "tribal horseman", new[] { "horse archer" } },
            { "mounted recruit", new[] { "footman" } },
            { "squire", new[] { "knight", "banner knight" } },
            { "footman", new string[0] }
        };

        private static readonly HashSet<string> NeedsWarHorse = new HashSet<string>
        {
            "horse archer", "mounted recruit", "knight", "banner knight"
        };

        private static int Demand(params (string Troop, int Number)[] stacks)
        {
            return UpgradeMountDemand.Count(stacks, troop => Targets[troop], NeedsWarHorse.Contains);
        }

        [Fact]
        public void CountsTroopsWhoseUpgradeTargetNeedsTheMount()
        {
            Assert.Equal(7, Demand(("tribal horseman", 7)));
        }

        [Fact]
        public void IgnoresWhatTheTroopItselfRequired()
        {
            Assert.Equal(0, Demand(("mounted recruit", 5), ("footman", 9)));
        }

        [Fact]
        public void CountsATroopOnce_WhenSeveralTargetsNeedTheMount()
        {
            Assert.Equal(4, Demand(("squire", 4)));
        }
    }
}
