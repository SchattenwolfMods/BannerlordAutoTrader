using Helpers;
using AutoTrader.Diagnostics;
using AutoTrader.Menu;
using AutoTrader.Report;
using AutoTrader.Trading;
using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.Conversation;
using TaleWorlds.CampaignSystem.Encounters;
using TaleWorlds.CampaignSystem.GameMenus;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Localization;

namespace AutoTrader
{
    public class TradeBehavior : CampaignBehaviorBase
    {
        // Savegame key of the trade report history (one plain string, see Report.TradeReportSerializer).
        private const string TradeReportsKey = "AutoTraderSpeed_TradeReports";
        // Savegame key of the workshop ledger (one plain string, see Trading.WorkshopLedger).
        private const string WorkshopsKey = "AutoTraderSpeed_Workshops";

        private AutoTraderLogic _autoTraderLogic;

        // Created with the behavior, so a new or loaded campaign never sees another campaign's reports.
        private TradeReportHistory _reportHistory = new TradeReportHistory();
        private PendingTradeReport _pendingReport;

        /// <summary>The last trade reports of this campaign, newest first.</summary>
        public IReadOnlyList<TradeRunReport> TradeReports
        {
            get { return _reportHistory.Reports; }
        }

        /// <summary>
        /// What the report window shows when the player asks for it: the history, with the run that still waits for
        /// Done in the open trade screen put in front (<paramref name="firstIsPending"/>). The pending run is not in
        /// <see cref="TradeReports"/>: Cancel discards it, Done adds it.
        /// </summary>
        public IReadOnlyList<TradeRunReport> ReportsForDisplay(out bool firstIsPending)
        {
            return PendingTradeReport.Display(_reportHistory.Reports, _pendingReport.Pending,
                _autoTraderLogic.WasTradeScreenReset(), out firstIsPending);
        }

        // Once-per-visit state of the automatic run on town entry. Not saved, see OnGameLoaded.
        private readonly TownEntryGate _townEntry = new TownEntryGate();

        // Food restock while waiting in a town. Not saved: a loaded game simply checks again.
        private readonly WaitRestockGate _waitRestock = new WaitRestockGate();

        public TradeBehavior(AutoTraderLogic autoTraderLogic)
        {
            _autoTraderLogic = autoTraderLogic;
            // The logic lives for the whole session: a new campaign must not see the previous campaign's ledger.
            _autoTraderLogic.WorkshopLedger = new WorkshopLedger();
            _autoTraderLogic.ResetWorkshopSession();
            _pendingReport = new PendingTradeReport(_reportHistory, AutoTraderHelpers.PrintDebugMessage);
        }

        public override void RegisterEvents()
        {
            CampaignEvents.OnSessionLaunchedEvent.AddNonSerializedListener(this, new Action<CampaignGameStarter>(this.OnGameLoaded));
            CampaignEvents.DailyTickEvent.AddNonSerializedListener(this, new Action(this.OnDailyTick));
            CampaignEvents.HourlyTickEvent.AddNonSerializedListener(this, new Action(this.OnHourlyTick));
            CampaignEvents.AfterSettlementEntered.AddNonSerializedListener(this, new Action<MobileParty, Settlement, Hero>(this.OnSettlementEntered));
            CampaignEvents.OnSettlementLeftEvent.AddNonSerializedListener(this, new Action<MobileParty, Settlement>(this.OnSettlementLeft));
            CampaignEvents.GameMenuOpened.AddNonSerializedListener(this, new Action<MenuCallbackArgs>(this.OnGameMenuOpened));
            CampaignEvents.TickEvent.AddNonSerializedListener(this, new Action<float>(this.OnTick));
            // The menu options are added from AutoTraderSubModule.OnAfterGameInitializationFinished, see AddMenuOptions.
        }

        public override void SyncData(IDataStore dataStore)
        {
            string data = dataStore.IsSaving ? _reportHistory.Serialize(AutoTraderHelpers.LogErrorText) : null;
            dataStore.SyncData(TradeReportsKey, ref data);
            if (dataStore.IsLoading)
            {
                // Saves from before the report, or damaged data, load as an empty history.
                _reportHistory = TradeReportHistory.Deserialize(data, AutoTraderHelpers.LogErrorText);
                _pendingReport = new PendingTradeReport(_reportHistory, AutoTraderHelpers.PrintDebugMessage);
            }

            string workshops = dataStore.IsSaving ? _autoTraderLogic.WorkshopLedger.Serialize(AutoTraderHelpers.LogErrorText) : null;
            dataStore.SyncData(WorkshopsKey, ref workshops);
            if (dataStore.IsLoading)
            {
                // Saves from before the workshops, or damaged data, load as an empty ledger.
                WorkshopLedger ledger = WorkshopLedger.Parse(workshops);
                if (ledger.DroppedReason != null)
                {
                    AutoTraderHelpers.LogErrorText(ledger.DroppedReason);
                }
                _autoTraderLogic.WorkshopLedger = ledger;
            }
        }

        // "[day]": once per in-game day, only when a run happened since the last one.
        private void OnDailyTick()
        {
            try
            {
                AutoTraderHelpers.ProofLine(_autoTraderLogic.TakeDailyProofLine());
            }
            catch (Exception e)
            {
                AutoTraderHelpers.LogError("TradeBehavior.OnDailyTick", e);
            }

            // Workshop output share, shadow mode (never throws on its own; this guard covers the MCM refresh).
            try
            {
                _autoTraderLogic.EvaluateWorkshopsDaily();
            }
            catch (Exception e)
            {
                AutoTraderHelpers.LogError("TradeBehavior.OnDailyTick workshops", e);
            }
        }

        // Time only passes inside a town while the party waits or rests there.
        private void OnHourlyTick()
        {
            try
            {
                RestockWhileWaiting();
            }
            catch (Exception e)
            {
                AutoTraderHelpers.LogError("TradeBehavior.OnHourlyTick", e);
            }
        }

        private void RestockWhileWaiting()
        {
            MobileParty party = MobileParty.MainParty;
            Settlement settlement = Settlement.CurrentSettlement;
            if (party == null || settlement == null || !settlement.IsTown || party.CurrentSettlement != settlement
                || settlement.IsUnderSiege || _autoTraderLogic.IsTradingActive)
            {
                return;
            }
            AutoTraderMcmSettings.Apply();
            int threshold = WaitRestockGate.Threshold(AutoTraderConfig.KeepGrainDaysValue, AutoTraderConfig.KeepFoodDaysValue);
            int foodDays = party.GetNumDaysForFoodToLast();
            double hour = CampaignTime.Now.ToHours;
            if (!_waitRestock.Due(settlement.StringId, AutoTraderConfig.ResupplyValue, foodDays, threshold, hour))
            {
                return;
            }
            bool shouldBeDisabled;
            TextObject disabledText;
            if (!Campaign.Current.Models.SettlementAccessModel.CanMainHeroDoSettlementAction(settlement,
                SettlementAccessModel.SettlementAction.Trade, out shouldBeDisabled, out disabledText))
            {
                return;
            }

            _waitRestock.Attempted(hour);
            RunAndReport(false, true, true);

            int after = party.GetNumDaysForFoodToLast();
            AutoTraderHelpers.ProofLine(ProofLines.WaitRestock(settlement.Name?.ToString() ?? "?", foodDays, after, threshold));
            if (_waitRestock.Finished(after, threshold, WaitRestockGate.WarningFloor(AutoTraderConfig.KeepGrainDaysValue)))
            {
                string message = new TextObject("{=AutoTrader_Msg_WaitFoodShort}AutoTrader: could not buy enough food while waiting ({DAYS} days left). This market has too little, or your gold is not enough.")
                    .SetTextVariable("DAYS", after.ToString()).ToString();
                AutoTraderHelpers.Proof("chat", ProofLines.Flatten(message));
                AutoTraderHelpers.PrintMessage(message, coveredByProofLog: true);
            }
        }

        public void AutoTradeGoodsConsequence(MenuCallbackArgs args)
        {
            AutoTraderHelpers.Proof("ui", "click menu option autotrade (" + (args?.MenuContext?.GameMenu?.StringId ?? "?") + ")");
            RunAndReport(false);
        }

        // A8: the report stays pending while the trade screen is open (its transfers are only staged). Done adds
        // it to the history, Cancel drops it. A run that opened no trade screen commits at once (A7 still drops
        // runs without lines). Only a menu run that really added a report opens the window (A2, A6), and only
        // after the trade screen is gone (TradeReportScreen.Tick).
        // The automatic run on town entry (headless) stages nothing for the player: it is booked or reverted before
        // PerformAutoTrade returns, and never opens the report window.
        private void RunAndReport(bool isCaravan, bool headless = false, bool restockOnly = false)
        {
            int token = _pendingReport.Begin();
            AutoTrader.UI.TradeReportScreen.CancelRequest();
            TradeRunReport report = _autoTraderLogic.PerformAutoTrade(isCaravan, booked =>
            {
                if (_pendingReport.Finish(token, booked))
                {
                    RequestAutoOpen(isCaravan);
                }
            }, headless, restockOnly);
            _pendingReport.Hold(token, report);
            if (!_autoTraderLogic.TradeScreenOpened && _pendingReport.Finish(token, !_autoTraderLogic.RunReverted, restockOnly) && !headless)
            {
                RequestAutoOpen(isCaravan);
            }
        }

        private void RequestAutoOpen(bool isCaravan)
        {
            if (!isCaravan && AutoTraderConfig.ShowTradeReport)
            {
                AutoTraderHelpers.Proof("ui", "report auto-open requested");
                AutoTrader.UI.TradeReportScreen.RequestOpen(_reportHistory.Reports);
            }
        }


        private static bool TradesOnTownEntry()
        {
            // Read from the settings object, not AutoTraderConfig: the menu conditions follow a change at once.
            AutoTraderMcmSettings settings = AutoTraderMcmSettings.Instance;
            return settings != null && settings.TradeOnTownEntry;
        }

        private void OnSettlementEntered(MobileParty party, Settlement settlement, Hero hero)
        {
            try
            {
                if (party == null || party != MobileParty.MainParty || settlement == null || !settlement.IsTown)
                {
                    return;
                }
                LogTownEntry(settlement, _townEntry.Entered(settlement.StringId, TradesOnTownEntry()));
            }
            catch (Exception e)
            {
                AutoTraderHelpers.LogError("TradeBehavior.OnSettlementEntered", e);
            }
        }

        private void OnSettlementLeft(MobileParty party, Settlement settlement)
        {
            try
            {
                if (party != null && party == MobileParty.MainParty)
                {
                    LogTownEntry(settlement, _townEntry.Left());
                    _waitRestock.Left();
                }
            }
            catch (Exception e)
            {
                AutoTraderHelpers.LogError("TradeBehavior.OnSettlementLeft", e);
            }
        }

        private void OnTick(float dt)
        {
            try
            {
                EndVisitIfGone();
            }
            catch (Exception e)
            {
                AutoTraderHelpers.LogError("TradeBehavior.OnTick", e);
            }
        }

        // An army member is moved out of a town without a left event.
        private void EndVisitIfGone()
        {
            string town = _townEntry.VisitTown;
            if (town == null)
            {
                return;
            }
            TownEntryResult result = _townEntry.PartyAt(MobileParty.MainParty?.CurrentSettlement?.StringId,
                Settlement.CurrentSettlement?.StringId);
            if (result != TownEntryResult.None)
            {
                LogTownEntry(Settlement.Find(town), result);
            }
        }

        // The run happens at the menu that would offer it by hand, so it is judged by that option's own condition. An
        // army member gets there without an entry event.
        private void OnGameMenuOpened(MenuCallbackArgs args)
        {
            try
            {
                EndVisitIfGone();
                Settlement settlement = Settlement.CurrentSettlement;
                GameMenu menu = args?.MenuContext?.GameMenu;
                if (settlement == null || !settlement.IsTown || menu == null)
                {
                    return;
                }

                Func<MenuCallbackArgs, bool> access = TradeAccessOf(menu);
                if (access == null)
                {
                    return;
                }

                MenuCallbackArgs probe = new MenuCallbackArgs(args.MenuContext, new TextObject("", null));
                bool allowed = access(probe) && probe.IsEnabled;
                TownEntryResult result = _townEntry.TradeMenuOpened(settlement.StringId, TradesOnTownEntry(), allowed);
                LogTownEntry(settlement, result);
                if (result == TownEntryResult.Run)
                {
                    RunAndReport(false, true);
                }
            }
            catch (Exception e)
            {
                AutoTraderHelpers.LogError("TradeBehavior.OnGameMenuOpened", e);
            }
        }

        // The access rule behind the AutoTrader option of this town or port menu, or null when the menu has none.
        private Func<MenuCallbackArgs, bool> TradeAccessOf(GameMenu menu)
        {
            foreach (string id in menu.MenuOptions.Select(option => option.IdString))
            {
                if (id == MenuOptionAnchors.Town.OptionId)
                {
                    return TownTradeAccess;
                }
                if (id == MenuOptionAnchors.Port.OptionId || id == MenuOptionAnchors.NavalVirtualPort.OptionId)
                {
                    return PortTradeAccess;
                }
            }
            return null;
        }

        // "[auto]": one line per town entry. A waiting visit has no decision yet.
        private static void LogTownEntry(Settlement settlement, TownEntryResult result)
        {
            if (result == TownEntryResult.None || result == TownEntryResult.Wait)
            {
                return;
            }
            // ProofRun lines use the settings of the last run; refresh so the proof log switch is current.
            AutoTraderMcmSettings.Apply();
            string reason = result == TownEntryResult.Run ? null : result.ToString().Substring("Skip".Length);
            AutoTraderHelpers.ProofLine(ProofLines.AutoTrade(settlement?.Name?.ToString() ?? "?", reason));
        }

        // A save made inside a town must not trade again after loading.
        private void MarkCurrentTown()
        {
            Settlement settlement = Settlement.CurrentSettlement ?? MobileParty.MainParty?.CurrentSettlement;
            if (settlement != null && settlement.IsTown)
            {
                _townEntry.AlreadyInside(settlement.StringId);
            }
        }

        private void OnGameLoaded(CampaignGameStarter campaignGameStarter)
        {
            try
            {
                MarkCurrentTown();
            }
            catch (Exception e)
            {
                AutoTraderHelpers.LogError("TradeBehavior.MarkCurrentTown", e);
            }

            if (campaignGameStarter != null)
                this.AddDialogAndGameMenus(campaignGameStarter);
        }

        private bool AutoTradeGoodsCondition(MenuCallbackArgs args)
        {
            return ShowTradeOption() && TownTradeAccess(args);
        }

        // Towns lose the menu option while the automatic run replaces it (village menus do not ask).
        private bool ShowTradeOption()
        {
            Settlement settlement = Settlement.CurrentSettlement;
            return settlement == null || TownEntryGate.ShowMenuOption(TradesOnTownEntry(), settlement.IsTown,
                _townEntry.RunRuledOut(settlement.StringId));
        }

        private bool TownTradeAccess(MenuCallbackArgs args)
        {
            bool shouldBeDisabled;
            TextObject disabledText;
            bool canPlayerDo = Campaign.Current.Models.SettlementAccessModel.CanMainHeroDoSettlementAction(Settlement.CurrentSettlement, SettlementAccessModel.SettlementAction.Trade, out shouldBeDisabled, out disabledText);
            args.optionLeaveType = GameMenuOption.LeaveType.Trade;
            return MenuHelper.SetOptionProperties(args, canPlayerDo, shouldBeDisabled, disabledText);
        }

        private bool AutoTradeGoodsVillageCondition(MenuCallbackArgs args)
        {
            args.optionLeaveType = GameMenuOption.LeaveType.Trade;
            return MenuHelper.SetOptionProperties(args, true, false, new TextObject("", null));
        }

        private bool AutoTradeGoodsCaravanCondition()
        {
            return true;
        }

        private void AutoTradeGoodsCaravanConsequence()
        {
            AutoTraderHelpers.Proof("ui", "click caravan dialog autotrade");
            RunAndReport(true);
            PlayerEncounter.LeaveEncounter = true;
        }

        private void AddDialogAndGameMenus(CampaignGameStarter campaignGameStarter)
        {
            if (campaignGameStarter != null)
            {
                // Caravan
                campaignGameStarter.AddPlayerLine("caravan_buy_products", "caravan_talk",
                    "close_window", "{=AutoTrader_Menu_CaravanOption}I'd like to inspect your wares. (Autotrade)", 
                    new ConversationSentence.OnConditionDelegate(this.AutoTradeGoodsCaravanCondition),
                    new ConversationSentence.OnConsequenceDelegate(this.AutoTradeGoodsCaravanConsequence), 100, null, null);
            }
        }

        /// <summary>
        /// Adds the AutoTrader option to the town, village, port and naval story port menus, each right
        /// behind vanilla's "trade" option (looked up, not a fixed index: an index is a raw List.Insert into
        /// whatever the menu holds at that moment). Menus that are not built yet are skipped, e.g. the
        /// port menus without the NavalDLC.
        /// Must run after every OnAfterSessionLaunched listener has built its menus (NavalDLC builds
        /// "port_menu" there, and mods listening on that event run in reverse load order). Campaign calls
        /// GameManager.OnAfterGameInitializationFinished once per game, right after OnSessionStart, which
        /// invokes both session events, so AutoTraderSubModule calls this from that hook.
        /// </summary>
        public void AddMenuOptions(CampaignGameStarter campaignGameStarter)
        {
            AddMenuOption(campaignGameStarter, MenuOptionAnchors.Town, this.AutoTradeGoodsCondition);
            AddReportOption(campaignGameStarter, MenuOptionAnchors.TownReport);
            AddMenuOption(campaignGameStarter, MenuOptionAnchors.Village, this.AutoTradeGoodsVillageCondition);
            AddMenuOption(campaignGameStarter, MenuOptionAnchors.NavalVirtualPort, this.AutoTradePortCondition);
            AddMenuOption(campaignGameStarter, MenuOptionAnchors.Port, this.AutoTradePortCondition);
        }

        private void AddMenuOption(CampaignGameStarter campaignGameStarter, MenuOptionAnchor anchor, GameMenuOption.OnConditionDelegate condition)
        {
            // GetPresumedGameMenu would create an empty placeholder for a menu nobody built; don't.
            GameMenu menu = Campaign.Current.GameMenuManager.GetGameMenu(anchor.MenuId);
            if (menu == null || !menu.IsReady)
            {
                return;
            }

            // If the anchor is missing the option goes in front of the menu's leave option (an index of -1
            // would append behind it), or at the end if that is missing too.
            int index = MenuPlacement.IndexAfter(menu.MenuOptions.Select(option => option.IdString), anchor.AnchorOptionId, anchor.FallbackBeforeOptionId);
            campaignGameStarter.AddGameMenuOption(anchor.MenuId, anchor.OptionId, new TextObject("{=AutoTrader_Menu_TradeOption}Automatically trade wares", null).ToString(),
                condition, new GameMenuOption.OnConsequenceDelegate(this.AutoTradeGoodsConsequence), false, index, false);
            LogMenuOption(menu, anchor);
        }

        // Runs without a trade screen (town entry, waiting restocks) leave no trade screen button to open their report with.
        private void AddReportOption(CampaignGameStarter campaignGameStarter, MenuOptionAnchor anchor)
        {
            GameMenu menu = Campaign.Current.GameMenuManager.GetGameMenu(anchor.MenuId);
            if (menu == null || !menu.IsReady)
            {
                return;
            }

            int index = MenuPlacement.IndexAfter(menu.MenuOptions.Select(option => option.IdString), anchor.AnchorOptionId, anchor.FallbackBeforeOptionId);
            campaignGameStarter.AddGameMenuOption(anchor.MenuId, anchor.OptionId, new TextObject(ReportTexts.OpenButton, null).ToString(),
                new GameMenuOption.OnConditionDelegate(this.TradeReportCondition),
                new GameMenuOption.OnConsequenceDelegate(this.TradeReportConsequence), false, index, false);
        }

        private bool TradeReportCondition(MenuCallbackArgs args)
        {
            args.optionLeaveType = GameMenuOption.LeaveType.Manage;
            return _reportHistory.Reports.Count > 0;
        }

        private void TradeReportConsequence(MenuCallbackArgs args)
        {
            AutoTraderHelpers.Proof("ui", "click menu option trade report");
            bool firstIsPending;
            IReadOnlyList<TradeRunReport> shown = ReportsForDisplay(out firstIsPending);
            AutoTrader.UI.TradeReportScreen.Open(shown, firstIsPending);
        }

        private static void LogMenuOption(GameMenu menu, MenuOptionAnchor anchor)
        {
            try
            {
                List<string> ids = menu.MenuOptions.Select(option => option.IdString).ToList();
                int at = ids.IndexOf(anchor.OptionId);
                AutoTraderHelpers.ProofLine(ProofLines.MenuOption(anchor.MenuId, at, at > 0 ? ids[at - 1] : null,
                    ids.Count(id => id == anchor.OptionId)));
            }
            catch (Exception e)
            {
                AutoTraderHelpers.LogError("TradeBehavior.LogMenuOption", e);
            }
        }

        private bool AutoTradePortCondition(MenuCallbackArgs args)
        {
            return ShowTradeOption() && PortTradeAccess(args);
        }

        private bool PortTradeAccess(MenuCallbackArgs args)
        {
            Settlement currentSettlement = Settlement.CurrentSettlement;
            if (currentSettlement == null || currentSettlement.IsUnderSiege)
            {
                return false;
            }

            bool shouldBeDisabled;
            TextObject disabledText;
            bool canPlayerDo = Campaign.Current.Models.SettlementAccessModel.CanMainHeroDoSettlementAction(Settlement.CurrentSettlement, SettlementAccessModel.SettlementAction.Trade, out shouldBeDisabled, out disabledText);
            args.optionLeaveType = GameMenuOption.LeaveType.Trade;
            return MenuHelper.SetOptionProperties(args, canPlayerDo, shouldBeDisabled, disabledText);
        }

    }
}
