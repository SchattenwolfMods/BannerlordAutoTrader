using AutoTrader.Trading;

namespace AutoTrader.Warehouse
{
    /// <summary>
    /// What consignment and caravan loading may take out of the warehouse. The warehouse is the vanilla stash, which
    /// also holds what the player put there to keep, so the sale is limited to what a trade run would sell as well:
    /// <see cref="ItemFilter"/> (locks, quest goods, smithing materials, category settings) and, for gear,
    /// <see cref="SellGate"/>. The inputs of the player's own workshops in that town stay in addition. Mounts and pack
    /// animals are never taken, and nothing is while the quests cannot be read.
    /// Engine-free so it can be unit tested.
    /// </summary>
    public static class WarehouseSaleRules
    {
        public static bool MayLeave(in FilterItem item, in FilterSettings filter, in ItemView view, in SellSettings sell,
            bool isOwnWorkshopInput, bool questsUnreadable)
        {
            // Stored horses and pack animals are kept, e.g. war horses for troop upgrades. Unreadable quests fail closed:
            // these sales run unattended.
            if (questsUnreadable || view.IsHorse || isOwnWorkshopInput)
            {
                return false;
            }

            string ignored;
            if (ItemFilter.IsFiltered(in item, in filter, false, out ignored))
            {
                return false;
            }

            // The food reserve and the herd rules weigh what the party carries, so they do not apply to stored goods.
            if (!view.IsArmor && !view.IsWeapon)
            {
                return true;
            }

            // Only gear gets here, so the mount and animal budgets play no part.
            var budgets = new SellBudgets(0, 0, 0, 0, 0);
            return SellGate.Evaluate(in view, in sell, in budgets).Verdict != SellVerdict.Keep;
        }
    }
}
