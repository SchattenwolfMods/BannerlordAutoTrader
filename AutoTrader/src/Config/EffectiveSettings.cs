using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace AutoTrader.Config
{
    /// <summary>The values of the in-game menu (MCM). Choices are dropdown positions; the defaults are the menu's.</summary>
    public sealed class MenuValues
    {
        public bool TradeOnTownEntry { get; set; }
        public int GoodsMode { get; set; } = MergedModes.GoodsBuyAndSell;
        public int WeaponSellPolicy { get; set; } = 1;
        public int ArmorMode { get; set; } = MergedModes.ArmorSell;
        public int KeepWages { get; set; } = 3;
        public int KeepUncoveredDays { get; set; } = 7;
        public int KeepFoodDays { get; set; } = 14;
        public int HardwoodSupply { get; set; } = 3;
        public int MountManagement { get; set; } = 1;
        public int LivestockMode { get; set; } = MergedModes.LivestockSellSurplus;
        public int WarehouseMode { get; set; } = AutoTraderConfig.WarehouseDeposit;
    }

    /// <summary>
    /// The three menu choices that replace pairs of old settings. The constants are the dropdown positions.
    /// </summary>
    public sealed class MergedModes
    {
        public const int GoodsOff = 0;
        public const int GoodsSell = 1;
        public const int GoodsBuyAndSell = 2;

        public const int ArmorKeep = 0;
        public const int ArmorSell = 1;
        public const int ArmorBuyAndSell = 2;

        public const int LivestockUntouched = 0;
        public const int LivestockSellSurplus = 1;
        public const int LivestockKeepHerd = 2;
        public const int LivestockSellAll = 3;

        public int GoodsMode { get; set; }
        public int ArmorMode { get; set; }
        public int LivestockMode { get; set; }

        // Settings of the old menu that no longer exist and changed how the trader prices.
        private static readonly string[] Removed = { "PricingMode", "BuyThreshold", "SellThreshold", "OnlyKnownPrices" };

        /// <summary>
        /// True: the menu file is still the one from before the update, so its pairs have to become one choice each.
        /// The loader may take the file values over again (both new files deleted), but by then the menu file holds
        /// the merged choices, and merging the old pairs once more would overwrite them.
        /// </summary>
        public static bool IsOldMenuFile(string path)
        {
            try
            {
                return File.Exists(path) && IsOldShape(JObject.Parse(File.ReadAllText(path)));
            }
            catch (Exception)
            {
                // An unreadable menu file is not merged; the loader reports it.
                return false;
            }
        }

        /// <summary>
        /// The old values to merge into the menu, or null. A repeated takeover delivers them again, but only an old
        /// menu file may still be changed (see <see cref="IsOldMenuFile"/>).
        /// </summary>
        /// <summary>Menu values as they were before the merged choices.</summary>
        public static bool IsOldShape(JObject menu)
        {
            return menu["GoodsMode"] == null;
        }

        public static JObject ValuesToMerge(bool menuFileIsOld, bool resumedTakeover, bool written, JObject takeover)
        {
            if (takeover == null)
                return null;
            // A resumed takeover reads the copy, while MCM may have written the menu file anew in the meantime. Its
            // old values count only once the new file is written, or every failed start would undo later menu changes.
            return menuFileIsOld || (written && resumedTakeover && IsOldShape(takeover)) ? takeover : null;
        }

        /// <summary>One log line for each old setting that is dropped.</summary>
        public static string[] DescribeRemoved(JObject old)
        {
            return Removed.Where(name => old[name] != null)
                .Select(name => "config: the old setting " + name + "=" + old[name].ToString(Formatting.None) + " no longer exists")
                .ToArray();
        }

        /// <summary>The choices that behave like the old menu file; a missing value counts as its old default.</summary>
        public static MergedModes FromOld(JObject old)
        {
            bool buyGoods = Flag(old, "BuyGoods", true);
            bool sellGoods = Flag(old, "SellGoods", true);
            bool buyArmor = Flag(old, "BuyArmor", false);
            bool sellArmor = Flag(old, "SellArmor", true);
            bool buyLivestock = Flag(old, "BuyLivestock", false);
            JToken policy = old["LivestockPolicy"];
            // The old dropdown: keep, sell surplus, sell all.
            int livestock = policy != null && policy.Type == JTokenType.Integer ? (int)policy : 1;

            return new MergedModes
            {
                GoodsMode = buyGoods ? GoodsBuyAndSell : sellGoods ? GoodsSell : GoodsOff,
                // Old buying of armor needed selling it.
                ArmorMode = !sellArmor ? ArmorKeep : buyArmor ? ArmorBuyAndSell : ArmorSell,
                LivestockMode = livestock == 2 ? LivestockSellAll
                    : buyLivestock ? LivestockKeepHerd
                    : livestock == 0 ? LivestockUntouched
                    : LivestockSellSurplus
            };
        }

        private static bool Flag(JObject old, string name, bool defaultValue)
        {
            JToken token = old[name];
            return token != null && token.Type == JTokenType.Boolean ? (bool)token : defaultValue;
        }
    }

    public static class EffectiveSettings
    {
        /// <summary>
        /// Writes the menu and file values into the <see cref="AutoTraderConfig"/> the trading logic reads.
        /// With a broken file nothing is sold or bought for resale, as a default may be looser than the player's value.
        /// Food is still restocked.
        /// </summary>
        public static void Apply(MenuValues menu, AutoTraderTuning file, bool fileBroken)
        {
            ApplyPricing(menu, file);
            ApplyGoods(menu, file);
            ApplySupplies(menu, file);
            ApplyAnimals(menu, file);

            AutoTraderConfig.WarehouseModeValue = menu.WarehouseMode;
            AutoTraderConfig.ConsignmentSharePercentValue = file.ConsignmentShare;
            AutoTraderConfig.ConsignmentMinPriceValue = file.ConsignmentMinPrice;
            AutoTraderConfig.CaravanCommissionPercentValue = file.CaravanCommission;

            AutoTraderConfig.DebugMode = file.DebugMode;
            AutoTraderConfig.ProofLog = file.ProofLog;
            AutoTraderConfig.ShowTradeReport = file.OpenTradeReportAfterRun;

            if (fileBroken)
                PauseTrading();
        }

        private static void ApplyPricing(MenuValues menu, AutoTraderTuning file)
        {
            AutoTraderConfig.ProfitTakingPercentValue = file.ProfitTakingPercent;
            AutoTraderConfig.MinResaleProfitGoldValue = file.MinResaleProfitGold;
            AutoTraderConfig.MinResaleProfitPercentValue = file.MinResaleProfitPercent;
            AutoTraderConfig.UseWeightedValue = file.ScanMode == 1;
            AutoTraderConfig.SearchRadiusValue = file.SearchRadius;
            AutoTraderConfig.NoLossSalesValue = file.NoLossSales;
            AutoTraderConfig.LossFloorMarginPercentValue = file.LossFloorMarginPercent;
            AutoTraderConfig.TransportPercentPer100DistanceValue = file.TransportPercentPer100Distance;
            AutoTraderConfig.SellHeldGoodsWhenShortValue = file.SellHeldGoodsWhenShort;

            AutoTraderConfig.KeepWagesValue = menu.KeepWages;
            AutoTraderConfig.KeepUncoveredDaysValue = menu.KeepUncoveredDays;
            AutoTraderConfig.UseInventorySpaceValue = file.MaxTotalCapacity;
            AutoTraderConfig.MaxCapacityValue = file.MaxSharePerGood;
            AutoTraderConfig.UseMaxFleetCapacityValue = file.CargoBasis == 1;
            AutoTraderConfig.TradeBufferPercentValue = file.TradeBufferPercent;
        }

        private static void ApplyGoods(MenuValues menu, AutoTraderTuning file)
        {
            AutoTraderConfig.BuyGoodsValue = menu.GoodsMode == MergedModes.GoodsBuyAndSell;
            AutoTraderConfig.SellGoodsValue = menu.GoodsMode != MergedModes.GoodsOff;
            // The weapon choice owns both the sell gate and the protection of crafted weapons.
            AutoTraderConfig.SellWeaponsValue = menu.WeaponSellPolicy != 0;
            AutoTraderConfig.KeepSmeltingValue = menu.WeaponSellPolicy == 1;
            // "Buy for resale" needs the matching sale: with selling off the gear would only pile up.
            AutoTraderConfig.BuyWeaponsValue = file.BuyWeapons && menu.WeaponSellPolicy != 0;
            AutoTraderConfig.BuyArmorValue = menu.ArmorMode == MergedModes.ArmorBuyAndSell;
            AutoTraderConfig.SellArmorValue = menu.ArmorMode != MergedModes.ArmorKeep;
            AutoTraderConfig.WeaponsArmorTierValue = file.SellUpToTier;
            AutoTraderConfig.MatchEquipmentToHeroesValue = file.MatchEquipmentToHeroes;
            AutoTraderConfig.ProtectQuestGoodsValue = file.ProtectQuestGoods;
        }

        private static void ApplySupplies(MenuValues menu, AutoTraderTuning file)
        {
            AutoTraderConfig.BuyConsumablesValue = file.BuyConsumables;
            AutoTraderConfig.BuyForResaleValue = true;
            AutoTraderConfig.SellConsumablesValue = file.SellConsumables;
            AutoTraderConfig.ResupplyValue = file.Resupply;
            AutoTraderConfig.KeepFoodDaysValue = menu.KeepFoodDays;
            AutoTraderConfig.KeepGrainDaysValue = file.KeepGrainDays;
            AutoTraderConfig.KeepGrainsMaxValue = file.KeepGrainsMax;
            AutoTraderConfig.KeepConsumablesMaxValue = file.KeepConsumablesMax;

            // One hardwood target, two possible acquisition routes.
            AutoTraderConfig.ResupplyHardwoodValue = menu.HardwoodSupply == 1 || menu.HardwoodSupply == 3;
            AutoTraderConfig.BuySmeltablesForHardwoodValue = menu.HardwoodSupply == 2 || menu.HardwoodSupply == 3;
            AutoTraderConfig.SmeltHardwoodTargetValue = file.HardwoodTarget;
            AutoTraderConfig.HardwoodPerMaterialPercentValue = file.HardwoodPerMaterial;
            AutoTraderConfig.HardwoodTargetMaxValue = file.HardwoodTargetMax;
            AutoTraderConfig.SellSmithingValue = file.SellSmithing;
        }

        private static void ApplyAnimals(MenuValues menu, AutoTraderTuning file)
        {
            AutoTraderConfig.SpeedAwareMountsValue = menu.MountManagement == 1;
            AutoTraderConfig.ReserveUpgradeMountsValue = file.ReserveUpgradeMounts;
            AutoTraderConfig.KeepMountsAboveValueValue = file.KeepMountsAboveValue;
            AutoTraderConfig.SellNobleMountsValue = file.SellNobleMounts;
            AutoTraderConfig.SellHorsesValue = file.SellHorses;
            AutoTraderConfig.BuyHorsesValue = file.BuyPackAnimals;
            AutoTraderConfig.ProtectPackAnimalsValue = file.PackAnimalPolicy == 0;
            AutoTraderConfig.ManagePackAnimalHerdValue = file.PackAnimalPolicy == 1;

            int livestock = menu.LivestockMode;
            AutoTraderConfig.BuyLivestockValue = livestock == MergedModes.LivestockKeepHerd;
            AutoTraderConfig.SellLivestockValue = livestock != MergedModes.LivestockUntouched;
            AutoTraderConfig.ManageLivestockHerdValue = livestock == MergedModes.LivestockSellSurplus
                || livestock == MergedModes.LivestockKeepHerd;
            AutoTraderConfig.JunkCattleValue = livestock == MergedModes.LivestockSellAll;
            AutoTraderConfig.KeepLivestockReserveValue = file.KeepLivestockReserve;
            AutoTraderConfig.TradeLivestockValue = file.TradeLivestock;
            AutoTraderConfig.LivestockMinMarginPercentValue = file.LivestockMinMargin;
        }

        private static void PauseTrading()
        {
            // Buying for resale would turn gold into cargo that this session cannot sell again.
            AutoTraderConfig.BuyGoodsValue = false;
            AutoTraderConfig.BuyLivestockValue = false;
            AutoTraderConfig.TradeLivestockValue = false;
            AutoTraderConfig.BuyHorsesValue = false;
            // Food is still bought for the stocks, but no unit of it to sell it again.
            AutoTraderConfig.BuyForResaleValue = false;
            AutoTraderConfig.SellGoodsValue = false;
            AutoTraderConfig.SellWeaponsValue = false;
            AutoTraderConfig.BuyWeaponsValue = false;
            AutoTraderConfig.SellArmorValue = false;
            AutoTraderConfig.BuyArmorValue = false;
            AutoTraderConfig.SellConsumablesValue = false;
            AutoTraderConfig.SellLivestockValue = false;
            AutoTraderConfig.ManageLivestockHerdValue = false;
            AutoTraderConfig.JunkCattleValue = false;
            AutoTraderConfig.SellSmithingValue = false;
            AutoTraderConfig.SellHorsesValue = false;
            AutoTraderConfig.SellNobleMountsValue = false;
            AutoTraderConfig.SpeedAwareMountsValue = false;
            AutoTraderConfig.ManagePackAnimalHerdValue = false;
            AutoTraderConfig.SellHeldGoodsWhenShortValue = false;
            // Storing in the town stash can be taken back; selling from it cannot.
            if (AutoTraderConfig.WarehouseModeValue > AutoTraderConfig.WarehouseDeposit)
                AutoTraderConfig.WarehouseModeValue = AutoTraderConfig.WarehouseDeposit;
        }
    }
}
