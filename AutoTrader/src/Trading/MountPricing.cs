namespace AutoTrader.Trading
{
    /// <summary>
    /// Price discipline for riding mounts (T-0696): the speed target is a heuristic, so a mount is neither bought at
    /// a clearly overpriced ask nor sold far below what was paid while keeping it costs nothing. Engine-free.
    /// </summary>
    public static class MountPricing
    {
        /// <summary>A riding mount is bought at most at this share of the item's base value (Item.Value).</summary>
        public const int MaxBuyPercentOfValue = 125;

        /// <summary>A spare mount that costs nothing to keep is sold at least at this share of the average purchase price.</summary>
        public const int MinSellPercentOfPurchase = 90;

        /// <summary>The reason text of the buy skip; the logic keys the proof line on it.</summary>
        public const string BuySkipReason = "riding mount priced above the cap";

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
    }
}
