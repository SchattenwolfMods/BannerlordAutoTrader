using System;
using System.Collections.Generic;
using System.Reflection;
using AutoTrader.Diagnostics;
using AutoTrader.Report;
using AutoTrader.Trading;

namespace AutoTrader.Config
{
    /// <summary>
    /// The expert values of AutoTraderSpeed.json (<see cref="UserConfigFile"/>). The property names are the keys of
    /// the file and the names these settings had in the game menu; a choice is the position of its word.
    /// The defaults here are the only ones.
    /// </summary>
    public sealed class AutoTraderTuning
    {
        /// <summary>What this session read from the file; the defaults until it is loaded.</summary>
        public static AutoTraderTuning Current { get; set; } = new AutoTraderTuning();

        // Pricing.
        public int ScanMode { get; set; }
        public int SearchRadius { get; set; } = 300;
        public bool NoLossSales { get; set; } = true;
        public int LossFloorMarginPercent { get; set; }
        public int TransportPercentPer100Distance { get; set; } = 5;
        public int ProfitTakingPercent { get; set; } = 125;
        public int MinResaleProfitGold { get; set; } = MinResaleProfit.DefaultMinGold;
        public int MinResaleProfitPercent { get; set; } = MinResaleProfit.DefaultMinPercent;
        public bool SellHeldGoodsWhenShort { get; set; } = true;

        // Budget and capacity.
        public int MaxTotalCapacity { get; set; } = 90;
        public int MaxSharePerGood { get; set; } = 15;
        public int CargoBasis { get; set; }
        public int TradeBufferPercent { get; set; } = 10;

        // Equipment.
        public bool BuyWeapons { get; set; }
        public bool MatchEquipmentToHeroes { get; set; } = true;
        public int SellUpToTier { get; set; } = 2;
        public bool ProtectQuestGoods { get; set; } = true;

        // Supplies.
        public bool BuyConsumables { get; set; } = true;
        public bool SellConsumables { get; set; } = true;
        public bool Resupply { get; set; } = true;
        public int KeepGrainDays { get; set; } = 5;
        public int KeepGrainsMax { get; set; } = 100;
        public int KeepConsumablesMax { get; set; } = 20;
        public int HardwoodTarget { get; set; } = 100;
        public int HardwoodPerMaterial { get; set; } = 50;
        public int HardwoodTargetMax { get; set; } = 2000;
        public bool SellSmithing { get; set; }

        // Animals.
        public bool ReserveUpgradeMounts { get; set; } = true;
        public int KeepMountsAboveValue { get; set; } = 2000;
        public bool SellNobleMounts { get; set; }
        public bool SellHorses { get; set; }
        public bool BuyPackAnimals { get; set; } = true;
        public int PackAnimalPolicy { get; set; } = 1;
        public int KeepLivestockReserve { get; set; } = 5;
        public bool TradeLivestock { get; set; } = true;
        public int LivestockMinMargin { get; set; } = 10;

        // Warehouse.
        public int ConsignmentShare { get; set; } = 25;
        public int ConsignmentMinPrice { get; set; }
        public int CaravanCommission { get; set; } = 15;

        // Log and report.
        public bool DebugMode { get; set; }
        public bool ProofLog { get; set; } = BuildDefaults.ProofLog;
        public bool OpenTradeReportAfterRun { get; set; }

        /// <summary>The keys of the file.</summary>
        /// <param name="text">Turns "{=id}English" into the game's language; only called when the file is written.</param>
        public static List<UserConfigKey> Keys(Func<string, string> text)
        {
            var d = new AutoTraderTuning();
            Func<string, string, Func<string>> about = (name, hint) =>
                () => hint == null ? text(name) : text(name) + "\n" + text(hint);

            return new List<UserConfigKey>
            {
                UserConfigKey.Choice(nameof(ScanMode), "nearbyTowns", new[] { "nearbyTowns", "allTownsWeighted" }, about(
                    "{=AutoTrader_Mcm_ScanMode_Name}Price scan",
                    "{=AutoTrader_Mcm_ScanMode_Hint}Which settlements are compared for prices. 'allTownsWeighted' ignores SearchRadius.")),
                UserConfigKey.Int(nameof(SearchRadius), d.SearchRadius, 0, 999, about(
                    "{=AutoTrader_Mcm_SearchRadius_Name}Search radius",
                    "{=AutoTrader_Mcm_SearchRadius_Hint}Only used when ScanMode is 'nearbyTowns'.")),
                UserConfigKey.Bool(nameof(NoLossSales), d.NoLossSales, about(
                    "{=AutoTrader_Mcm_NoLossSales_Name}Never sell below purchase price",
                    "{=AutoTrader_Mcm_NoLossSales_Hint}Holds back a good that would fetch less than you paid while a town within the search radius pays at least your price after transport costs. Other goods sell as usual. SellHeldGoodsWhenShort can override this.")),
                UserConfigKey.Int(nameof(LossFloorMarginPercent), d.LossFloorMarginPercent, 0, 100, about(
                    "{=AutoTrader_Mcm_LossFloorMarginPercent_Name}Margin over purchase price (%)",
                    "{=AutoTrader_Mcm_LossFloorMarginPercent_Hint}Only used with NoLossSales: a good is sold here without checking other towns once the price is this many percent above what you paid.")),
                UserConfigKey.Int(nameof(TransportPercentPer100Distance), d.TransportPercentPer100Distance, 0, 50, about(
                    "{=AutoTrader_Mcm_TransportPercentPer100Distance_Name}Transport cost (% per 100 distance)",
                    "{=AutoTrader_Mcm_TransportPercentPer100Distance_Hint}Only used with NoLossSales: a faraway town's price is cut by this percent per 100 map distance when deciding whether waiting pays off.")),
                UserConfigKey.Int(nameof(ProfitTakingPercent), d.ProfitTakingPercent, 101, 200, about(
                    "{=AutoTrader_Mcm_ProfitTakingPercent_Name}Take profit at (% of purchase price)",
                    "{=AutoTrader_Mcm_ProfitTakingPercent_Hint}A good you bought is sold once a town pays this percent of what it cost. 125 means 25 % profit; lower values take smaller profits sooner.")),
                UserConfigKey.Int(nameof(MinResaleProfitGold), d.MinResaleProfitGold, 0, 1000, about(
                    "{=AutoTrader_Mcm_MinResaleProfitGold_Name}Minimum resale profit (gold)",
                    "{=AutoTrader_Mcm_MinResaleProfitGold_Hint}A stack is only bought for resale if it should earn at least this much in total (price gap times the units that fit). Together with the percent setting the larger floor counts; 0 and 0 turn the rule off.")),
                UserConfigKey.Int(nameof(MinResaleProfitPercent), d.MinResaleProfitPercent, 0, 10, about(
                    "{=AutoTrader_Mcm_MinResaleProfitPercent_Name}Minimum resale profit (% of gold)",
                    "{=AutoTrader_Mcm_MinResaleProfitPercent_Hint}The same floor as a share of your available gold, so a rich party skips small deals. Off (0) by default; the larger of the two floors counts, and 0 and 0 turn the rule off.")),
                UserConfigKey.Bool(nameof(SellHeldGoodsWhenShort), d.SellHeldGoodsWhenShort, about(
                    "{=AutoTrader_Mcm_SellHeldGoodsWhenShort_Name}Sell held goods when cash is short",
                    "{=AutoTrader_Mcm_SellHeldGoodsWhenShort_Hint}If gold is still below the cash floor (your clan's expenses for the days of the expense reserve, plus the grain missing for the grain reserve) after the normal sales, goods you hold are sold, even at a loss, until you have twice the floor. The grain reserve is never sold. Off: nothing held is sold for this reason.")),

                UserConfigKey.Int(nameof(MaxTotalCapacity), d.MaxTotalCapacity, 0, 100, about(
                    "{=AutoTrader_Mcm_MaxTotalCapacity_Name}Max total capacity used (%)",
                    "{=AutoTrader_Mcm_MaxTotalCapacity_Hint}How much of the cargo capacity the trader may fill in total. The grain reserve may use the rest.")),
                UserConfigKey.Int(nameof(MaxSharePerGood), d.MaxSharePerGood, 0, 100, about(
                    "{=AutoTrader_Mcm_MaxSharePerGood_Name}Max share per good (%)",
                    "{=AutoTrader_Mcm_MaxSharePerGood_Hint}Stop buying a single good once it occupies this share of the capacity.")),
                UserConfigKey.Choice(nameof(CargoBasis), "partyInventory", new[] { "partyInventory", "fleetCargo" }, about(
                    "{=AutoTrader_Mcm_CargoBasis_Name}Cargo basis",
                    "{=AutoTrader_Mcm_CargoBasis_Hint}Which capacity counts for weight limits. Fleet mode requires ships (War Sails). " +
                    "Under the fleet basis the trader buys no riding mounts or pack animals (at sea they only add weight to the hold); livestock is still bought as food but counted at its sea weight.")),
                UserConfigKey.Int(nameof(TradeBufferPercent), d.TradeBufferPercent, 0, 50, about(
                    "{=AutoTrader_Mcm_TradeBufferPercent_Name}Buy-back buffer (%)",
                    "{=AutoTrader_Mcm_TradeBufferPercent_Hint}Stops buying a good back right after selling it. Keeps this share of slack for livestock, " +
                    "spare riding mounts and hardwood, so small party changes do not trade the same goods back and forth. 0 = off.")),

                UserConfigKey.Bool(nameof(BuyWeapons), d.BuyWeapons, about(
                    "{=AutoTrader_Mcm_BuyWeapons_Name}Buy weapons",
                    "{=AutoTrader_Mcm_BuyWeapons_Hint}Buy weapons for resale. Only while the menu setting 'Sell weapons' is not 'Never'. Smelt fodder belongs to 'Hardwood supply' in the menu.")),
                UserConfigKey.Bool(nameof(MatchEquipmentToHeroes), d.MatchEquipmentToHeroes, about(
                    "{=AutoTrader_Mcm_MatchEquipmentToHeroes_Name}Match equipment to what we wear",
                    "{=AutoTrader_Mcm_MatchEquipmentToHeroes_Hint}Sell gear worse than the best your heroes carry, and keep anything that could still be an " +
                    "upgrade. Keeps up with the campaign on its own, so SellUpToTier is not needed.")),
                UserConfigKey.Int(nameof(SellUpToTier), d.SellUpToTier, 1, 6, about(
                    "{=AutoTrader_Mcm_SellUpToTier_Name}Sell equipment up to tier",
                    "{=AutoTrader_Mcm_SellUpToTier_Hint}Only used when MatchEquipmentToHeroes is off: weapons and armor above this tier are kept.")),
                UserConfigKey.Bool(nameof(ProtectQuestGoods), d.ProtectQuestGoods, about(
                    "{=AutoTrader_Mcm_ProtectQuestGoods_Name}Protect quest goods",
                    "{=AutoTrader_Mcm_ProtectQuestGoods_Hint}Goods and items that a running quest asks for are never sold or stored. " +
                    "Turn off only if it holds back the wrong goods.")),

                UserConfigKey.Bool(nameof(BuyConsumables), d.BuyConsumables, about(
                    "{=AutoTrader_Mcm_BuyConsumables_Name}Buy food", null)),
                UserConfigKey.Bool(nameof(SellConsumables), d.SellConsumables, about(
                    "{=AutoTrader_Mcm_SellConsumables_Name}Sell surplus food",
                    "{=AutoTrader_Mcm_SellConsumables_Hint}Sell food above KeepGrainsMax and KeepConsumablesMax. The grain reserve is never sold.")),
                UserConfigKey.Bool(nameof(Resupply), d.Resupply, about(
                    "{=AutoTrader_Mcm_Resupply_Name}Restock food automatically",
                    "{=AutoTrader_Mcm_Resupply_Hint}Buys grain up to the grain reserve and, while your gold is comfortable, tops food up to the food days. Also checked every hour while you wait in a town. Off: no food is bought for the reserve.")),
                UserConfigKey.Int(nameof(KeepGrainDays), d.KeepGrainDays, 0, 30, about(
                    "{=AutoTrader_Mcm_KeepGrainDays_Name}Grain reserve (days)",
                    "{=AutoTrader_Mcm_KeepGrainDays_Hint}Days of grain the party always keeps: a floor that is never sold, stored or sold to cover wages. With Resupply on, grain is bought up to this at any gold, " +
                    "and the cash floor holds back the gold for it. Grain above it is an ordinary trade good. If no grain can be had, other food is bought only as a stopgap. 0 = off.")),
                UserConfigKey.Int(nameof(KeepGrainsMax), d.KeepGrainsMax, 0, 500, about(
                    "{=AutoTrader_Mcm_KeepGrainsMax_Name}Max grain per stack",
                    "{=AutoTrader_Mcm_KeepGrainsMax_Hint}Anti-hoarding cap for grain. With Resupply on it is raised to what the grain reserve and the food days need, so it never blocks them. Grain above the cap may be sold.")),
                UserConfigKey.Int(nameof(KeepConsumablesMax), d.KeepConsumablesMax, 0, 200, about(
                    "{=AutoTrader_Mcm_KeepConsumablesMax_Name}Max other food per stack",
                    "{=AutoTrader_Mcm_KeepConsumablesMax_Hint}Anti-hoarding cap per other food item (not grain). Other food is ordinary resale, not part of the grain reserve; more than this is sold, not bought.")),
                UserConfigKey.Int(nameof(HardwoodTarget), d.HardwoodTarget, 0, 2000, about(
                    "{=AutoTrader_Mcm_HardwoodTarget_Name}Hardwood target (minimum)",
                    "{=AutoTrader_Mcm_HardwoodTarget_Hint}The floor for the hardwood stock. The actual target rises with the ore and ingots you carry.")),
                UserConfigKey.Int(nameof(HardwoodPerMaterial), d.HardwoodPerMaterial, 0, 200, about(
                    "{=AutoTrader_Mcm_HardwoodPerMaterial_Name}Hardwood per 100 ore/ingots",
                    "{=AutoTrader_Mcm_HardwoodPerMaterial_Hint}Scales the target with your smithing stock, because refining and smelting burn charcoal. " +
                    "At 50, holding 20000 iron aims for 10000 hardwood. Set to 0 to use the fixed minimum only.")),
                UserConfigKey.Int(nameof(HardwoodTargetMax), d.HardwoodTargetMax, 0, 20000, about(
                    "{=AutoTrader_Mcm_HardwoodTargetMax_Name}Hardwood target (maximum)",
                    "{=AutoTrader_Mcm_HardwoodTargetMax_Hint}Ceiling for the scaled target, so a huge stockpile does not ask for more wood than you can carry. 0 removes it.")),
                UserConfigKey.Bool(nameof(SellSmithing), d.SellSmithing, about(
                    "{=AutoTrader_Mcm_SellSmithing_Name}Sell smithing materials",
                    "{=AutoTrader_Mcm_SellSmithing_Hint}Off keeps ore, ingots, charcoal and hardwood for the forge.")),

                UserConfigKey.Bool(nameof(ReserveUpgradeMounts), d.ReserveUpgradeMounts, about(
                    "{=AutoTrader_Mcm_ReserveUpgradeMounts_Name}Reserve mounts for troop upgrades",
                    "{=AutoTrader_Mcm_ReserveUpgradeMounts_Hint}Keep the horses, war horses and noble horses that pending troop upgrades need. Ordinary horses are kept only while your gold is comfortable.")),
                UserConfigKey.Int(nameof(KeepMountsAboveValue), d.KeepMountsAboveValue, 0, 20000, about(
                    "{=AutoTrader_Mcm_KeepMountsAboveValue_Name}Keep mounts worth at least",
                    "{=AutoTrader_Mcm_KeepMountsAboveValue_Hint}Never sell a mount at or above this price - protects unique and named mounts. 0 disables.")),
                UserConfigKey.Bool(nameof(SellNobleMounts), d.SellNobleMounts, about(
                    "{=AutoTrader_Mcm_SellNobleMounts_Name}Sell surplus noble mounts",
                    "{=AutoTrader_Mcm_SellNobleMounts_Hint}Noble mounts are the rarest upgrade material; off by default.")),
                UserConfigKey.Bool(nameof(SellHorses), d.SellHorses, about(
                    "{=AutoTrader_Mcm_SellHorses_Name}Sell horses (manual mode)",
                    "{=AutoTrader_Mcm_SellHorses_Hint}Only used when the menu setting 'Mount management' is 'Off'.")),
                UserConfigKey.Bool(nameof(BuyPackAnimals), d.BuyPackAnimals, about(
                    "{=AutoTrader_Mcm_BuyPackAnimals_Name}Buy pack animals",
                    "{=AutoTrader_Mcm_BuyPackAnimals_Hint}Buy mules/sumpters for cargo capacity.")),
                UserConfigKey.Choice(nameof(PackAnimalPolicy), "sellSurplus", new[] { "keepAll", "sellSurplus" }, about(
                    "{=AutoTrader_Mcm_PackAnimalPolicy_Name}Pack animals",
                    "{=AutoTrader_Mcm_PackAnimalPolicy_Hint}Surplus pack animals slow the party down, but each one also carries a lot of cargo - sales stop before the party would be overburdened.")),
                UserConfigKey.Int(nameof(KeepLivestockReserve), d.KeepLivestockReserve, 0, 200, about(
                    "{=AutoTrader_Mcm_KeepLivestockReserve_Name}Keep livestock (as food)",
                    "{=AutoTrader_Mcm_KeepLivestockReserve_Hint}Animals that are never sold for price, also not traded.")),
                UserConfigKey.Bool(nameof(TradeLivestock), d.TradeLivestock, about(
                    "{=AutoTrader_Mcm_TradeLivestock_Name}Trade livestock",
                    "{=AutoTrader_Mcm_TradeLivestock_Hint}Buys cattle and sheep where a nearby town pays enough more after the price drop of selling several, and sells them there. The herd (animals plus pack animals) never exceeds the number of men, so the party keeps its speed. Needs 'Sell surplus' or 'Keep herd as food' under 'Livestock' and 'Buy and sell' under 'Trade goods' in the menu.")),
                UserConfigKey.Int(nameof(LivestockMinMargin), d.LivestockMinMargin, 0, 200, about(
                    "{=AutoTrader_Mcm_LivestockMinMargin_Name}Minimum livestock margin (%)",
                    "{=AutoTrader_Mcm_LivestockMinMargin_Hint}Profit a livestock purchase must promise after the price drop of selling several animals and after the cost of tying up gold while travelling; also the least profit a traded animal is sold at.")),

                UserConfigKey.Int(nameof(ConsignmentShare), d.ConsignmentShare, 0, 100, about(
                    "{=AutoTrader_Mcm_ConsignmentShare_Name}Daily share of town gold (%)",
                    "{=AutoTrader_Mcm_ConsignmentShare_Hint}How much of the town's gold may go into warehouse sales per day. Lower means slower but gentler on prices.")),
                UserConfigKey.Int(nameof(ConsignmentMinPrice), d.ConsignmentMinPrice, 0, 1000, about(
                    "{=AutoTrader_Mcm_ConsignmentMinPrice_Name}Minimum price to consign",
                    "{=AutoTrader_Mcm_ConsignmentMinPrice_Hint}Items worth less than this per unit stay in the warehouse.")),
                UserConfigKey.Int(nameof(CaravanCommission), d.CaravanCommission, 0, 50, about(
                    "{=AutoTrader_Mcm_CaravanCommission_Name}Caravan commission (%)",
                    "{=AutoTrader_Mcm_CaravanCommission_Hint}The cut your own caravans take for buying warehouse goods and hauling them to other towns.")),

                UserConfigKey.Bool(nameof(DebugMode), d.DebugMode, about(
                    "{=AutoTrader_Mcm_DebugMode_Name}Debug logging",
                    "{=AutoTrader_Mcm_DebugMode_Hint}Off by default. Adds the full decision trace to AutoTrader.log " +
                    "(Configs folder); the previous session is kept as AutoTrader.previous.log. Slows trading down.")),
                UserConfigKey.Bool(nameof(ProofLog), d.ProofLog, about(
                    "{=AutoTrader_Mcm_ProofLog_Name}Proof log",
                    "{=AutoTrader_Mcm_ProofLog_Hint}Writes one short line per run, trade, held good, cash floor decision and trade report click " +
                    "to AutoTrader.log (Configs folder), so a play session can be checked afterwards. No personal data, no slowdown.")),
                UserConfigKey.Bool(nameof(OpenTradeReportAfterRun), d.OpenTradeReportAfterRun, about(
                    ReportTexts.McmShowAfterRunName, ReportTexts.McmShowAfterRunHint))
            };
        }

        /// <summary>Name and value of every file setting for the proof log's session header (the two log switches are in the [session] line).</summary>
        public IEnumerable<KeyValuePair<string, string>> DumpValues()
        {
            foreach (UserConfigKey key in Keys(t => t))
            {
                if (key.Name == nameof(ProofLog) || key.Name == nameof(DebugMode))
                    continue;
                object value = typeof(AutoTraderTuning).GetProperty(key.Name).GetValue(this, null);
                yield return new KeyValuePair<string, string>(key.Name, ProofLines.ValueText(value));
            }
        }

        public static AutoTraderTuning From(UserConfigFile file)
        {
            var tuning = new AutoTraderTuning();
            foreach (UserConfigKey key in Keys(t => t))
            {
                PropertyInfo property = typeof(AutoTraderTuning).GetProperty(key.Name);
                object value;
                if (key.Words != null)
                    value = file.GetChoiceIndex(key.Name);
                else if (property.PropertyType == typeof(bool))
                    value = file.GetBool(key.Name);
                else
                    value = file.GetInt(key.Name);
                property.SetValue(tuning, value, null);
            }
            return tuning;
        }
    }
}
