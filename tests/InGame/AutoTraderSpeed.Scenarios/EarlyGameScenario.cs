using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using AutoTrader;
using AutoTrader.Config;
using AutoTrader.Report;
using AutoTrader.Trading;
using Helpers;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.GameMenus;
using TaleWorlds.CampaignSystem.GameState;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.ObjectSystem;
using TestRig.Harness.Fixtures;
using TestRig.Harness.Logic;

namespace AutoTraderSpeed.Scenarios
{
    /// <summary>
    /// autotrader.early-game: checks of the cash floor (docs/SPEC-CASH-FLOOR.md, section Verification). It reproduces
    /// an early-game party (little gold, 20 unmounted troops of tier 2-3 with a realistic wage bill, little food,
    /// sellable stock) in one town visit and runs the live <c>autotrader_town</c> option four times with the shipped
    /// default settings (a fresh <see cref="AutoTraderMcmSettings"/>) except DebugMode on, each from the same re-seeded state.
    /// The gold of A, B and C is derived after seeding from the floor C the API reports (<see cref="EarlyGameSeed"/>):
    /// A (short, loot + salt + pottery + 4 grain; gold below C by half of what salt and loot are expected to bring): ordinary
    /// sales cover the floor, so pottery stays held, no forced-sale chat line, food bought before any hardwood. B, the trap
    /// (only pottery + 4 grain, half of C in gold, enough pottery to reach 2C at falling prices): pottery is released, gold
    /// ends at 2C or more, exactly one "to cover wages" log line, a report line with reason SoldToCoverWages, food days at
    /// least 5, gold stays at or above C over two campaign days (the harness lets days pass). C (gold as A, 40 surplus food):
    /// observation plus no forced-sale line. D (50,000 gold, Comfortable, seeds as A): pottery
    /// held, no forced-sale line, no "[buy] Skip: cash floor" line other than the income rule's, at least one hardwood bought if the clan has income, else no hardwood and no riding mount (T-0789; the market is topped up to 20 hardwood first; restored with the town market).
    /// C is read from the first "cash floor: start W=.. F=.. C=.." line of each run's mod log (the in-run value). Per variant the
    /// scenario also logs gold, TotalWage, food days, the party delta and the verdict lines of every seeded stack.
    /// Gold, party items, troops, MCM values, purchase records and the town's gold, market and stash are restored in the
    /// finally block; the campaign is never saved.
    /// </summary>
    public sealed class EarlyGameScenario : IScenario
    {
        private const string TownOptionId = "autotrader_town";
        private const int TroopCount = 20;
        private const int GoldD = 50000;
        private const int HardwoodSeedCount = 20;
        private const int SupplyStep = 5;
        private const int MaxSupplySteps = 200;
        private const int ObservedDays = 2;
        private const string ForcedSaleMarker = "to cover wages";
        private const string CashFloorSkipMarker = "[buy] Skip: cash floor";
        private const string NoIncomeSkipMarker = "[buy] Skip: cash floor, without income";
        // The daily clan income the run read ("cash floor: start .. E=.. I=.. R=..").
        private static readonly Regex IncomeInFloorLine = new Regex(@"cash floor: start .*\bI=(\d+) R=", RegexOptions.CultureInvariant);

        private const int LootCount = 3;
        private const int TradeGoodCount = 15;
        private const int FoodSurplusCount = 40;
        private const int BaseGrainCount = 4;
        private const int RecordCount = 20;
        private const int MaxBlockLines = 30;
        private const int MaxLineLength = 240;

        private static readonly string[] LossGoodCandidates = { "pottery", "clay", "tools" };
        private static readonly string[] GainGoodCandidates = { "salt", "fur", "iron", "tools" };
        private static readonly string[] FoodSurplusCandidates = { "cheese", "butter", "fish", "meat" };
        private const string GrainId = "grain";

        // Longer than AutoTrader's 15-tick inventory display refresh: closing earlier breaks Gauntlet.
        private const int ScreenTicks = 30;
        private const double OpenTimeoutSeconds = 10;

        private const string FoundByKey = "Found by key: ";
        private const string CrashLogMarker = "[error] AutoTraderLogic.PerformAutoTrade";
        // The run's first floor line ("cash floor: start W=.."); a later "recomputed" line comes after it.
        private static readonly Regex CashFloorLine = new Regex(
            @"cash floor: (?:start )?W=(-?\d+) F=(-?\d+) C=(-?\d+) band=(\w+) gold=(-?\d+) foodDays=(-?\d+)", RegexOptions.CultureInvariant);
        // The release decision's floor ("cash floor: recomputed W=.."): the release loop stops at 2x this C, not the start C.
        private static readonly Regex CashFloorRecomputedLine = new Regex(
            @"cash floor: recomputed W=(-?\d+) F=(-?\d+) C=(-?\d+)", RegexOptions.CultureInvariant);
        private static readonly Regex BuyTransferLine = new Regex(@"Transfer of item (.+?) complete! \(Buy\)", RegexOptions.CultureInvariant);
        private static readonly Regex SummaryLine = new Regex(@"Trade: sold \d+[^\r\n]*", RegexOptions.CultureInvariant);

        public string Id => "autotrader.early-game";

        public IEnumerable<ScenarioStep> Run(IScenarioContext ctx)
        {
            ScenarioSettings settings = ScenarioSettings.Instance;
            ctx.Check("setup.mcm", settings != null, "AutoTraderMcmSettings.Instance != null", settings != null ? "ok" : "null");
            if (settings == null)
            {
                yield break;
            }

            TradeBehavior trade = Campaign.Current.GetCampaignBehavior<TradeBehavior>();
            ctx.Check("setup.trade-behavior", trade != null, "TradeBehavior registered", trade != null ? "ok" : "null");

            string recordProblem;
            PurchaseRecords records = PurchaseRecords.Open(out recordProblem);
            ctx.Check("setup.purchase-records", records != null, "vanilla purchase records reachable", records != null ? "ok" : recordProblem);

            SeedItems items = SeedItems.Pick();
            ctx.Check("setup.items", items.Missing == null, "all seed items found in MBObjectManager", items.Missing ?? items.Describe());
            if (trade == null || records == null || items.Missing != null)
            {
                yield break;
            }

            Settlement town = TownFixture.FindTown(s => s.OwnerClan != Clan.PlayerClan && TownFixture.IsAtPeaceWithPlayer(s));
            if (town == null)
            {
                throw new InvalidOperationException("no foreign town at peace with the player");
            }

            ctx.Log("trade town " + town.StringId + " (gold " + town.Town.Gold + ")");
            ctx.Log("mod log " + ModLogFile.Path);
            ctx.Log("seed items: " + items.Describe());

            TradeStateBackup backup = TradeStateBackup.Capture(town);
            ItemRoster townItems = new ItemRoster(town.ItemRoster);
            ItemRoster townStash = new ItemRoster(town.Stash);
            int townGold = town.Town.Gold;

            Dictionary<string, object> originalSettings = SettingsValues.Read(settings);
            FixedTroops troops = null;
            try
            {
                // Shipped defaults: every value of a fresh settings instance, then DebugMode on.
                Dictionary<string, object> defaults = SettingsValues.Defaults();
                string differing = SettingsValues.Describe(originalSettings, defaults);
                ctx.Log("settings: all values set to the defaults of a fresh AutoTraderMcmSettings, then DebugMode = true."
                    + " Values of the savegame's settings that differed (saved -> default): " + differing);
                SettingsValues.Write(settings, defaults);
                // R = S = C: these checks are about the cash floor C, and the trap takes it from CashFloorApi, which
                // returns R (T-0789). The uncovered-expense horizon is covered by the unit tests.
                settings.KeepUncoveredDays = 0;
                settings.DebugMode = true;
                AutoTraderMcmSettings.Apply();
                ctx.Log("effective: KeepWages " + settings.KeepWages + ", KeepFoodDays " + settings.KeepFoodDays
                    + ", KeepGrainsMax " + settings.KeepGrainsMax + ", NoLossSales " + settings.NoLossSales
                    + ", Resupply " + settings.Resupply + ", BuyGoods " + settings.BuyGoods + ", SellGoods " + settings.SellGoods
                    + ", SellUpToTier " + settings.SellUpToTier + ", SellArmor " + settings.SellArmor
                    + ", WeaponSellPolicy " + settings.WeaponSellPolicy.SelectedIndex + ", BuyWeapons " + settings.BuyWeapons
                    + ", BuyArmor " + settings.BuyArmor + ", MaxTotalCapacity " + settings.MaxTotalCapacity
                    + ", MinResaleProfit " + settings.MinResaleProfitGold + "/" + settings.MinResaleProfitPercent
                    + ", pricing " + (AutoTraderConfig.SimpleTradingAI ? "rumours" : "thresholds")
                    + " buy " + AutoTraderConfig.BuyThresholdValue + " sell " + AutoTraderConfig.SellThresholdValue);

                troops = FixedTroops.AddMidTier(TroopCount);
                ctx.Log("added " + troops.Added + " x " + troops.TroopId + " (tier " + (MBObjectManager.Instance.GetObject<CharacterObject>(troops.TroopId)?.Tier.ToString() ?? "?")
                    + ", exists in MBObjectManager: " + (MBObjectManager.Instance.GetObject<CharacterObject>(troops.TroopId) != null) + "), TotalWage " + MobileParty.MainParty.TotalWage + ", members " + MobileParty.MainParty.Party.NumberOfAllMembers
                    + ", capacity " + MobileParty.MainParty.InventoryCapacity);

                foreach (ScenarioStep step in TownFixture.EnterTown(town))
                {
                    yield return step;
                }

                MenuContext menu = Campaign.Current.CurrentMenuContext;
                GameMenuOption option = menu.GameMenu.MenuOptions.FirstOrDefault(o => o.IdString == TownOptionId);
                ctx.Log("menu option " + TownOptionId + (option != null ? " present" : " missing"));

                var results = new List<VariantResult>();
                foreach (Variant variant in new[]
                {
                    new Variant("a", null, false, false),
                    new Variant("b", null, false, true),
                    new Variant("c", null, true, false),
                    new Variant("d", GoldD, false, false)
                })
                {
                    var result = new VariantResult();
                    results.Add(result);
                    foreach (ScenarioStep step in RunVariant(ctx, variant, result, town, townItems, townStash, townGold, items, records, settings, trade, menu, option))
                    {
                        yield return step;
                    }
                }

                ctx.Log("early-game summary: " + string.Join(", ", results.Select(r => "variant " + r.Key.ToUpperInvariant() + (r.Completed ? " ran" : " did not run through"))));

                foreach (ScenarioStep step in TownFixture.LeaveTown())
                {
                    yield return step;
                }
            }
            finally
            {
                SettingsValues.Write(settings, originalSettings);
                AutoTraderMcmSettings.Apply();

                // Cancel an open screen first: Cancel resets the rosters to its own backup.
                TownFixture.LeaveTownNow();
                backup.RestoreAndCheck(ctx);
                if (troops != null)
                {
                    ctx.Log(troops.Remove());
                }
            }
        }

        private sealed class Variant
        {
            public readonly string Key;
            // Null: derived from the floor after seeding.
            public readonly int? FixedGold;
            public readonly bool FoodSurplus;
            public readonly bool Trap;

            public Variant(string key, int? fixedGold, bool foodSurplus, bool trap)
            {
                Key = key;
                FixedGold = fixedGold;
                FoodSurplus = foodSurplus;
                Trap = trap;
            }
        }

        private sealed class VariantResult
        {
            public string Key = string.Empty;
            public bool Completed;
        }

        private static IEnumerable<ScenarioStep> RunVariant(IScenarioContext ctx, Variant variant, VariantResult result, Settlement town,
            ItemRoster townItems, ItemRoster townStash, int townGold, SeedItems items, PurchaseRecords records,
            ScenarioSettings settings, TradeBehavior trade, MenuContext menu, GameMenuOption option)
        {
            string tag = "early." + variant.Key;
            result.Key = variant.Key;
            ctx.Log("===== variant " + variant.Key.ToUpperInvariant() + (variant.Trap ? ": trap (only pottery + grain), gold set to half of C after seeding"
                    : variant.FixedGold.HasValue ? ": gold " + variant.FixedGold.Value : ": short of C, the ordinary sales cover it")
                + (variant.FoodSurplus ? ", with food surplus" : ", no food surplus") + " =====");

            // The same starting state for every variant: town as captured, party cargo and gold re-seeded.
            ResetTown(town, townItems, townStash, townGold);
            int probeFloor;
            int gold = Seed(ctx, variant, town, items, records, out probeFloor);

            MobileParty party = MobileParty.MainParty;
            int wage = party.TotalWage;
            int reserve = settings.KeepWages * wage;
            int goldBefore = Hero.MainHero.Gold;
            int foodDaysBefore = party.GetNumDaysForFoodToLast();
            int potteryBefore = CountOf(items.LossGood);
            Dictionary<string, int> stacksBefore = SeedCounts(items);
            ctx.Log(tag + " before: gold " + goldBefore + ", TotalWage " + wage + ", wage reserve (KeepWages " + settings.KeepWages
                + " x TotalWage) " + reserve + ", CashFloorApi.CurrentCashFloorGold (town, before the run) " + probeFloor
                + ", food days " + foodDaysBefore + ", weight " + party.TotalWeightCarried + " of capacity " + party.InventoryCapacity
                + ", town gold " + town.Town.Gold);
            ctx.Log(tag + " stacks before: " + Describe(stacksBefore));
            int keepGrainDays = settings.KeepGrainDays;
            int grainDaysBefore = GrainDaysNow(items);
            if (!variant.FoodSurplus && grainDaysBefore >= keepGrainDays)
            {
                ctx.Log(tag + " NOTE: grain days " + grainDaysBefore + " are not below the grain reserve " + keepGrainDays + " although only " + BaseGrainCount
                    + " grain is seeded; the food-poor premise does not hold in this run");
            }

            InventorySnapshot before = InventorySnapshot.Capture(town);
            // By reference, not by count: the history is capped (TradeReportHistory.MaxReports), so the count stops growing.
            TradeRunReport newestBefore = trade.TradeReports.Count > 0 ? trade.TradeReports[0] : null;
            long logOffset = ModLogFile.Length();
            bool usable = option != null && option.GetConditionsHold(Game.Current, menu);
            if (usable)
            {
                option.RunConsequence(menu);
            }
            else
            {
                ctx.Log(tag + " menu option unusable, trading through TradeBehavior.AutoTradeGoodsConsequence");
                trade.AutoTradeGoodsConsequence(null);
            }

            yield return ScenarioStep.Until(() => ScreenFixture.IsInventoryOpen || HasCrashSince(logOffset), OpenTimeoutSeconds,
                "inventory screen open or '" + CrashLogMarker + "' logged");

            bool opened = ScreenFixture.IsInventoryOpen;
            ctx.Log(tag + " screen " + (opened ? "opened" : "did not open") + ", crash marker " + (HasCrashSince(logOffset) ? "found" : "none"));
            if (opened)
            {
                yield return ScenarioStep.Ticks(ScreenTicks);
                foreach (ScenarioStep step in ScreenFixture.CloseInventory(false))
                {
                    yield return step;
                }
            }

            bool closed = !ScreenFixture.IsInventoryOpen;
            InventorySnapshot after = InventorySnapshot.Capture(town);
            string log = ModLogFile.ReadSince(logOffset);

            IReadOnlyDictionary<string, int> delta = SnapshotDiff.CountDelta(before.PartyItems, after.PartyItems);
            Dictionary<string, int> stacksAfter = SeedCounts(items);
            int goldAfter = Hero.MainHero.Gold;
            int foodDaysAfter = party.GetNumDaysForFoodToLast();
            // The food check follows SPEC-GRAIN-RESERVE: the reserve is grain days (KeepGrainDays), not all food.
            int grainDaysAfter = GrainDaysNow(items);
            int potteryAfter = CountOf(items.LossGood);
            ctx.Log(tag + " after: gold " + goldAfter + " (delta " + (goldAfter - goldBefore) + "), TotalWage " + party.TotalWage
                + ", food days " + foodDaysAfter + " (before " + foodDaysBefore + "), grain days " + grainDaysAfter + " (before " + grainDaysBefore + ")"
                + ", town gold " + town.Town.Gold + " (delta " + (town.Town.Gold - before.TownGold) + ")");
            ctx.Log(tag + " stacks after: " + Describe(stacksAfter));
            ctx.Log(tag + " party delta (sold -, bought +): " + DeltaText.Describe(delta));
            Match summary = SummaryLine.Match(log);
            ctx.Log(tag + " mod summary line: " + (summary.Success ? summary.Value.Trim() : "none"));

            foreach (KeyValuePair<string, ItemObject> seed in items.All())
            {
                LogVerdicts(ctx, tag, seed.Key, seed.Value, log);
            }

            // C as the run computed it: the first cash floor line of this run's log (authoritative, the API may differ slightly).
            Match floor = CashFloorLine.Match(log);
            int runFloor = floor.Success ? int.Parse(floor.Groups[3].Value) : -1;
            // The decision C: the last recomputed line of this run if there is one, else the start C.
            MatchCollection recomputed = CashFloorRecomputedLine.Matches(log);
            int decisionFloor = recomputed.Count > 0 ? int.Parse(recomputed[recomputed.Count - 1].Groups[3].Value) : runFloor;
            ctx.Log(tag + " decision C (recomputed line if present, else start C): " + decisionFloor);
            ctx.Log(tag + " cash floor line of the run: " + (floor.Success ? floor.Value : "none")
                + "; CashFloorApi before the run " + probeFloor + "; first W/F/C: " + (floor.Success ? floor.Groups[1].Value + "/" + floor.Groups[2].Value + "/" + floor.Groups[3].Value : "n/a"));

            int forcedLines = CountLines(log, ForcedSaleMarker);
            List<string> boughtNames = BuyTransferLine.Matches(log).Cast<Match>().Select(m => m.Groups[1].Value).ToList();
            ctx.Log(tag + " bought in log order: " + (boughtNames.Count == 0 ? "none" : string.Join(", ", boughtNames))
                + "; lines containing '" + ForcedSaleMarker + "': " + forcedLines);

            ctx.Check(tag + ".run-completed", opened && closed, "scenario ran through (screen opened and closed)",
                "opened " + opened + ", closed " + closed + ", gold " + goldBefore + " -> " + goldAfter);
            result.Completed = opened && closed;
            ctx.Check(tag + ".cash-floor-line", floor.Success && runFloor > 0, "the run's log holds 'cash floor: start W=.. F=.. C=..' with C > 0",
                floor.Success ? "C=" + runFloor : "no such line since the run's offset");

            switch (variant.Key)
            {
                case "a":
                    CheckShortAtStart(ctx, tag, runFloor, goldBefore);
                    CheckHeld(ctx, tag, items, potteryBefore, potteryAfter);
                    ctx.Check(tag + ".no-forced-sale", forcedLines == 0, "no log line containing '" + ForcedSaleMarker + "'", forcedLines + " line(s)");
                    CheckFoodBeforeHardwood(ctx, tag, boughtNames, grainDaysAfter, keepGrainDays);
                    break;

                case "b":
                    foreach (ScenarioStep step in CheckTrap(ctx, tag, items, trade, newestBefore, runFloor, decisionFloor, goldBefore, goldAfter,
                        potteryBefore, potteryAfter, grainDaysAfter, keepGrainDays, forcedLines, party, log))
                    {
                        yield return step;
                    }
                    break;

                case "c":
                    CheckShortAtStart(ctx, tag, runFloor, goldBefore);
                    ctx.Check(tag + ".no-forced-sale", forcedLines == 0, "no log line containing '" + ForcedSaleMarker + "'", forcedLines + " line(s)");
                    break;

                case "d":
                    CheckNotReleased(ctx, tag, items, log, potteryBefore, potteryAfter);
                    ctx.Check(tag + ".no-forced-sale", forcedLines == 0, "no log line containing '" + ForcedSaleMarker + "'", forcedLines + " line(s)");
                    int incomeSkips = CountLines(log, NoIncomeSkipMarker);
                    int skips = CountLines(log, CashFloorSkipMarker) - incomeSkips;
                    ctx.Check(tag + ".no-cash-floor-skips", skips == 0, "no '" + CashFloorSkipMarker + "' line in this run's log besides the income rule", skips + " line(s)");
                    Match income = IncomeInFloorLine.Match(log);
                    HashSet<string> purposeNames = PurposeNames(items);
                    List<string> purpose = boughtNames.Where(purposeNames.Contains).ToList();
                    // The market was seeded with hardwood (Seed), and AT targets 100 hardwood at stock 0, so hardwood must be bought;
                    // a riding mount bought in addition is fine, but no longer enough on its own.
                    string hardwoodName = HardwoodName();
                    int hardwoodBought = hardwoodName == null ? 0 : boughtNames.Count(n => n == hardwoodName);
                    if (income.Success && int.Parse(income.Groups[1].Value) == 0)
                    {
                        ctx.Check(tag + ".no-comfort-buys-without-income", purpose.Count == 0 && incomeSkips > 0,
                            "clan income 0: no hardwood and no riding mount bought, and the log says why",
                            "purpose buys: " + (purpose.Count == 0 ? "none" : string.Join(", ", purpose)) + "; '" + NoIncomeSkipMarker + "' lines " + incomeSkips);
                        break;
                    }

                    ctx.Check(tag + ".purpose-buys-unchanged", hardwoodBought > 0,
                        "at least one hardwood bought (market seeded with " + HardwoodSeedCount + " hardwood, Comfortable band; a riding mount in addition is fine)",
                        hardwoodBought == 0
                            ? "no hardwood bought; purpose buys: " + (purpose.Count == 0 ? "none" : string.Join(", ", purpose.GroupBy(n => n).Select(g => g.Key + " x" + g.Count())))
                            : "hardwood x" + hardwoodBought + "; purpose buys: " + string.Join(", ", purpose.GroupBy(n => n).Select(g => g.Key + " x" + g.Count())));
                    break;
            }
        }

        // The premise of A, B and C: the run starts below C, so only its sales can lift it above.
        private static void CheckShortAtStart(IScenarioContext ctx, string tag, int floor, int goldBefore)
        {
            ctx.Check(tag + ".premise", floor > 0 && goldBefore < floor, "gold at the start (" + goldBefore + ") below the run's C",
                "gold " + goldBefore + ", C " + floor);
        }

        private static void CheckHeld(IScenarioContext ctx, string tag, SeedItems items, int before, int after)
        {
            ctx.Check(tag + ".pottery-held", after == before, items.LossGood.StringId + " stays held (count " + before + " unchanged)", before + " -> " + after);
        }

        // Above 2C the cash floor changes nothing: no unit of the loss good leaves for the wages and no release pass runs.
        // Normal market sales (the loss-floor rule, price logic) are allowed; the count may fall, and the actual text says
        // which [sell] lines of the run took the units.
        private static void CheckNotReleased(IScenarioContext ctx, string tag, SeedItems items, string log, int before, int after)
        {
            string name = items.LossGood.Name.ToString();
            List<string> sells = log.Split('\n').Where(l => l.IndexOf("[sell] " + name, StringComparison.Ordinal) >= 0).Select(l => l.Trim()).ToList();
            int forced = sells.Count(l => l.IndexOf("reason=SoldToCoverWages", StringComparison.Ordinal) >= 0);
            int releases = CountLines(log, "[floor] release start");
            ctx.Check(tag + ".pottery-held", forced == 0 && releases == 0,
                "no " + items.LossGood.StringId + " sold for the wages (reason SoldToCoverWages) and no cash-floor release; normal market sales are allowed",
                items.LossGood.StringId + " " + before + " -> " + after + "; wage sales " + forced + ", release passes " + releases
                + "; [sell] lines: " + (sells.Count == 0 ? "none" : string.Join(" | ", sells.ToArray())));
        }

        // Food before hardwood: the first food purchase in the mod log comes before the first hardwood purchase (or no hardwood
        // is bought), and grain days after are at least KeepGrainDays or a food item was bought. Evidence: the buy order is logged.
        private static void CheckFoodBeforeHardwood(IScenarioContext ctx, string tag, List<string> bought, int grainDaysAfter, int keepGrainDays)
        {
            HashSet<string> food = FoodNames();
            string hardwood = HardwoodName();
            int firstFood = bought.FindIndex(food.Contains);
            int firstHardwood = hardwood == null ? -1 : bought.FindIndex(n => n == hardwood);
            bool foodFirst = firstFood >= 0 && (firstHardwood < 0 || firstFood < firstHardwood);
            bool enough = grainDaysAfter >= keepGrainDays || firstFood >= 0;
            ctx.Check(tag + ".food-before-hardwood", foodFirst && enough,
                "first food purchase (index >= 0) before the first hardwood purchase (or none), and grain days after >= KeepGrainDays (" + keepGrainDays + ") or food bought",
                "first food index " + firstFood + (firstFood >= 0 ? " (" + bought[firstFood] + ")" : "") + ", first hardwood index " + firstHardwood
                + ", grain days after " + grainDaysAfter + ", order: " + (bought.Count == 0 ? "no purchases" : string.Join(", ", bought)));
        }

        // The release pass stops at 2C (SPEC-CASH-FLOOR rule 1). The last buy pass runs after it: reserve food may use the normal
        // gold, every other buy only the gold above 2C (V-neu1, CashFloor.AllowedAfterRelease). So the gold after the run is 2C
        // minus the reserve food at worst: whether it stays above 2C depends only on how far the last released unit overshoots.
        // Checked: the release stop is at 2C or more, every other buy after it leaves gold >= 2C, and the gold after the run
        // plus the reserve food is at 2C or more.
        private static void CheckGoldAt2C(IScenarioContext ctx, string tag, int decisionFloor, int goldAfter, string log)
        {
            AfterReleaseGold r = AfterReleaseGold.Read(log, decisionFloor);
            int twoC = 2 * decisionFloor;
            ctx.Check(tag + ".gold-at-2c", r.Holds(decisionFloor, goldAfter),
                "release stop at gold >= 2C of the decision (C " + decisionFloor + " -> " + twoC + "), every buy after it other than reserve food ("
                + string.Join("/", AfterReleaseGold.ReserveFoodReasons) + ") leaves gold >= 2C, gold after the run + the reserve food >= 2C",
                (r.StopGold >= 0 ? "release stop gold " + r.StopGold : "no release stop line") + ", reserve food after it " + r.ReserveFood
                + ", other buys after it " + r.OtherBuys + ", gold after " + goldAfter
                + (r.BelowTwoC.Count == 0 ? "" : ", buys below 2C: " + string.Join(" | ", r.BelowTwoC)));
        }

        // The trap: the release pass sells pottery, the run ends at 2C or more, one chat line, a SoldToCoverWages report line,
        // food covered, and the gold survives ObservedDays campaign days (wages are paid at the daily tick).
        private static IEnumerable<ScenarioStep> CheckTrap(IScenarioContext ctx, string tag, SeedItems items, TradeBehavior trade, TradeRunReport newestBefore,
            int floor, int decisionFloor, int goldBefore, int goldAfter, int potteryBefore, int potteryAfter, int grainDaysAfter, int keepGrainDays, int forcedLines, MobileParty party,
            string log)
        {
            CheckShortAtStart(ctx, tag, floor, goldBefore);
            ctx.Check(tag + ".pottery-released", potteryAfter < potteryBefore, items.LossGood.StringId + " released at least partly (count falls)",
                potteryBefore + " -> " + potteryAfter);
            CheckGoldAt2C(ctx, tag, decisionFloor, goldAfter, log);
            ctx.Check(tag + ".one-forced-sale-line", forcedLines == 1, "exactly one log line containing '" + ForcedSaleMarker + "'", forcedLines + " line(s)");

            TradeRunReport newest = trade.TradeReports.Count > 0 && !ReferenceEquals(trade.TradeReports[0], newestBefore) ? trade.TradeReports[0] : null;
            int reasonLines = newest == null ? 0 : newest.Lines.Count(l => l.Action == ReportAction.Sold && l.Reason == ReportReason.SoldToCoverWages);
            ctx.Check(tag + ".report-reason", reasonLines > 0, "the new report (a report newer than the one from before the run) has a Sold line with reason SoldToCoverWages",
                newest == null ? "no new report (history " + trade.TradeReports.Count + ")" : reasonLines + " such line(s) of " + newest.Lines.Count + ", reasons: "
                + string.Join(", ", newest.Lines.Where(l => l.Action == ReportAction.Sold).Select(l => l.ItemName + "=" + l.Reason)));
            ctx.Check(tag + ".food-days", grainDaysAfter >= keepGrainDays, "grain days after >= KeepGrainDays (" + keepGrainDays + "; SPEC-GRAIN-RESERVE)", "grain days after " + grainDaysAfter);

            // Observed days: let ObservedDays day changes pass (Days(1) each, the daily tick pays the wages) and take the lowest gold.
            int minGold = goldAfter;
            var samples = new List<int> { goldAfter };
            for (int day = 0; day < ObservedDays; day++)
            {
                yield return ScenarioStep.Days(1);
                int now = Hero.MainHero.Gold;
                samples.Add(now);
                minGold = Math.Min(minGold, now);
            }
            ctx.Check(tag + ".gold-holds", decisionFloor > 0 && minGold >= decisionFloor,
                "gold >= decision C (" + decisionFloor + ") after the run and after each of " + ObservedDays + " campaign days (method: Days steps, daily wages paid)",
                "gold samples " + string.Join(" -> ", samples) + ", TotalWage " + party.TotalWage + ", minimum " + minGold);
        }

        private static HashSet<string> FoodNames()
        {
            return new HashSet<string>(MBObjectManager.Instance.GetObjectTypeList<ItemObject>().Where(i => i.IsFood).Select(i => i.Name.ToString()), StringComparer.Ordinal);
        }

        private static string HardwoodName()
        {
            ItemObject hardwood = MBObjectManager.Instance.GetObject<ItemObject>("hardwood");
            return hardwood == null ? null : hardwood.Name.ToString();
        }

        private static HashSet<string> PurposeNames(SeedItems items)
        {
            var names = new HashSet<string>(MBObjectManager.Instance.GetObjectTypeList<ItemObject>()
                .Where(i => i.ItemType == ItemObject.ItemTypeEnum.Horse && i.IsMountable).Select(i => i.Name.ToString()), StringComparer.Ordinal);
            string hardwood = HardwoodName();
            if (hardwood != null)
            {
                names.Add(hardwood);
            }
            return names;
        }

        private static int CountLines(string log, string marker)
        {
            return log.Split('\n').Count(l => l.IndexOf(marker, StringComparison.Ordinal) >= 0);
        }

        // Days the grain alone lasts (FoodReserve.GrainDays, daily use = -FoodChange), as the mod figures the reserve.
        private static int GrainDaysNow(SeedItems items)
        {
            return FoodReserve.GrainDays(CountOf(items.Grain), -MobileParty.MainParty.FoodChange);
        }

        private static int CountOf(ItemObject item)
        {
            ItemRoster cargo = MobileParty.MainParty.ItemRoster;
            int sum = 0;
            for (int i = 0; i < cargo.Count; i++)
            {
                ItemRosterElement element = cargo.GetElementCopyAtIndex(i);
                if (element.EquipmentElement.Item == item)
                {
                    sum += element.Amount;
                }
            }
            return sum;
        }

        // Verdict lines of every pass over this stack: the block that starts at "Found by key: <name> == <key>" and
        // ends at the next such line or section marker.
        private static void LogVerdicts(IScenarioContext ctx, string tag, string role, ItemObject item, string log)
        {
            string key = StackKey.Of(item.StringId, null, false);
            string[] lines = log.Split('\n');
            int blocks = 0;
            for (int i = 0; i < lines.Length; i++)
            {
                if (lines[i].IndexOf(FoundByKey, StringComparison.Ordinal) < 0 || !lines[i].TrimEnd().EndsWith("== " + key, StringComparison.Ordinal))
                {
                    continue;
                }

                blocks++;
                ctx.Log(tag + " verdict [" + role + " " + item.StringId + "] block " + blocks + ":");
                int shown = 0;
                for (int j = i + 1; j < lines.Length && shown < MaxBlockLines; j++)
                {
                    string line = lines[j].Trim();
                    if (line.IndexOf(FoundByKey, StringComparison.Ordinal) >= 0 || line.StartsWith("#####", StringComparison.Ordinal))
                    {
                        break;
                    }

                    if (line.Length > 0)
                    {
                        ctx.Log("    " + (line.Length > MaxLineLength ? line.Substring(0, MaxLineLength) + "..." : line));
                        shown++;
                    }
                }
            }

            if (blocks == 0)
            {
                ctx.Log(tag + " verdict [" + role + " " + item.StringId + "]: no '" + FoundByKey + "' block for key " + key + " in the run's log");
            }
        }

        private static bool HasCrashSince(long logOffset)
        {
            return ModLogFile.ReadSince(logOffset).IndexOf(CrashLogMarker, StringComparison.Ordinal) >= 0;
        }

        private static void ResetTown(Settlement town, ItemRoster market, ItemRoster stash, int gold)
        {
            town.ItemRoster.Clear();
            town.ItemRoster.Add(market);
            town.Stash.Clear();
            town.Stash.Add(stash);
            town.Town.ChangeGold(gold - town.Town.Gold);
        }

        // Seeds the party for a variant; returns the gold set. Unless the variant fixes it, the gold is set AFTER seeding from
        // the cash floor the API reports in town (probeFloor); the trap (only pottery + grain, no loot, no salt) then gets as
        // much pottery as the release needs to reach 2C.
        private static int Seed(IScenarioContext ctx, Variant variant, Settlement town, SeedItems items, PurchaseRecords records, out int probeFloor)
        {
            ItemRoster cargo = MobileParty.MainParty.ItemRoster;

            // Everything but animals out (they carry the cargo quota): food from the savegame would hide the low food days.
            var goods = new List<KeyValuePair<EquipmentElement, int>>();
            for (int i = 0; i < cargo.Count; i++)
            {
                ItemRosterElement element = cargo.GetElementCopyAtIndex(i);
                if (element.EquipmentElement.Item != null && !element.EquipmentElement.Item.IsAnimal)
                {
                    goods.Add(new KeyValuePair<EquipmentElement, int>(element.EquipmentElement, element.Amount));
                }
            }
            foreach (KeyValuePair<EquipmentElement, int> good in goods)
            {
                cargo.AddToCounts(good.Key, -good.Value);
            }

            cargo.AddToCounts(items.Grain, BaseGrainCount);
            if (variant.FoodSurplus)
            {
                cargo.AddToCounts(items.FoodSurplus, FoodSurplusCount);
            }
            cargo.AddToCounts(items.LossGood, TradeGoodCount);
            if (!variant.Trap)
            {
                cargo.AddToCounts(items.GainGood, TradeGoodCount);
                foreach (ItemObject loot in items.Loot)
                {
                    cargo.AddToCounts(loot, LootCount);
                    records.Put(loot, null);
                }
            }

            // A dear market would rightly sell the loss good at once. How dear it is depends on what ran before,
            // so supply is added until the price is back at the item value.
            for (int step = 0; step < MaxSupplySteps && LocalPrice(town, items.LossGood) > items.LossGood.Value; step++)
            {
                town.ItemRoster.AddToCounts(items.LossGood, SupplyStep);
            }

            int lossPrice = LocalPrice(town, items.LossGood);
            int gainPrice = LocalPrice(town, items.GainGood);
            int lossAverage = lossPrice + Math.Max(10, lossPrice / 2);
            int gainAverage = Math.Max(1, gainPrice / 2);
            records.Set(items.LossGood, lossAverage, RecordCount);
            records.Set(items.GainGood, gainAverage, RecordCount);
            ctx.Log("seeded: " + items.LossGood.StringId + " local price " + lossPrice + ", purchase record average " + lossAverage
                + " (above); " + (variant.Trap ? "no " + items.GainGood.StringId + " and no loot (trap)"
                    : items.GainGood.StringId + " local price " + gainPrice + ", purchase record average " + gainAverage
                    + " (below); no records for " + string.Join(", ", items.Loot.Select(l => l.StringId))));

            // Variant D checks that AT still buys for its purpose; that needs hardwood on offer, which random market stock
            // does not guarantee. Added to the town market only; TradeStateBackup (captured before any seeding) restores it.
            if (variant.Key == "d")
            {
                int stock = MarketCount(town, DefaultItems.HardWood);
                int missing = HardwoodSeedCount - stock;
                if (missing > 0)
                {
                    town.ItemRoster.AddToCounts(DefaultItems.HardWood, missing);
                }
                ctx.Log("seeded market: " + DefaultItems.HardWood.StringId + " stock " + stock + (missing > 0 ? " + " + missing + " added" : " (enough, nothing added)")
                    + " -> " + MarketCount(town, DefaultItems.HardWood) + " in " + town.StringId);
            }

            // The floor with the seeded food and the real wage bill; the in-run value (cash floor log line) decides the checks.
            probeFloor = CashFloorApi.CurrentCashFloorGold;
            int gold;
            if (variant.Trap)
            {
                gold = Math.Max(1, probeFloor / 2);
                int units = EarlyGameSeed.TrapUnits(probeFloor, gold, lossPrice, TradeGoodCount);
                cargo.AddToCounts(items.LossGood, units - TradeGoodCount);
                // The record covers every unit, so the whole stack stays above the market price for the normal sell pass.
                records.Set(items.LossGood, lossAverage, Math.Max(RecordCount, units));
                ctx.Log("seeded trap: " + units + " " + items.LossGood.StringId + " for C " + probeFloor + " and gold " + gold);
            }
            else if (variant.FixedGold.HasValue)
            {
                gold = variant.FixedGold.Value;
            }
            else
            {
                // What the sell pass takes without the cash floor: the below-record good and the loot (surplus food not counted).
                int sales = LocalPrice(town, items.GainGood) * TradeGoodCount + items.Loot.Sum(l => LocalPrice(town, l) * LootCount);
                gold = EarlyGameSeed.ShortGold(probeFloor, sales);
                ctx.Log("seeded short: gold " + gold + " for C " + probeFloor + " and about " + sales + " from ordinary sales");
            }

            Hero.MainHero.ChangeHeroGold(gold - Hero.MainHero.Gold);
            return gold;
        }

        private static int MarketCount(Settlement town, ItemObject item)
        {
            int sum = 0;
            ItemRoster market = town.ItemRoster;
            for (int i = 0; i < market.Count; i++)
            {
                ItemRosterElement element = market.GetElementCopyAtIndex(i);
                if (element.EquipmentElement.Item == item)
                {
                    sum += element.Amount;
                }
            }
            return sum;
        }

        private static int LocalPrice(Settlement town, ItemObject item)
        {
            return town.Town.GetItemPrice(new EquipmentElement(item), MobileParty.MainParty, true);
        }

        private static Dictionary<string, int> SeedCounts(SeedItems items)
        {
            var counts = new Dictionary<string, int>(StringComparer.Ordinal);
            ItemRoster cargo = MobileParty.MainParty.ItemRoster;
            foreach (KeyValuePair<string, ItemObject> seed in items.All())
            {
                int sum = 0;
                for (int i = 0; i < cargo.Count; i++)
                {
                    ItemRosterElement element = cargo.GetElementCopyAtIndex(i);
                    if (element.EquipmentElement.Item == seed.Value)
                    {
                        sum += element.Amount;
                    }
                }
                counts[seed.Key + ":" + seed.Value.StringId] = sum;
            }
            return counts;
        }

        private static string Describe(Dictionary<string, int> counts)
        {
            return string.Join(", ", counts.Select(p => p.Key + "=" + p.Value));
        }

        private sealed class SeedItems
        {
            public ItemObject Grain;
            public ItemObject FoodSurplus;
            public ItemObject LossGood;
            public ItemObject GainGood;
            public List<ItemObject> Loot = new List<ItemObject>();
            public string Missing;

            public IEnumerable<KeyValuePair<string, ItemObject>> All()
            {
                yield return new KeyValuePair<string, ItemObject>("grain", Grain);
                yield return new KeyValuePair<string, ItemObject>("food-surplus", FoodSurplus);
                yield return new KeyValuePair<string, ItemObject>("above-record", LossGood);
                yield return new KeyValuePair<string, ItemObject>("below-record", GainGood);
                foreach (ItemObject loot in Loot)
                {
                    yield return new KeyValuePair<string, ItemObject>("loot-" + loot.ItemType, loot);
                }
            }

            public string Describe()
            {
                return string.Join(", ", All().Select(p => p.Key + "=" + p.Value.StringId + " (tier " + p.Value.Tier + ", value " + p.Value.Value + ")"));
            }

            public static SeedItems Pick()
            {
                var items = new SeedItems();
                items.Grain = Find(new[] { GrainId });
                items.FoodSurplus = Find(FoodSurplusCandidates);
                items.LossGood = Find(LossGoodCandidates);
                items.GainGood = Find(GainGoodCandidates.Where(id => items.LossGood == null || id != items.LossGood.StringId).ToArray());

                foreach (ItemObject.ItemTypeEnum type in new[]
                {
                    ItemObject.ItemTypeEnum.OneHandedWeapon, ItemObject.ItemTypeEnum.Polearm,
                    ItemObject.ItemTypeEnum.BodyArmor, ItemObject.ItemTypeEnum.HeadArmor
                })
                {
                    ItemObject loot = MBObjectManager.Instance.GetObjectTypeList<ItemObject>()
                        .Where(i => i.ItemType == type && i.Tier <= ItemObject.ItemTiers.Tier2 && i.Value > 0
                            // Vanilla swords and polearms are built from crafting templates (IsCraftedWeapon is true
                            // for them too), so only the player's own smithing is left out (rig job 20261215-150556-d50e).
                            && !i.NotMerchandise && !i.IsCraftedByPlayer)
                        .OrderBy(i => i.StringId, StringComparer.Ordinal)
                        .FirstOrDefault();
                    if (loot == null)
                    {
                        items.Missing = "no tier 1/2 item of type " + type;
                        return items;
                    }
                    items.Loot.Add(loot);
                }

                if (items.Grain == null || items.FoodSurplus == null || items.LossGood == null || items.GainGood == null)
                {
                    items.Missing = "grain " + Name(items.Grain) + ", food surplus " + Name(items.FoodSurplus) + ", loss good "
                        + Name(items.LossGood) + ", gain good " + Name(items.GainGood);
                }
                return items;
            }

            private static string Name(ItemObject item)
            {
                return item == null ? "not found" : item.StringId;
            }

            private static ItemObject Find(string[] candidates)
            {
                foreach (string id in candidates)
                {
                    ItemObject item = MBObjectManager.Instance.GetObject<ItemObject>(id);
                    if (item != null)
                    {
                        return item;
                    }
                }
                return null;
            }
        }

        /// <summary>
        /// Every value a run depends on, by name: the settings page (int/bool/dropdown), AutoTraderSpeed.json and the
        /// scenario-only threshold and known prices switches.
        /// </summary>
        internal static class SettingsValues
        {
            public static Dictionary<string, object> Read(ScenarioSettings source)
            {
                Dictionary<string, object> values = Read(source.Menu, AutoTraderTuning.Current);
                values["PricingMode"] = source.PricingMode.SelectedIndex;
                values["BuyThreshold"] = source.BuyThreshold;
                values["SellThreshold"] = source.SellThreshold;
                values["OnlyKnownPrices"] = source.OnlyKnownPrices;
                return values;
            }

            public static Dictionary<string, object> Defaults()
            {
                Dictionary<string, object> values = Read(new AutoTraderMcmSettings(), new AutoTraderTuning());
                values["PricingMode"] = 0;
                values["BuyThreshold"] = 90;
                values["SellThreshold"] = 100;
                values["OnlyKnownPrices"] = true;
                return values;
            }

            public static void Write(ScenarioSettings target, Dictionary<string, object> values)
            {
                foreach (PropertyInfo p in Properties())
                {
                    object value;
                    if (!values.TryGetValue(p.Name, out value))
                    {
                        continue;
                    }

                    if (IsDropdown(p))
                    {
                        object dropdown = p.GetValue(target.Menu, null);
                        dropdown.GetType().GetProperty("SelectedIndex").SetValue(dropdown, value, null);
                    }
                    else
                    {
                        p.SetValue(target.Menu, value, null);
                    }
                }

                foreach (PropertyInfo p in FileProperties())
                {
                    object value;
                    if (values.TryGetValue(p.Name, out value))
                    {
                        p.SetValue(AutoTraderTuning.Current, value, null);
                    }
                }

                target.PricingMode.SelectedIndex = (int)values["PricingMode"];
                target.BuyThreshold = (int)values["BuyThreshold"];
                target.SellThreshold = (int)values["SellThreshold"];
                target.OnlyKnownPrices = (bool)values["OnlyKnownPrices"];
            }

            private static Dictionary<string, object> Read(AutoTraderMcmSettings menu, AutoTraderTuning file)
            {
                var values = new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (PropertyInfo p in Properties())
                {
                    object value = p.GetValue(menu, null);
                    values[p.Name] = IsDropdown(p) ? (object)DropdownIndex(value) : value;
                }

                foreach (PropertyInfo p in FileProperties())
                {
                    values[p.Name] = p.GetValue(file, null);
                }

                return values;
            }

            private static IEnumerable<PropertyInfo> FileProperties()
            {
                return typeof(AutoTraderTuning).GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly)
                    .Where(p => p.CanRead && p.CanWrite && (p.PropertyType == typeof(int) || p.PropertyType == typeof(bool)));
            }

            public static string Describe(Dictionary<string, object> saved, Dictionary<string, object> defaults)
            {
                string text = string.Join(", ", defaults.Where(d => !Equals(saved[d.Key], d.Value))
                    .Select(d => d.Key + " " + saved[d.Key] + " -> " + d.Value));
                return text.Length == 0 ? "none" : text;
            }

            private static IEnumerable<PropertyInfo> Properties()
            {
                return typeof(AutoTraderMcmSettings).GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly)
                    .Where(p => p.CanRead && p.CanWrite && p.GetIndexParameters().Length == 0
                        && (p.PropertyType == typeof(int) || p.PropertyType == typeof(bool) || IsDropdown(p)));
            }

            private static bool IsDropdown(PropertyInfo p)
            {
                return p.PropertyType.IsGenericType && p.PropertyType.Name.StartsWith("Dropdown", StringComparison.Ordinal);
            }

            private static int DropdownIndex(object dropdown)
            {
                return (int)dropdown.GetType().GetProperty("SelectedIndex").GetValue(dropdown, null);
            }
        }
    }
}
