using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using AutoTrader;
using AutoTrader.Config;
using AutoTrader.Diagnostics;
using Newtonsoft.Json.Linq;
using Xunit;

namespace SpeedTradingTests
{
    /// <summary>
    /// Ten settings stay in the game menu, the expert values move to AutoTraderSpeed.json. Covers the one-time
    /// takeover of an existing menu file, the merged choices and what the trader finally reads.
    /// </summary>
    [Collection("AutoTraderConfig")]   // writes the static settings
    public sealed class MenuThinningTests : IDisposable
    {
        // The shape of a real AutoTraderSpeed_v3.json written by the menu with 60 settings.
        private const string PlayedMenuFile = @"{
  ""TradeOnTownEntry"": true, ""OpenTradeReportAfterRun"": false, ""DebugMode"": false, ""ProofLog"": true,
  ""WarehouseMode"": 3, ""ConsignmentShare"": 25, ""ConsignmentMinPrice"": 0, ""CaravanCommission"": 15,
  ""ManageWorkshops"": true, ""MountManagement"": 1, ""ReserveUpgradeMounts"": true, ""KeepMountsAboveValue"": 2000,
  ""SellNobleMounts"": true, ""SellHorses"": false, ""BuyPackAnimals"": true, ""PackAnimalPolicy"": 1,
  ""BuyLivestock"": true, ""LivestockPolicy"": 1, ""KeepLivestockReserve"": 5, ""TradeLivestock"": true,
  ""LivestockMinMargin"": 10, ""BuyConsumables"": true, ""SellConsumables"": true, ""Resupply"": true,
  ""KeepGrainDays"": 5, ""KeepGrainsMax"": 100, ""KeepConsumablesMax"": 20, ""KeepFoodDays"": 14,
  ""HardwoodSupply"": 3, ""HardwoodTarget"": 100, ""HardwoodPerMaterial"": 50, ""SellSmithing"": false,
  ""HardwoodTargetMax"": 2000, ""BuyGoods"": true, ""SellGoods"": true, ""BuyWeapons"": true,
  ""WeaponSellPolicy"": 0, ""BuyArmor"": true, ""SellArmor"": true, ""MatchEquipmentToHeroes"": true,
  ""SellUpToTier"": 2, ""ProtectQuestGoods"": true, ""KeepWages"": 3, ""MaxTotalCapacity"": 90,
  ""MaxSharePerGood"": 15, ""CargoBasis"": 0, ""TradeBufferPercent"": 10, ""OnlyKnownPrices"": true,
  ""PricingMode"": 0, ""BuyThreshold"": 90, ""SellThreshold"": 100, ""ScanMode"": 0, ""SearchRadius"": 300,
  ""NoLossSales"": true, ""LossFloorMarginPercent"": 0, ""TransportPercentPer100Distance"": 5,
  ""ProfitTakingPercent"": 125, ""MinResaleProfitGold"": 25, ""MinResaleProfitPercent"": 0, ""SellHeldGoodsWhenShort"": true
}";

        private readonly string _configs = Path.Combine(Path.GetTempPath(), "MenuThinningTests-" + Guid.NewGuid().ToString("N"));

        public void Dispose()
        {
            if (Directory.Exists(_configs))
                Directory.Delete(_configs, true);
        }

        private string UserPath => Path.Combine(_configs, "SchattenwolfMods", "AutoTraderSpeed.json");
        private string McmPath => Path.Combine(_configs, "ModSettings", "Global", "AutoTraderSpeed", "AutoTraderSpeed_v3.json");

        private static void Put(string path, string text)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, text);
        }

        private UserConfigFile Load()
        {
            return UserConfigFile.Load(_configs, "AutoTraderSpeed", AutoTraderTuning.Keys(t => t), McmPath,
                MergedModes.IsOldShape);
        }

        // The default lines are commented out, so this is exactly what the player's file sets.
        private JObject ActiveValues()
        {
            return JObject.Parse(File.ReadAllText(UserPath));
        }

        private static MenuValues Menu()
        {
            return new MenuValues
            {
                GoodsMode = 2, WeaponSellPolicy = 1, ArmorMode = 1, KeepWages = 3, KeepFoodDays = 14,
                HardwoodSupply = 3, MountManagement = 1, LivestockMode = 1, WarehouseMode = 1
            };
        }

        [Fact]
        public void Takeover_KeepsExactlyTheDifferingValuesOfAPlayedMenuFile()
        {
            Put(McmPath, PlayedMenuFile);

            UserConfigFile config = Load();
            Assert.True(config.Write("header"));

            var expected = new List<string> { "BuyWeapons", "SellNobleMounts" };
            if (!BuildDefaults.ProofLog)
                expected.Add("ProofLog");
            Assert.Equal(expected.OrderBy(n => n), ActiveValues().Properties().Select(p => p.Name).OrderBy(n => n));
            AutoTraderTuning tuning = AutoTraderTuning.From(config);
            Assert.True(tuning.SellNobleMounts);
            Assert.True(tuning.BuyWeapons);
            Assert.Equal(PlayedMenuFile, File.ReadAllText(McmPath));
        }

        [Fact]
        public void Takeover_APlayedMenuFileKeepsBehavingTheSame()
        {
            Put(McmPath, PlayedMenuFile);
            UserConfigFile config = Load();
            MergedModes modes = MergedModes.FromOld(config.TakeoverValues);
            Assert.Equal(2, modes.GoodsMode);
            Assert.Equal(2, modes.ArmorMode);
            Assert.Equal(2, modes.LivestockMode);

            // The other menu values keep their names, so the menu loads them itself.
            var menu = new MenuValues
            {
                TradeOnTownEntry = true, GoodsMode = modes.GoodsMode, WeaponSellPolicy = 0, ArmorMode = modes.ArmorMode,
                KeepWages = 3, KeepFoodDays = 14, HardwoodSupply = 3, MountManagement = 1,
                LivestockMode = modes.LivestockMode, WarehouseMode = 3
            };
            EffectiveSettings.Apply(menu, AutoTraderTuning.From(config), config.BrokenFile != null);

            Assert.True(AutoTraderConfig.BuyGoodsValue);
            Assert.True(AutoTraderConfig.SellGoodsValue);
            Assert.False(AutoTraderConfig.SellWeaponsValue);
            Assert.False(AutoTraderConfig.BuyWeaponsValue);
            Assert.True(AutoTraderConfig.BuyArmorValue);
            Assert.True(AutoTraderConfig.SellArmorValue);
            Assert.True(AutoTraderConfig.BuyLivestockValue);
            Assert.True(AutoTraderConfig.SellLivestockValue);
            Assert.True(AutoTraderConfig.ManageLivestockHerdValue);
            Assert.False(AutoTraderConfig.JunkCattleValue);
            Assert.True(AutoTraderConfig.SellNobleMountsValue);
            Assert.Equal(AutoTraderConfig.WarehouseCaravans, AutoTraderConfig.WarehouseModeValue);
        }

        [Theory]
        [InlineData("{}", 2, 1, 1)]
        [InlineData("{'BuyGoods':false,'SellGoods':false}", 0, 1, 1)]
        [InlineData("{'BuyGoods':false}", 1, 1, 1)]
        [InlineData("{'SellGoods':false}", 2, 1, 1)]
        [InlineData("{'SellArmor':false,'BuyArmor':true}", 2, 0, 1)]
        [InlineData("{'BuyArmor':true}", 2, 2, 1)]
        [InlineData("{'LivestockPolicy':0}", 2, 1, 0)]
        [InlineData("{'LivestockPolicy':0,'BuyLivestock':true}", 2, 1, 2)]
        [InlineData("{'BuyLivestock':true}", 2, 1, 2)]
        [InlineData("{'LivestockPolicy':2,'BuyLivestock':true}", 2, 1, 3)]
        public void OldPairs_BecomeOneChoice(string old, int goods, int armor, int livestock)
        {
            MergedModes modes = MergedModes.FromOld(JObject.Parse(old));

            Assert.Equal(new[] { goods, armor, livestock }, new[] { modes.GoodsMode, modes.ArmorMode, modes.LivestockMode });
        }

        [Theory]
        [InlineData(0, false, false)]
        [InlineData(1, false, true)]
        [InlineData(2, true, true)]
        public void GoodsAndArmorChoices_DriveBuyingAndSelling(int mode, bool buys, bool sells)
        {
            MenuValues menu = Menu();
            menu.GoodsMode = mode;
            menu.ArmorMode = mode;

            EffectiveSettings.Apply(menu, new AutoTraderTuning(), false);

            Assert.Equal(new[] { buys, sells }, new[] { AutoTraderConfig.BuyGoodsValue, AutoTraderConfig.SellGoodsValue });
            Assert.Equal(new[] { buys, sells }, new[] { AutoTraderConfig.BuyArmorValue, AutoTraderConfig.SellArmorValue });
        }

        [Theory]
        [InlineData(0, false, false, false, false)]
        [InlineData(1, false, true, true, false)]
        [InlineData(2, true, true, true, false)]
        [InlineData(3, false, true, false, true)]
        public void LivestockChoice_DrivesTheHerd(int mode, bool buys, bool sells, bool manages, bool junk)
        {
            MenuValues menu = Menu();
            menu.LivestockMode = mode;

            EffectiveSettings.Apply(menu, new AutoTraderTuning(), false);

            Assert.Equal(new[] { buys, sells, manages, junk }, new[]
            {
                AutoTraderConfig.BuyLivestockValue, AutoTraderConfig.SellLivestockValue,
                AutoTraderConfig.ManageLivestockHerdValue, AutoTraderConfig.JunkCattleValue
            });
        }

        [Fact]
        public void WeaponsAreNotBoughtForResale_WhenSellingThemIsOff()
        {
            MenuValues menu = Menu();
            var tuning = new AutoTraderTuning { BuyWeapons = true };
            menu.WeaponSellPolicy = 1;
            EffectiveSettings.Apply(menu, tuning, false);
            Assert.True(AutoTraderConfig.BuyWeaponsValue);

            menu.WeaponSellPolicy = 0;
            EffectiveSettings.Apply(menu, tuning, false);
            Assert.False(AutoTraderConfig.BuyWeaponsValue);
        }

        [Fact]
        public void FileValues_ReachTheTrader_ChoicesWrittenAsWords()
        {
            Put(UserPath, "{ \"ScanMode\": \"allTownsWeighted\", \"SearchRadius\": 500, \"CargoBasis\": \"fleetCargo\", " +
                "\"PackAnimalPolicy\": \"keepAll\", \"KeepGrainDays\": 9 }");

            EffectiveSettings.Apply(Menu(), AutoTraderTuning.From(Load()), false);

            Assert.True(AutoTraderConfig.UseWeightedValue);
            Assert.Equal(500, AutoTraderConfig.SearchRadiusValue);
            Assert.True(AutoTraderConfig.UseMaxFleetCapacityValue);
            Assert.True(AutoTraderConfig.ProtectPackAnimalsValue);
            Assert.False(AutoTraderConfig.ManagePackAnimalHerdValue);
            Assert.Equal(9, AutoTraderConfig.KeepGrainDaysValue);
        }

        [Fact]
        public void PriceModeAndKnownPrices_ArePlayerSettingsNoMore()
        {
            string[] names = AutoTraderTuning.Keys(t => t).Select(k => k.Name).ToArray();

            foreach (string removed in new[] { "PricingMode", "BuyThreshold", "SellThreshold", "OnlyKnownPrices", "ManageWorkshops" })
                Assert.DoesNotContain(removed, names);
            Assert.Equal(42, names.Length);
            EffectiveSettings.Apply(Menu(), new AutoTraderTuning(), false);
            Assert.True(AutoTraderConfig.SimpleTradingAI);
            Assert.True(AutoTraderConfig.OnlyKnownPrices);
        }

        [Fact]
        public void WorkshopPlanning_RunsOnlyWithTheProofLog()
        {
            EffectiveSettings.Apply(Menu(), new AutoTraderTuning { ProofLog = false }, false);
            Assert.False(AutoTraderConfig.ManageWorkshopsValue);

            EffectiveSettings.Apply(Menu(), new AutoTraderTuning { ProofLog = true }, false);
            Assert.True(AutoTraderConfig.ManageWorkshopsValue);
        }

        [Fact]
        public void BrokenFile_NothingIsSoldThisSession()
        {
            Put(UserPath, "{ \"SellNobleMounts\": false, ");
            UserConfigFile config = Load();
            Assert.NotNull(config.BrokenFile);
            MenuValues menu = Menu();
            menu.WeaponSellPolicy = 2;
            menu.LivestockMode = 3;
            menu.WarehouseMode = 3;

            EffectiveSettings.Apply(menu, AutoTraderTuning.From(config), true);

            Assert.DoesNotContain(true, new[]
            {
                AutoTraderConfig.SellGoodsValue, AutoTraderConfig.SellWeaponsValue, AutoTraderConfig.SellArmorValue,
                AutoTraderConfig.SellConsumablesValue, AutoTraderConfig.SellLivestockValue, AutoTraderConfig.JunkCattleValue,
                AutoTraderConfig.SellSmithingValue, AutoTraderConfig.SellHorsesValue, AutoTraderConfig.SellNobleMountsValue,
                AutoTraderConfig.SpeedAwareMountsValue, AutoTraderConfig.ManagePackAnimalHerdValue,
                AutoTraderConfig.ManageLivestockHerdValue, AutoTraderConfig.SellHeldGoodsWhenShortValue
            });
            Assert.Equal(AutoTraderConfig.WarehouseDeposit, AutoTraderConfig.WarehouseModeValue);
        }

        [Fact]
        public void BrokenFile_NothingIsBoughtForResale_FoodIsStillRestocked()
        {
            MenuValues menu = Menu();
            menu.LivestockMode = MergedModes.LivestockKeepHerd;
            menu.ArmorMode = MergedModes.ArmorBuyAndSell;
            var tuning = new AutoTraderTuning { BuyWeapons = true };

            EffectiveSettings.Apply(menu, tuning, true);

            Assert.DoesNotContain(true, new[]
            {
                AutoTraderConfig.BuyGoodsValue, AutoTraderConfig.BuyWeaponsValue, AutoTraderConfig.BuyArmorValue,
                AutoTraderConfig.BuyLivestockValue, AutoTraderConfig.TradeLivestockValue, AutoTraderConfig.BuyHorsesValue
            });
            Assert.True(AutoTraderConfig.ResupplyValue);
            // T-0808: the stocks are still refilled, so food stays a buy, but nothing is bought to resell.
            Assert.True(AutoTraderConfig.BuyConsumablesValue);
            Assert.False(AutoTraderConfig.BuyForResaleValue);

            EffectiveSettings.Apply(menu, tuning, false);
            Assert.True(AutoTraderConfig.BuyForResaleValue);
        }

        [Theory]
        [InlineData(null, false)]
        [InlineData(PlayedMenuFile, true)]
        [InlineData("{ \"BuyGoods\": false }", true)]
        [InlineData("{ \"GoodsMode\": 0, \"KeepWages\": 3 }", false)]
        [InlineData("{ broken", false)]
        public void OnlyAnOldMenuFile_IsMergedIntoTheMenu(string content, bool isOld)
        {
            if (content != null)
                Put(McmPath, content);

            Assert.Equal(isOld, MergedModes.IsOldMenuFile(McmPath));
        }

        [Fact]
        public void ARepeatedTakeover_DoesNotMergeTheOldChoicesOverTheMenuAgain()
        {
            // First takeover: the old menu file is merged.
            Put(McmPath, PlayedMenuFile);
            bool menuFileIsOld = MergedModes.IsOldMenuFile(McmPath);
            UserConfigFile first = Load();
            Assert.NotNull(MergedModes.ValuesToMerge(menuFileIsOld, first.ResumedTakeover, true, first.TakeoverValues));
            Assert.True(first.Write("header"));

            // The menu file now has the merged choices. With both new files deleted the takeover runs again
            // from the copy of the old file, which must not overwrite those choices.
            Put(McmPath, "{ \"GoodsMode\": 0, \"KeepWages\": 3 }");
            File.Delete(UserPath);
            File.Delete(Path.Combine(_configs, "SchattenwolfMods", "Vorlagen", "AutoTraderSpeed.json"));
            menuFileIsOld = MergedModes.IsOldMenuFile(McmPath);
            UserConfigFile again = Load();

            Assert.NotNull(again.TakeoverValues);
            Assert.Null(MergedModes.ValuesToMerge(menuFileIsOld, again.ResumedTakeover, true, again.TakeoverValues));
            // The game side decides through this rule.
            Assert.Contains("MergedModes.ValuesToMerge(_menuFileIsOld, _file.ResumedTakeover, written, _file.TakeoverValues)",
                File.ReadAllText(RepoFile("AutoTrader", "src", "Config", "AutoTraderSettingsFile.cs")));
        }

        // What MCM leaves behind after it could not parse its file.
        private const string MenuDefaults = "{ \"GoodsMode\": 2, \"ArmorMode\": 2, \"LivestockMode\": 2 }";

        private const string OldChoices = "{ \"SellArmor\": false, \"BuyGoods\": false }";

        private string SharedRoot => Path.Combine(_configs, "SchattenwolfMods");
        private string BackupPath => Path.Combine(SharedRoot, "Vorlagen", "AutoTraderSpeed.mcm-alt.json");
        private string MarkerPath => Path.Combine(SharedRoot, "AutoTraderSpeed.takeover-pending");

        // One game start up to the main menu, as AutoTraderSettingsFile runs it. Returns what goes into the menu.
        private MergedModes Start(out UserConfigFile config, out bool written)
        {
            bool menuFileIsOld = MergedModes.IsOldMenuFile(McmPath);
            config = Load();
            written = config.Write("header");
            JObject old = MergedModes.ValuesToMerge(menuFileIsOld, config.ResumedTakeover, written, config.TakeoverValues);
            return old == null ? null : MergedModes.FromOld(old);
        }

        [Fact]
        public void ABrokenMenuFile_BringsTheOldChoicesBack_OnceItsCopyIsRepaired()
        {
            Put(McmPath, "{ \"SellArmor\": false, \"BuyGoods\": ");
            Assert.Null(Start(out UserConfigFile broken, out bool written));
            Assert.False(written);
            Put(McmPath, MenuDefaults);
            Assert.Null(Start(out broken, out written));
            Assert.False(written);

            Put(BackupPath, OldChoices);
            MergedModes modes = Start(out UserConfigFile repaired, out written);

            Assert.NotNull(modes);
            Assert.Null(repaired.MarkerToDelete);
            Assert.Equal((MergedModes.GoodsSell, MergedModes.ArmorKeep), (modes.GoodsMode, modes.ArmorMode));
            Assert.True(written);
            Assert.False(File.Exists(MarkerPath));
        }

        [Fact]
        public void ABrokenMenuFile_WhoseCopyThePlayerDeletes_KeepsTheMenuChoices()
        {
            Put(McmPath, "{ broken");
            Start(out UserConfigFile config, out bool written);
            Put(McmPath, MenuDefaults);
            File.Delete(BackupPath);

            Assert.Null(Start(out config, out written));
            Assert.Null(config.BrokenFile);
            Assert.True(written);
        }

        [Theory]
        [InlineData("{ broken")]
        [InlineData(null)]   // readable, but the new file cannot be written
        public void WithoutACopyOfTheOldFile_MenuDefaultsNeverCompleteTheTakeover(string brokenText)
        {
            // A file where the folder belongs: the copy of the old file fails.
            Put(Path.Combine(SharedRoot, "Vorlagen"), "");
            Put(McmPath, brokenText ?? OldChoices);
            if (brokenText == null)
                Directory.CreateDirectory(UserPath + ".tmp");
            Start(out UserConfigFile first, out bool written);
            Assert.False(written);
            if (brokenText == null)
                Directory.Delete(UserPath + ".tmp");

            Put(McmPath, MenuDefaults);
            for (int start = 2; start <= 3; start++)
            {
                Assert.Null(Start(out UserConfigFile config, out written));
                Assert.False(written);
                Assert.Equal(MarkerPath, config.BrokenFile);
                Assert.Equal(MarkerPath, config.MarkerToDelete);
                Assert.False(File.Exists(UserPath));
                // A folder that works again must not turn the menu defaults into "the copy".
                File.Delete(Path.Combine(SharedRoot, "Vorlagen"));
            }

            // The player accepts the values in the menu.
            File.Delete(MarkerPath);
            Assert.Null(Start(out UserConfigFile accepted, out written));
            Assert.True(written);
            Assert.True(File.Exists(UserPath));
        }

        [Fact]
        public void WhileTheNewFileCannotBeWritten_LaterMenuChoicesAreNotOverwritten()
        {
            Put(McmPath, OldChoices);
            Directory.CreateDirectory(UserPath + ".tmp");   // the write fails at every start
            Assert.NotNull(Start(out UserConfigFile config, out bool written));
            Assert.False(written);
            // The menu has saved its file since: new shape, with the player's later choices.
            Put(McmPath, MenuDefaults);

            for (int start = 2; start <= 3; start++)
            {
                Assert.Null(Start(out config, out written));
                Assert.False(written);
            }

            Directory.Delete(UserPath + ".tmp");
            Assert.NotNull(Start(out config, out written));
            Assert.True(written);
        }

        // The "broken file" line would name a marker that is not broken; the player has to delete it.
        [Fact]
        public void AWaitingTakeover_HasItsOwnChatLine()
        {
            string module = File.ReadAllText(RepoFile("AutoTrader", "src", "AutoTraderSubModule.cs"));

            Assert.Matches(@"if \(waiting != null\)\s*\{\s*AutoTraderHelpers\.PrintMessage\(new TextObject\(""\{=AutoTrader_Msg_TakeoverWaits\}", module);
            Assert.Matches(@"else if \(brokenFile != null\)", module);
            Assert.Contains("string waiting = AutoTrader.Config.AutoTraderSettingsFile.MarkerToDelete;", module);
        }

        [Fact]
        public void WithoutACopyOfTheOldFile_TheStillOldMenuFileIsTakenOverLater()
        {
            Put(McmPath, OldChoices);
            using (new FileStream(McmPath, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                Start(out UserConfigFile locked, out bool lockedWritten);
                Assert.False(lockedWritten);
            }

            MergedModes modes = Start(out UserConfigFile config, out bool written);

            Assert.Equal(MergedModes.ArmorKeep, modes.ArmorMode);
            Assert.True(written);
        }

        private static string RepoFile(params string[] parts)
        {
            var directory = new DirectoryInfo(AppContext.BaseDirectory);
            while (directory != null && !Directory.Exists(Path.Combine(directory.FullName, "AutoTrader", "src")))
                directory = directory.Parent;
            Assert.NotNull(directory);
            return Path.Combine(new[] { directory.FullName }.Concat(parts).ToArray());
        }

        [Fact]
        public void DroppedOldSettings_GetOneLogLineEach()
        {
            string[] lines = MergedModes.DescribeRemoved(JObject.Parse("{ 'PricingMode': 1, 'OnlyKnownPrices': false, 'KeepWages': 3 }"));

            Assert.Equal(new[]
            {
                "config: the old setting PricingMode=1 no longer exists",
                "config: the old setting OnlyKnownPrices=false no longer exists"
            }, lines);
        }

        [Fact]
        public void TheMenu_HasTheseElevenSettingsAndNoPresets()
        {
            string source = File.ReadAllText(Path.Combine(RepoRoot(), "AutoTrader", "src", "AutoTraderMcmSettings.cs"));

            string[] declared = Regex.Matches(source, @"\[SettingPropertyGroup\([^\]]*\]\s*public [\w<>]+ (\w+) \{")
                .Cast<Match>().Select(m => m.Groups[1].Value).ToArray();

            Assert.Equal(new[]
            {
                "TradeOnTownEntry", "GoodsMode", "WeaponSellPolicy", "ArmorMode", "KeepWages", "KeepUncoveredDays",
                "KeepFoodDays", "HardwoodSupply", "MountManagement", "LivestockMode", "WarehouseMode"
            }, declared);
            Assert.Equal(11, Regex.Matches(source, @"\[SettingProperty(Bool|Integer|Dropdown)\(").Count);
            Assert.DoesNotContain("GetBuiltInPresets", source);
        }

        private static string RepoRoot()
        {
            for (DirectoryInfo dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
            {
                if (File.Exists(Path.Combine(dir.FullName, "AutoTrader", "src", "AutoTrader.csproj")))
                    return dir.FullName;
            }
            throw new InvalidOperationException("repo root not found");
        }
    }
}
