using AutoTrader.Trading;

namespace AutoTrader.Warehouse
{
    /// <summary>
    /// What consignment and caravan loading may take out of the warehouse. The warehouse is the vanilla stash, which
    /// also holds what the player put there to keep, so the sale is limited to what a trade run would sell as well:
    /// <see cref="ItemFilter"/> (locks, quest goods, smithing materials, category settings) and, for gear and mounts,
    /// <see cref="SellGate"/>. The inputs of the player's own workshops in that town stay in addition.
    /// Engine-free so it can be unit tested.
    /// </summary>
    public static class WarehouseSaleRules
    {
        public static bool MayLeave(in FilterItem item, in FilterSettings filter, in ItemView view, in SellSettings sell,
            bool sellNobleMounts, bool isOwnWorkshopInput)
        {
            if (isOwnWorkshopInput)
            {
                return false;
            }

            string ignored;
            if (ItemFilter.IsFiltered(in item, in filter, false, out ignored))
            {
                return false;
            }

            // The food reserve and the herd rules weigh what the party carries, so they do not apply to stored goods.
            if (!view.IsArmor && !view.IsWeapon && !view.IsHorse)
            {
                return true;
            }

            // A stored mount is not part of the party's mount plan: only the rules about the animal itself hold.
            var budgets = new SellBudgets(int.MaxValue, int.MaxValue, sellNobleMounts ? int.MaxValue : 0, int.MaxValue, 0);
            return SellGate.Evaluate(in view, in sell, in budgets).Verdict != SellVerdict.Keep;
        }
    }
}
