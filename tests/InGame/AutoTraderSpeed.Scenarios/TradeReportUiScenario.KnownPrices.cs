using System;
using System.Collections.Generic;
using System.Linq;
using AutoTrader;
using AutoTrader.Report;
using AutoTrader.Trading;
using AutoTrader.UI;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Localization;
using TestRig.Harness;
using TestRig.Harness.Logic;
using TestRig.Harness.Fixtures;

namespace AutoTraderSpeed.Scenarios
{
    // T-0743: other towns' prices come only from the game's trade rumours. Three runs in the same town: before the
    // second town was visited, after it (its prices are rumoured now), and with the switch off.
    public sealed partial class TradeReportUiScenario
    {
        private static string SourceLine(ItemObject item, string source)
        {
            return "item=" + item.Name + " source=" + source;
        }

        private const int NearbyTownsScanIndex = 0;
        private const int WidestSearchRadius = 999;
        private const int HintTicks = 30;
        // Few units in the town keep its price above the item value, so the run sells whatever ran before.
        private const int ScarceTownStock = 2;
        // The runs before drain the town's purse; a town that cannot pay buys nothing.
        private const int RichTownGold = 100000;

        private static IEnumerable<ScenarioStep> KnownPricesPhase(IScenarioContext ctx, TradeBehavior trade,
            ScenarioSettings settings, Settlement town, ItemObject surplus, List<TradeRunReport> history)
        {
            bool originalKnown = settings.OnlyKnownPrices;
            int originalScan = settings.ScanMode.SelectedIndex;
            int originalRadius = settings.SearchRadius;
            // Later scenarios use the same town: its stock goes back to what it was.
            int townStock = town.ItemRoster.GetItemNumber(surplus);
            void ReadyMarket()
            {
                town.ItemRoster.AddToCounts(surplus, ScarceTownStock - town.ItemRoster.GetItemNumber(surplus));
                town.Town.ChangeGold(RichTownGold - town.Town.Gold);
            }
            try
            {
                Settlement other = TownFixture.FindTown(s => s != town && s.OwnerClan != Clan.PlayerClan
                    && TownFixture.IsAtPeaceWithPlayer(s));
                ctx.Check("known.second-town", other != null, "a second foreign town at peace", other != null ? other.StringId : "none");
                if (other == null)
                {
                    yield break;
                }

                settings.OnlyKnownPrices = true;
                settings.ScanMode.SelectedIndex = NearbyTownsScanIndex;
                settings.SearchRadius = WidestSearchRadius;
                AutoTraderMcmSettings.Apply();

                // ---- A. before the visit: only towns with a rumour, else the note ----
                Dictionary<string, TradeRumor> before = RumorsByTownName(surplus, town);
                ReadyMarket();
                KnownRun first = new KnownRun();
                foreach (ScenarioStep step in EntryRun(settings, town, surplus, history, first))
                {
                    yield return step;
                }
                if (first.Sold == null)
                {
                    ctx.Check("known.before-sold-line", false, "a sold line for " + surplus.StringId, "none");
                    yield break;
                }
                string note = new TextObject(ReportTexts.NoKnownPrice).ToString();
                // Without this the no-known-price case would be skipped unnoticed.
                ctx.Check("known.before-unknown", before.Count == 0, "no rumour for " + surplus.StringId + " before the visit",
                    before.Count + " towns");
                if (before.Count == 0)
                {
                    ctx.Check("known.before-note", first.Sold.NearbyBest.Count == 0 && (first.Sold.ReasonDetail ?? "").Contains(note),
                        "no rumour: no nearby price and the note '" + note + "'",
                        first.Sold.NearbyBest.Count + " prices, detail '" + first.Sold.ReasonDetail + "'");
                    ctx.Check("known.before-item-value", first.Log.Contains(SourceLine(surplus, "item-value")),
                        "proof line: item value used", first.Log.Contains(SourceLine(surplus, "item-value")) ? "found" : "missing");
                }
                else
                {
                    CheckOnlyRumored(ctx, "known.before-only-rumored", first.Sold, before);
                }

                // ---- B. the second town visited: its price is known, with the days it stays valid ----
                foreach (ScenarioStep step in TownFixture.EnterTown(other))
                {
                    yield return step;
                }
                foreach (ScenarioStep step in TownFixture.LeaveTown())
                {
                    yield return step;
                }
                Dictionary<string, TradeRumor> after = RumorsByTownName(surplus, town);
                bool heard = after.ContainsKey(other.Name.ToString());
                ctx.Check("known.game-rumour", heard, "the game holds a rumour for " + surplus.StringId + " of " + other.StringId,
                    heard ? "found, " + after.Count + " towns" : "missing, " + after.Count + " towns");
                if (!heard)
                {
                    yield break;
                }

                ReadyMarket();
                KnownRun second = new KnownRun();
                foreach (ScenarioStep step in EntryRun(settings, town, surplus, history, second))
                {
                    yield return step;
                }
                if (second.Sold == null)
                {
                    ctx.Check("known.after-sold-line", false, "a sold line for " + surplus.StringId, "none");
                    yield break;
                }
                CheckOnlyRumored(ctx, "known.after-only-rumored", second.Sold, after);
                ctx.Check("known.proof-rumours", second.Log.Contains("rumours read=") && second.Log.Contains(SourceLine(surplus, "rumours")),
                    "proof lines 'rumours read=' and 'source=rumours'", "read " + second.Log.Contains("rumours read=")
                    + ", source " + second.Log.Contains(SourceLine(surplus, "rumours")));

                TradeReportScreen.Open(trade.TradeReports);
                TradeReportVM vm = TradeReportScreen.ViewModel;
                ctx.Check("known.report-open", TradeReportScreen.IsOpen && vm != null, "report window open",
                    TradeReportScreen.IsOpen ? "open" : "not open");
                if (vm != null)
                {
                    yield return ScenarioStep.Ticks(HintTicks);
                    vm.ExecuteSelectSold();
                    TradeReportRowVM row = vm.Rows.FirstOrDefault(r => r.ItemName == surplus.Name.ToString());
                    ctx.Check("known.report-row", row != null, "sold row of " + surplus.StringId, row != null ? "ok" : "missing");
                    if (row != null)
                    {
                        CallRowHint(row, "ExecuteBeginHint");
                        yield return ScenarioStep.Ticks(HintTicks);
                        foreach (ScenarioStep step in Screenshot(ctx, "known-price-validity-hint"))
                        {
                            yield return step;
                        }
                        CallRowHint(row, "ExecuteEndHint");
                    }
                }
                TradeReportScreen.Close();
                yield return ScenarioStep.Ticks(2);

                // ---- C. switch off: live prices, no validity ----
                settings.OnlyKnownPrices = false;
                AutoTraderMcmSettings.Apply();
                // The two sales above flooded the town: take them out again, or the price is too low to sell.
                ReadyMarket();
                KnownRun off = new KnownRun();
                foreach (ScenarioStep step in EntryRun(settings, town, surplus, history, off))
                {
                    yield return step;
                }
                bool live = off.Sold != null && off.Sold.NearbyBest.Count > 0
                    && off.Sold.NearbyBest.All(n => Settlement.All.Any(s => s.IsTown && s.Name.ToString() == n.TownName));
                ctx.Check("known.off-live", live && !off.Log.Contains("rumours read="),
                    "switch off: plain town names, no rumour list read",
                    off.Sold == null ? "no sold line, stock " + town.ItemRoster.GetItemNumber(surplus) + "/" + townStock + ", runs " + history.Count : string.Join(", ", off.Sold.NearbyBest.Select(n => n.TownName)));
            }
            finally
            {
                town.ItemRoster.AddToCounts(surplus, townStock - town.ItemRoster.GetItemNumber(surplus));
                settings.TradeOnTownEntry = false;
                settings.OnlyKnownPrices = originalKnown;
                settings.ScanMode.SelectedIndex = originalScan;
                settings.SearchRadius = originalRadius;
                AutoTraderMcmSettings.Apply();
            }
        }

        // By reflection: HintViewModel lives in an assembly this project does not reference.
        private static void CallRowHint(TradeReportRowVM row, string method)
        {
            object hint = typeof(TradeReportRowVM).GetProperty("RowHint").GetValue(row);
            hint.GetType().GetMethod(method, Type.EmptyTypes).Invoke(hint, null);
        }

        private sealed class KnownRun
        {
            public ReportLine Sold;
            public string Log = string.Empty;
        }

        // One automatic run on entering the town with the surplus in the cargo, then out again.
        private static IEnumerable<ScenarioStep> EntryRun(ScenarioSettings settings, Settlement town, ItemObject surplus,
            List<TradeRunReport> history, KnownRun run)
        {
            MobileParty.MainParty.ItemRoster.AddToCounts(surplus, SurplusCount);
            history.Clear();
            settings.TradeOnTownEntry = true;
            long offset = ModLogFile.Length();
            foreach (ScenarioStep step in TownFixture.EnterTown(town))
            {
                yield return step;
            }
            yield return ScenarioStep.Ticks(ScreenTicks);
            run.Log = ModLogFile.ReadSince(offset);
            run.Sold = history.Count == 0 ? null : history[0].Lines
                .FirstOrDefault(l => l.Action == ReportAction.Sold && l.ItemId == surplus.StringId);
            settings.TradeOnTownEntry = false;
            foreach (ScenarioStep step in TownFixture.LeaveTown())
            {
                yield return step;
            }
        }

        // Town name -> the game's longest-lasting rumour of the item, without the town the party trades in.
        private static Dictionary<string, TradeRumor> RumorsByTownName(ItemObject item, Settlement current)
        {
            return Campaign.Current.GetCampaignBehavior<ITradeRumorCampaignBehavior>().TradeRumors
                .Where(r => r.ItemCategory == item && r.Settlement != current)
                .GroupBy(r => r.Settlement.Name.ToString())
                .ToDictionary(g => g.Key, g => g.OrderByDescending(r => r.RumorEndTime.RemainingDaysFromNow).First());
        }

        // Every nearby price is a rumoured one: the town name with its validity, at the rumoured sell price.
        private static void CheckOnlyRumored(IScenarioContext ctx, string name, ReportLine line, Dictionary<string, TradeRumor> rumors)
        {
            Dictionary<string, int> expected = rumors.ToDictionary(pair =>
            {
                TextObject text = new TextObject("{=AutoTrader_Price_ValidDays}{TOWN} (valid {DAYS} d)");
                text.SetTextVariable("TOWN", pair.Key);
                text.SetTextVariable("DAYS", KnownPriceRules.WholeDays(pair.Value.RumorEndTime.RemainingDaysFromNow));
                return text.ToString();
            }, pair => pair.Value.SellPrice);
            int price;
            bool ok = line.NearbyBest.Count > 0
                && line.NearbyBest.All(n => expected.TryGetValue(n.TownName, out price) && price == n.Price);
            ctx.Check(name, ok, "nearby prices only from rumoured towns, with validity: " + string.Join(", ",
                expected.Select(e => e.Key + " " + e.Value)), string.Join(", ", line.NearbyBest.Select(n => n.TownName + " " + n.Price)));
        }
    }
}
