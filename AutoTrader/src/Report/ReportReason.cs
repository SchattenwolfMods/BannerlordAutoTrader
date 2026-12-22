namespace AutoTrader.Report
{
    /// <summary>What the trader did with an item in one run.</summary>
    public enum ReportAction
    {
        Bought,
        Sold,

        /// <summary>Considered for sale and held back by a rule.</summary>
        Kept,

        /// <summary>Moved into the town's warehouse.</summary>
        Stored
    }

    /// <summary>
    /// Why the trader acted, as a code next to the English log reasons of the gates. The codes are
    /// stored by name (see <see cref="TradeReportSerializer"/>), so the order may change; names may not.
    /// </summary>
    public enum ReportReason
    {
        /// <summary>No reason worth reporting (no rule applied, or a buy-side decline).</summary>
        None,

        // Bought
        ResaleProfit,

        /// <summary>The pre-grain food reserve buy; no longer produced, kept so stored reports still read.</summary>
        FoodReserveRestock,

        /// <summary>Grain bought up to the grain reserve (Trading.FoodReserve).</summary>
        GrainReserve,

        /// <summary>Other food bought for the reserve because the market sold no grain.</summary>
        FoodStopgap,
        RidingMountForSpeed,
        PackAnimalForCargo,
        LivestockForHerd,

        /// <summary>Livestock bought to sell at a nearby town for profit (Trading.LivestockTrade).</summary>
        LivestockForTrade,
        HardwoodForSmithing,

        // Sold
        ProfitTargetReached,
        BetterPriceHere,
        HerdSurplus,
        SpareMount,
        GearWithinTierLimit,
        FoodAboveStackLimit,
        LivestockAsJunk,

        /// <summary>Held goods sold because the gold was below the cash floor (Trading.CashFloor).</summary>
        SoldToCoverWages,

        // Kept, reported (rule-based holds, D5 a; A1: smithing reserves too)
        BetterMarketNearby,
        BelowPurchasePrice,
        QuestGoods,
        FoodReserve,
        NeededForUpgradesOrSpeed,
        NeededForCargo,
        NeededForHerd,
        Locked,
        PlayerCrafted,

        SmeltFodder,
        HardwoodReserve,

        // Kept, not reported: switched off or tuned by a setting, or a plain market outcome
        CategoryNotTraded,
        GearAboveTierLimit,
        PackAnimalsProtected,
        MountTooValuable,
        PriceTooLow,
        OutOfStock,
        AlreadyTraded,

        // Stored
        MerchantOutOfGold,
        OverCargoQuota
    }

    /// <summary>Which reasons make an item show up as "Kept" in the report.</summary>
    public static class ReportReasons
    {
        /// <summary>True when a price decided the line, so the price source matters to the player.</summary>
        public static bool IsPriceBased(ReportReason reason)
        {
            switch (reason)
            {
                case ReportReason.ResaleProfit:
                case ReportReason.LivestockForTrade:
                case ReportReason.LivestockForHerd:
                case ReportReason.ProfitTargetReached:
                case ReportReason.BetterPriceHere:
                case ReportReason.BetterMarketNearby:
                case ReportReason.BelowPurchasePrice:
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>
        /// True for holds by a rule the player wants to see (D5 a). Items the player excluded by a
        /// setting, and market outcomes such as a poor price, would only flood the list.
        /// </summary>
        public static bool IsReportedKeep(ReportReason reason)
        {
            switch (reason)
            {
                case ReportReason.BetterMarketNearby:
                case ReportReason.BelowPurchasePrice:
                case ReportReason.QuestGoods:
                case ReportReason.FoodReserve:
                case ReportReason.NeededForUpgradesOrSpeed:
                case ReportReason.NeededForCargo:
                case ReportReason.NeededForHerd:
                case ReportReason.Locked:
                case ReportReason.PlayerCrafted:
                case ReportReason.SmeltFodder:
                case ReportReason.HardwoodReserve:
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>
        /// A purchase that stays with the party as equipment (riding mounts, pack animals, herd livestock): shown as an
        /// investment, not as part of the trade result (T-0626).
        /// </summary>
        public static bool IsInvestment(ReportReason reason)
        {
            return reason == ReportReason.RidingMountForSpeed
                || reason == ReportReason.PackAnimalForCargo
                || reason == ReportReason.LivestockForHerd;
        }
    }
}
