using System;
using System.Collections.Generic;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Party.PartyComponents;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using AutoTrader.Trading;

namespace AutoTrader
{
    /// <summary>The player clan's daily money as the game's finance model reports it, for Trading.CashFloor.ReserveFor.</summary>
    internal static class ClanFinances
    {
        // The share of a kingdom's call-to-war wallet: a one-off pot paid out in shrinking shares, not running income.
        private const string CallToWarIncomeText = "str_finance_call_to_war_incomes";

        /// <summary>
        /// E and T: the daily clan expenses without the pending party top-up, and that top-up; the own party's wage
        /// and no top-up when there is no finance model.
        /// </summary>
        public static ClanExpenses DailyExpenses(int partyWage)
        {
            try
            {
                ClanFinanceModel model = Campaign.Current?.Models?.ClanFinanceModel;
                if (model != null && Clan.PlayerClan != null)
                {
                    // Without applyWithdrawals the model only reports: nothing is paid and the wages are the full ones.
                    int total = model.CalculateClanExpenses(Clan.PlayerClan).RoundedResultNumber;
                    return ClanExpenses.Split(total, ChargedPartyGold(Clan.PlayerClan), model.PartyGoldLowerThreshold);
                }
            }
            catch (Exception e)
            {
                AutoTraderHelpers.LogError("ClanFinances.DailyExpenses", e);
            }
            return new ClanExpenses(partyWage, 0);
        }

        // The gold of the parties DefaultClanFinanceModel.AddExpensesFromPartiesAndGarrisons tops up: the same lists
        // and filters (vanilla does not ask whether a companion's caravan is active).
        private static List<int> ChargedPartyGold(Clan clan)
        {
            var gold = new List<int>();
            try
            {
                foreach (Hero lord in clan.AliveLords)
                {
                    foreach (CaravanPartyComponent caravan in lord.OwnedCaravans)
                    {
                        if (caravan.MobileParty.IsActive && caravan.MobileParty.LeaderHero != clan.Leader)
                        {
                            AddCharged(gold, caravan.MobileParty);
                        }
                    }
                }
                foreach (Hero companion in clan.Companions)
                {
                    foreach (CaravanPartyComponent caravan in companion.OwnedCaravans)
                    {
                        AddCharged(gold, caravan.MobileParty);
                    }
                }
                foreach (WarPartyComponent warParty in clan.WarPartyComponents)
                {
                    if (warParty.MobileParty.IsActive && warParty.MobileParty.LeaderHero != clan.Leader)
                    {
                        AddCharged(gold, warParty.MobileParty);
                    }
                }
                foreach (Town fief in clan.Fiefs)
                {
                    if (fief.GarrisonParty != null && fief.GarrisonParty.IsActive)
                    {
                        AddCharged(gold, fief.GarrisonParty);
                    }
                }
            }
            catch (Exception e)
            {
                AutoTraderHelpers.LogError("ClanFinances.ChargedPartyGold", e);
                gold.Clear();
            }
            return gold;
        }

        private static void AddCharged(List<int> gold, MobileParty party)
        {
            // A lord party without a leader is charged its wage only.
            if (!(party.IsLordParty && party.LeaderHero == null))
            {
                gold.Add(party.PartyTradeGold);
            }
        }

        /// <summary>
        /// I: the daily running clan income (caravans, workshops, fiefs, mercenary contract and the like; own trading
        /// is no part of it), without the one-off call-to-war share. 0 when it cannot be read, which buys no comfort.
        /// </summary>
        public static int DailyIncome()
        {
            try
            {
                ClanFinanceModel model = Campaign.Current?.Models?.ClanFinanceModel;
                if (model == null || Clan.PlayerClan == null)
                {
                    return 0;
                }
                ExplainedNumber income = model.CalculateClanIncome(Clan.PlayerClan, includeDescriptions: true);
                float running = income.ResultNumber;
                string oneOff = GameTexts.FindText(CallToWarIncomeText).ToString();
                foreach (var line in income.GetLines())
                {
                    if (line.name == oneOff)
                    {
                        running -= line.number;
                    }
                }
                return Math.Max(0, (int)Math.Round(running));
            }
            catch (Exception e)
            {
                AutoTraderHelpers.LogError("ClanFinances.DailyIncome", e);
                return 0;
            }
        }
    }
}
