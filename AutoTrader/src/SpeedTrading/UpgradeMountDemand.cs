using System;
using System.Collections.Generic;

namespace AutoTrader.SpeedTrading
{
    /// <summary>
    /// How many mounts of one category the pending troop upgrades consume. The game names that category on the
    /// troop upgraded to, so the upgrade targets are asked, not the troop in the roster.
    /// </summary>
    public static class UpgradeMountDemand
    {
        /// <summary>A troop counts once, even when several of its targets need the mount.</summary>
        public static int Count<TTroop>(IEnumerable<(TTroop Troop, int Number)> stacks,
            Func<TTroop, IEnumerable<TTroop>> upgradeTargets, Func<TTroop, bool> needsMount)
        {
            int count = 0;
            foreach ((TTroop troop, int number) in stacks)
            {
                foreach (TTroop target in upgradeTargets(troop))
                {
                    if (needsMount(target))
                    {
                        count += number;
                        break;
                    }
                }
            }
            return count;
        }
    }
}
