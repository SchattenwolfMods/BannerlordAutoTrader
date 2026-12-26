using AutoTrader;
using AutoTrader.Config;
using MCM.Common;

namespace AutoTraderSpeed.Scenarios
{
    /// <summary>
    /// One place for every value a scenario sets or reads before a trade run: the ten menu values (MCM), the values
    /// of AutoTraderSpeed.json (<see cref="AutoTraderTuning.Current"/>, changed in memory only) and the fixed
    /// threshold / known prices switches the product no longer offers to players, which only scenarios still set.
    /// <see cref="AutoTraderMcmSettings.Apply"/> carries the first two into the trader.
    /// </summary>
    public sealed class ScenarioSettings
    {
        private ScenarioSettings(AutoTraderMcmSettings menu)
        {
            Menu = menu;
            PricingMode = new Index(() => AutoTraderConfig.SimpleTradingAI ? 0 : 1, v => AutoTraderConfig.SimpleTradingAI = v == 0);
            ScanMode = new Index(() => Tuning.ScanMode, v => Tuning.ScanMode = v);
            CargoBasis = new Index(() => Tuning.CargoBasis, v => Tuning.CargoBasis = v);
            LivestockPolicy = new Index(() => Policy, v => Policy = v);
        }

        /// <summary>Null while MCM has not registered the settings page.</summary>
        public static ScenarioSettings Instance
        {
            get { return AutoTraderMcmSettings.Instance == null ? null : new ScenarioSettings(AutoTraderMcmSettings.Instance); }
        }

        public AutoTraderMcmSettings Menu { get; }

        private static AutoTraderTuning Tuning { get { return AutoTraderTuning.Current; } }

        public sealed class Index
        {
            private readonly System.Func<int> _get;
            private readonly System.Action<int> _set;

            public Index(System.Func<int> get, System.Action<int> set)
            {
                _get = get;
                _set = set;
            }

            public int SelectedIndex
            {
                get { return _get(); }
                set { _set(value); }
            }
        }

        // ---- Menu ----

        public bool TradeOnTownEntry { get { return Menu.TradeOnTownEntry; } set { Menu.TradeOnTownEntry = value; } }
        public Dropdown<string> GoodsMode { get { return Menu.GoodsMode; } }
        public Dropdown<string> WeaponSellPolicy { get { return Menu.WeaponSellPolicy; } }
        public Dropdown<string> ArmorMode { get { return Menu.ArmorMode; } }
        public int KeepWages { get { return Menu.KeepWages; } set { Menu.KeepWages = value; } }
        public int KeepUncoveredDays { get { return Menu.KeepUncoveredDays; } set { Menu.KeepUncoveredDays = value; } }
        public int KeepFoodDays { get { return Menu.KeepFoodDays; } set { Menu.KeepFoodDays = value; } }
        public Dropdown<string> HardwoodSupply { get { return Menu.HardwoodSupply; } }
        public Dropdown<string> MountManagement { get { return Menu.MountManagement; } }
        public Dropdown<string> LivestockMode { get { return Menu.LivestockMode; } }
        public Dropdown<string> WarehouseMode { get { return Menu.WarehouseMode; } }

        // ---- Former switch pairs, now one menu choice each ----

        public bool BuyGoods
        {
            get { return Menu.GoodsMode.SelectedIndex == MergedModes.GoodsBuyAndSell; }
            set
            {
                if (value)
                    Menu.GoodsMode.SelectedIndex = MergedModes.GoodsBuyAndSell;
                else if (BuyGoods)
                    Menu.GoodsMode.SelectedIndex = MergedModes.GoodsSell;
            }
        }

        public bool SellGoods
        {
            get { return Menu.GoodsMode.SelectedIndex != MergedModes.GoodsOff; }
            set
            {
                if (!value)
                    Menu.GoodsMode.SelectedIndex = MergedModes.GoodsOff;
                else if (!SellGoods)
                    Menu.GoodsMode.SelectedIndex = MergedModes.GoodsSell;
            }
        }

        public bool BuyArmor
        {
            get { return Menu.ArmorMode.SelectedIndex == MergedModes.ArmorBuyAndSell; }
            set
            {
                if (value)
                    Menu.ArmorMode.SelectedIndex = MergedModes.ArmorBuyAndSell;
                else if (BuyArmor)
                    Menu.ArmorMode.SelectedIndex = MergedModes.ArmorSell;
            }
        }

        public bool SellArmor { get { return Menu.ArmorMode.SelectedIndex != MergedModes.ArmorKeep; } }

        public bool BuyLivestock
        {
            get { return Menu.LivestockMode.SelectedIndex == MergedModes.LivestockKeepHerd; }
            set
            {
                if (value)
                    Menu.LivestockMode.SelectedIndex = MergedModes.LivestockKeepHerd;
                else if (BuyLivestock)
                    Menu.LivestockMode.SelectedIndex = MergedModes.LivestockSellSurplus;
            }
        }

        public Index LivestockPolicy { get; }

        // The positions of the old livestock dropdown: 0 keep, 1 sell surplus, 2 sell all.
        private int Policy
        {
            get
            {
                int mode = Menu.LivestockMode.SelectedIndex;
                return mode == MergedModes.LivestockUntouched ? 0 : mode == MergedModes.LivestockSellAll ? 2 : 1;
            }
            set
            {
                if (value == 0)
                    Menu.LivestockMode.SelectedIndex = MergedModes.LivestockUntouched;
                else if (value == 2)
                    Menu.LivestockMode.SelectedIndex = MergedModes.LivestockSellAll;
                else if (!BuyLivestock)
                    Menu.LivestockMode.SelectedIndex = MergedModes.LivestockSellSurplus;
            }
        }

        // ---- Scenario levers without a player setting ----

        public Index PricingMode { get; }
        public int BuyThreshold { get { return AutoTraderConfig.BuyThresholdValue; } set { AutoTraderConfig.BuyThresholdValue = value; } }
        public int SellThreshold { get { return AutoTraderConfig.SellThresholdValue; } set { AutoTraderConfig.SellThresholdValue = value; } }
        public bool OnlyKnownPrices { get { return AutoTraderConfig.OnlyKnownPrices; } set { AutoTraderConfig.OnlyKnownPrices = value; } }

        // ---- AutoTraderSpeed.json ----

        public Index ScanMode { get; }
        public Index CargoBasis { get; }
        public int SearchRadius { get { return Tuning.SearchRadius; } set { Tuning.SearchRadius = value; } }
        public bool NoLossSales { get { return Tuning.NoLossSales; } set { Tuning.NoLossSales = value; } }
        public int LossFloorMarginPercent { get { return Tuning.LossFloorMarginPercent; } set { Tuning.LossFloorMarginPercent = value; } }
        public int TransportPercentPer100Distance { get { return Tuning.TransportPercentPer100Distance; } set { Tuning.TransportPercentPer100Distance = value; } }
        public int MinResaleProfitGold { get { return Tuning.MinResaleProfitGold; } set { Tuning.MinResaleProfitGold = value; } }
        public int MinResaleProfitPercent { get { return Tuning.MinResaleProfitPercent; } set { Tuning.MinResaleProfitPercent = value; } }
        public int MaxTotalCapacity { get { return Tuning.MaxTotalCapacity; } set { Tuning.MaxTotalCapacity = value; } }
        public int TradeBufferPercent { get { return Tuning.TradeBufferPercent; } set { Tuning.TradeBufferPercent = value; } }
        public bool BuyWeapons { get { return Tuning.BuyWeapons; } set { Tuning.BuyWeapons = value; } }
        public int SellUpToTier { get { return Tuning.SellUpToTier; } set { Tuning.SellUpToTier = value; } }
        public bool ProtectQuestGoods { get { return Tuning.ProtectQuestGoods; } set { Tuning.ProtectQuestGoods = value; } }
        public bool BuyConsumables { get { return Tuning.BuyConsumables; } set { Tuning.BuyConsumables = value; } }
        public bool Resupply { get { return Tuning.Resupply; } set { Tuning.Resupply = value; } }
        public int KeepGrainDays { get { return Tuning.KeepGrainDays; } set { Tuning.KeepGrainDays = value; } }
        public int KeepGrainsMax { get { return Tuning.KeepGrainsMax; } set { Tuning.KeepGrainsMax = value; } }
        public int KeepConsumablesMax { get { return Tuning.KeepConsumablesMax; } set { Tuning.KeepConsumablesMax = value; } }
        public bool SellSmithing { get { return Tuning.SellSmithing; } set { Tuning.SellSmithing = value; } }
        public bool ReserveUpgradeMounts { get { return Tuning.ReserveUpgradeMounts; } set { Tuning.ReserveUpgradeMounts = value; } }
        public bool BuyPackAnimals { get { return Tuning.BuyPackAnimals; } set { Tuning.BuyPackAnimals = value; } }
        public int KeepLivestockReserve { get { return Tuning.KeepLivestockReserve; } set { Tuning.KeepLivestockReserve = value; } }
        public bool TradeLivestock { get { return Tuning.TradeLivestock; } set { Tuning.TradeLivestock = value; } }
        public int LivestockMinMargin { get { return Tuning.LivestockMinMargin; } set { Tuning.LivestockMinMargin = value; } }
        public int ConsignmentShare { get { return Tuning.ConsignmentShare; } set { Tuning.ConsignmentShare = value; } }
        public int ConsignmentMinPrice { get { return Tuning.ConsignmentMinPrice; } set { Tuning.ConsignmentMinPrice = value; } }
        public bool DebugMode { get { return Tuning.DebugMode; } set { Tuning.DebugMode = value; } }
        public bool ProofLog { get { return Tuning.ProofLog; } set { Tuning.ProofLog = value; } }
        // Workshop shadow planning runs while the proof log is on.
        public bool ManageWorkshops { get { return Tuning.ProofLog; } set { Tuning.ProofLog = value; } }
        public bool OpenTradeReportAfterRun { get { return Tuning.OpenTradeReportAfterRun; } set { Tuning.OpenTradeReportAfterRun = value; } }
    }
}
