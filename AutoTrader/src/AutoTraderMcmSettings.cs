using System.Collections.Generic;
using AutoTrader.Config;
using MCM.Abstractions.Attributes;
using MCM.Abstractions.Attributes.v2;
using MCM.Abstractions.Base.Global;
using MCM.Common;

namespace AutoTrader
{
    /// <summary>
    /// The Mod Configuration Menu (MCM) page of AutoTrader: the eleven choices a player makes in game. The expert
    /// values live in AutoTraderSpeed.json (<see cref="AutoTraderTuning"/>). <see cref="AutoTraderConfig"/> stays
    /// the effective configuration the trading logic reads, and <see cref="Apply"/> combines both into it.
    ///
    /// Design rules for this page:
    ///  - One decision has exactly one owner: a single mode selector instead of booleans that can silently
    ///    cancel each other.
    ///  - No switch for the mod itself and no log switch.
    /// </summary>
    public sealed class AutoTraderMcmSettings : AttributeGlobalSettings<AutoTraderMcmSettings>
    {
        // Unchanged on purpose: MCM keeps the stored values of the property names that stayed.
        public override string Id => "AutoTraderSpeed_v3";

        public override string DisplayName => "AutoTrader";

        public override string FolderName => "AutoTraderSpeed";

        public override string FormatType => "json2";

        // Localization: every text on this page is "{=AutoTrader_...}English text". English in the code is
        // the fallback, the German text lives in ModuleData/Languages/DE (LocalizationKeysTests keeps both in step).
        //  - A new text needs a new key here and an entry in std_autotrader_strings_de.xml.
        //  - "/" in a group name is MCM's sub-group delimiter; no "{", "}" or "\" inside a text except the "{=key}"
        //    prefix; the group constants are the groups' identity, so each is used unchanged everywhere.
        //  - The language switch applies after a restart. DisplayName above stays a plain literal (MCM does not localize it).
        private const string TradeGroup = "{=AutoTrader_Mcm_Group_Trade}Trade";
        private const string SuppliesGroup = "{=AutoTrader_Mcm_Group_Supplies}Supplies and animals";
        private const string WarehouseGroup = "{=AutoTrader_Mcm_Group_Warehouse}Warehouse";

        // Mode option lists. Mapping uses SelectedIndex, so the labels can be reworded freely.
        private static readonly string[] GoodsModes = { "{=AutoTrader_Mcm_GoodsMode_Opt0}Do not trade", "{=AutoTrader_Mcm_GoodsMode_Opt1}Sell only", "{=AutoTrader_Mcm_GoodsMode_Opt2}Buy and sell" };
        private static readonly string[] WeaponSellPolicies = { "{=AutoTrader_Mcm_WeaponSellPolicy_Opt0}Never", "{=AutoTrader_Mcm_WeaponSellPolicy_Opt1}Looted only (keep crafted)", "{=AutoTrader_Mcm_WeaponSellPolicy_Opt2}All (including crafted)" };
        private static readonly string[] ArmorModes = { "{=AutoTrader_Mcm_ArmorMode_Opt0}Keep", "{=AutoTrader_Mcm_ArmorMode_Opt1}Sell", "{=AutoTrader_Mcm_ArmorMode_Opt2}Buy and sell" };
        private static readonly string[] HardwoodSupplies = { "{=AutoTrader_Mcm_HardwoodSupply_Opt0}Off", "{=AutoTrader_Mcm_HardwoodSupply_Opt1}Buy hardwood", "{=AutoTrader_Mcm_HardwoodSupply_Opt2}Buy smeltable weapons", "{=AutoTrader_Mcm_HardwoodSupply_Opt3}Both" };
        private static readonly string[] MountModes = { "{=AutoTrader_Mcm_MountManagement_Opt0}Off", "{=AutoTrader_Mcm_MountManagement_Opt1}Mount infantry (land only)" };
        private static readonly string[] LivestockModes = { "{=AutoTrader_Mcm_LivestockMode_Opt0}Do not touch", "{=AutoTrader_Mcm_LivestockMode_Opt1}Sell surplus", "{=AutoTrader_Mcm_LivestockMode_Opt2}Keep herd as food", "{=AutoTrader_Mcm_LivestockMode_Opt3}Sell all" };
        private static readonly string[] WarehouseModes = { "{=AutoTrader_Mcm_WarehouseMode_Opt0}Off", "{=AutoTrader_Mcm_WarehouseMode_Opt1}Store what the merchant cannot afford", "{=AutoTrader_Mcm_WarehouseMode_Opt2}Store and sell locally each day", "{=AutoTrader_Mcm_WarehouseMode_Opt3}Store, sell locally and let caravans haul it away" };

        private static Dropdown<string> Choice(string[] values, int index)
        {
            return new Dropdown<string>(values, index);
        }

        // --- Trade -----------------------------------------------------------

        [SettingPropertyBool("{=AutoTrader_Mcm_TradeOnTownEntry_Name}Trade automatically when entering a town", Order = 0, RequireRestart = false,
            HintText = "{=AutoTrader_Mcm_TradeOnTownEntry_Hint}Runs the autotrade once each time you enter a town, without opening a screen. " +
                "While on, the 'Automatically trade wares' option disappears from the town menu. Villages keep the menu option.")]
        [SettingPropertyGroup(TradeGroup, GroupOrder = 0)]
        public bool TradeOnTownEntry { get; set; } = false;

        [SettingPropertyDropdown("{=AutoTrader_Mcm_GoodsMode_Name}Trade goods", Order = 1, RequireRestart = false,
            HintText = "{=AutoTrader_Mcm_GoodsMode_Hint}Goods such as grain, wool or wine. 'Sell only' sells what you carry and buys nothing for resale.")]
        [SettingPropertyGroup(TradeGroup, GroupOrder = 0)]
        public Dropdown<string> GoodsMode { get; set; } = Choice(GoodsModes, MergedModes.GoodsBuyAndSell);

        [SettingPropertyDropdown("{=AutoTrader_Mcm_WeaponSellPolicy_Name}Sell weapons", Order = 2, RequireRestart = false,
            HintText = "{=AutoTrader_Mcm_WeaponSellPolicy_Hint}Owns the whole weapon-selling decision. 'Looted only' protects your crafted weapons; " +
                "'All' is for crafting to sell. Cheap smelt fodder is kept separately while below the hardwood target.")]
        [SettingPropertyGroup(TradeGroup, GroupOrder = 0)]
        public Dropdown<string> WeaponSellPolicy { get; set; } = Choice(WeaponSellPolicies, 1);

        [SettingPropertyDropdown("{=AutoTrader_Mcm_ArmorMode_Name}Armor", Order = 3, RequireRestart = false,
            HintText = "{=AutoTrader_Mcm_ArmorMode_Hint}'Sell' sells armor your heroes cannot use as an upgrade. 'Buy and sell' also buys armor for resale.")]
        [SettingPropertyGroup(TradeGroup, GroupOrder = 0)]
        public Dropdown<string> ArmorMode { get; set; } = Choice(ArmorModes, MergedModes.ArmorSell);

        [SettingPropertyInteger("{=AutoTrader_Mcm_KeepWages_Name}Expense reserve (days)", 0, 30, "0", Order = 4, RequireRestart = false,
            HintText = "{=AutoTrader_Mcm_KeepWages_Hint}Automatic purchases always keep this many days of your clan's daily expenses (plus food for the grain reserve), even if your income covers them. " +
                "If your gold falls below that, held goods are sold. Only the food restock may use this gold, when the party is about to run out of food.")]
        [SettingPropertyGroup(TradeGroup, GroupOrder = 0)]
        public int KeepWages { get; set; } = 3;

        [SettingPropertyInteger("{=AutoTrader_Mcm_KeepUncoveredDays_Name}Reserve for uncovered expenses (days)", 0, 30, "0", Order = 5, RequireRestart = false,
            HintText = "{=AutoTrader_Mcm_KeepUncoveredDays_Hint}Automatic purchases also keep this many days of the expenses your daily income (caravans, workshops, fiefs, mercenary pay) does not cover; " +
                "the larger of the two reserves counts. Buying the grain reserve (or other food while no grain is on sale) only keeps the expense reserve; the food top-up keeps this reserve too. Without any such income no riding horses, hardwood, smelting weapons or equipment are bought automatically. " +
                "One-off gold the game still takes to fill up your caravans, clan parties and garrisons is kept on top.")]
        [SettingPropertyGroup(TradeGroup, GroupOrder = 0)]
        public int KeepUncoveredDays { get; set; } = 7;

        // --- Supplies and animals --------------------------------------------

        [SettingPropertyInteger("{=AutoTrader_Mcm_KeepFoodDays_Name}Food days (top-up)", 0, 60, "0", Order = 0, RequireRestart = false,
            HintText = "{=AutoTrader_Mcm_KeepFoodDays_Hint}Top-up target for all food together. Only while your gold is comfortable (at least twice the expense reserve plus the grain reserve) and only with gold above the automatic reserve: " +
                "the cheapest food, grain first, is bought until the food lasts this many days, and food other than grain is not sold below it. With less gold only the grain reserve applies.")]
        [SettingPropertyGroup(SuppliesGroup, GroupOrder = 1)]
        public int KeepFoodDays { get; set; } = 14;

        [SettingPropertyDropdown("{=AutoTrader_Mcm_HardwoodSupply_Name}Hardwood supply", Order = 1, RequireRestart = false,
            HintText = "{=AutoTrader_Mcm_HardwoodSupply_Hint}How to keep hardwood stocked for smithing: buy it directly, buy cheap weapons that smelt into it, or both.")]
        [SettingPropertyGroup(SuppliesGroup, GroupOrder = 1)]
        public Dropdown<string> HardwoodSupply { get; set; } = Choice(HardwoodSupplies, 3);

        [SettingPropertyDropdown("{=AutoTrader_Mcm_MountManagement_Name}Mount management", Order = 2, RequireRestart = false,
            HintText = "{=AutoTrader_Mcm_MountManagement_Hint}Keeps one spare riding mount per foot soldier (the mounted-footmen speed bonus on land) and " +
                "sells the rest. Ignores ships: at sea mounts are only cargo weight. Off: no trading of riding mounts for speed.")]
        [SettingPropertyGroup(SuppliesGroup, GroupOrder = 1)]
        public Dropdown<string> MountManagement { get; set; } = Choice(MountModes, 1);

        [SettingPropertyDropdown("{=AutoTrader_Mcm_LivestockMode_Name}Livestock", Order = 3, RequireRestart = false,
            HintText = "{=AutoTrader_Mcm_LivestockMode_Hint}Cattle and sheep add to the herd penalty and carry nothing. 'Do not touch': none is bought or sold. " +
                "'Sell surplus': sells animals above the party size. 'Keep herd as food': also buys cattle and sheep up to the herd target and keeps them. " +
                "'Sell all': sells every animal.")]
        [SettingPropertyGroup(SuppliesGroup, GroupOrder = 1)]
        public Dropdown<string> LivestockMode { get; set; } = Choice(LivestockModes, MergedModes.LivestockSellSurplus);

        // --- Warehouse -------------------------------------------------------

        [SettingPropertyDropdown("{=AutoTrader_Mcm_WarehouseMode_Name}Warehouse", Order = 0, RequireRestart = false,
            HintText = "{=AutoTrader_Mcm_WarehouseMode_Hint}In towns your clan owns, store goods the merchant ran out of gold for in the town stash, " +
                "instead of hauling them on. Consignment then sells a slice into that market every day. " +
                "Daily sales and caravans leave mounts, pack animals, locked and quest items, smithing materials and your workshops' inputs.")]
        [SettingPropertyGroup(WarehouseGroup, GroupOrder = 2)]
        public Dropdown<string> WarehouseMode { get; set; } = Choice(WarehouseModes, 1);

        /// <summary>Sets the choices that replaced pairs of old settings (one-time takeover of an old menu file).</summary>
        public void TakeOver(MergedModes modes)
        {
            GoodsMode.SelectedIndex = modes.GoodsMode;
            ArmorMode.SelectedIndex = modes.ArmorMode;
            LivestockMode.SelectedIndex = modes.LivestockMode;
        }

        private MenuValues Values()
        {
            return new MenuValues
            {
                TradeOnTownEntry = TradeOnTownEntry,
                GoodsMode = GoodsMode.SelectedIndex,
                WeaponSellPolicy = WeaponSellPolicy.SelectedIndex,
                ArmorMode = ArmorMode.SelectedIndex,
                KeepWages = KeepWages,
                KeepUncoveredDays = KeepUncoveredDays,
                KeepFoodDays = KeepFoodDays,
                HardwoodSupply = HardwoodSupply.SelectedIndex,
                MountManagement = MountManagement.SelectedIndex,
                LivestockMode = LivestockMode.SelectedIndex,
                WarehouseMode = WarehouseMode.SelectedIndex
            };
        }

        /// <summary>
        /// Every setting of this page as name/value, for the proof log's session header. Read by reflection over the
        /// properties this class declares, so a new setting shows up without touching the log code; a dropdown is its selected index.
        /// </summary>
        public static IEnumerable<KeyValuePair<string, string>> DumpValues()
        {
            AutoTraderMcmSettings s = Instance;
            if (s == null)
            {
                yield break;
            }
            foreach (System.Reflection.PropertyInfo property in typeof(AutoTraderMcmSettings).GetProperties(
                System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.DeclaredOnly))
            {
                if (!property.CanRead || !property.CanWrite || property.GetIndexParameters().Length > 0)
                {
                    continue;
                }
                // One bad getter must not drop the rest of the dump (a yield may not sit in a try with a catch).
                string text;
                try
                {
                    object value = property.GetValue(s, null);
                    System.Reflection.PropertyInfo selected = value == null ? null : value.GetType().GetProperty("SelectedIndex");
                    if (selected != null)
                    {
                        value = selected.GetValue(value, null);
                    }
                    text = AutoTrader.Diagnostics.ProofLines.ValueText(value);
                }
                catch (System.Exception e)
                {
                    AutoTraderHelpers.LogError("AutoTraderMcmSettings.DumpValues " + property.Name, e);
                    text = "?";
                }
                yield return new KeyValuePair<string, string>(property.Name, text);
            }
        }

        /// <summary>
        /// Combines this page and the file into the effective <see cref="AutoTraderConfig"/> the logic reads.
        /// Without a registered MCM page the menu counts as its defaults; the file still applies.
        /// </summary>
        public static void Apply()
        {
            AutoTraderMcmSettings s = Instance ?? new AutoTraderMcmSettings();
            EffectiveSettings.Apply(s.Values(), AutoTraderTuning.Current, AutoTraderSettingsFile.BrokenFile != null);
        }
    }
}
