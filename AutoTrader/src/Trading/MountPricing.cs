namespace AutoTrader.Trading
{
    /// <summary>
    /// Price discipline for riding mounts (T-0696): the speed target is a heuristic, so a mount is neither bought at
    /// a clearly overpriced ask nor sold far below what was paid while keeping it costs nothing. Engine-free.
    /// Both rules run in SHADOW mode: they change no trade decision, the logic only logs what they would have done.
    /// </summary>
    public static class MountPricing
    {
        /// <summary>
        /// A riding mount is bought at most at this share of the item's base value (Item.Value, without modifier; the game
        /// prices with the modifier, so a modified horse can exceed the cap on quality alone).
        /// </summary>
        public const int MaxBuyPercentOfValue = 125;

        /// <summary>A spare mount that costs nothing to keep is sold at least at this share of the average purchase price.</summary>
        public const int MinSellPercentOfPurchase = 90;

        /// <summary>The highest price a riding mount is bought at; 0 when the base value is unknown.</summary>
        public static int BuyCap(int baseValue)
        {
            return baseValue <= 0 ? 0 : (int)((long)baseValue * MaxBuyPercentOfValue / 100);
        }

        /// <summary>True when the ask is within the cap, or the base value is unknown (then nothing is checked).</summary>
        public static bool BuyPriceAcceptable(int price, int baseValue)
        {
            return baseValue <= 0 || (long)price * 100 <= (long)baseValue * MaxBuyPercentOfValue;
        }

        /// <summary>
        /// True when a spare mount must stay: a purchase price is known, the price here is below
        /// <see cref="MinSellPercentOfPurchase"/> % of it, and no unit has to leave to bring the herd back
        /// under the party size (<paramref name="forcedSales"/> is used up).
        /// </summary>
        public static bool KeepForPrice(int price, int averagePurchase, int forcedSales)
        {
            return averagePurchase > 0 && forcedSales <= 0
                && (long)price * 100 < (long)averagePurchase * MinSellPercentOfPurchase;
        }

        /// <summary>Shadow buy cap: the gate says Buy for a riding mount, but the ask is above the cap.</summary>
        public static bool WouldSkipBuy(in BuyDecision decision, in ItemView item)
        {
            return decision.Verdict == BuyVerdict.Buy && decision.Code == Report.ReportReason.RidingMountForSpeed
                && !BuyPriceAcceptable(item.Price, item.BaseValue);
        }

        /// <summary>Shadow sell hold: the gate says Sell for a spare mount, but the price is far below the purchase.</summary>
        public static bool WouldHoldSale(in SellDecision decision, in ItemView item, int forcedSales)
        {
            return decision.Verdict == SellVerdict.Sell
                && (decision.Budget == SellBudget.RegularMount || decision.Budget == SellBudget.WarMount
                    || decision.Budget == SellBudget.NobleMount)
                && KeepForPrice(item.Price, item.AveragePurchase, forcedSales);
        }
    }
}
