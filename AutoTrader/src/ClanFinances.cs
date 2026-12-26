using System;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.Core;

namespace AutoTrader
{
    /// <summary>The player clan's daily money as the game's finance model reports it, for Trading.CashFloor.ReserveFor.</summary>
    internal static class ClanFinances
    {
        // The share of a kingdom's call-to-war wallet: a one-off pot paid out in shrinking shares, not running income.
        private const string CallToWarIncomeText = "str_finance_call_to_war_incomes";

        /// <summary>E: the daily clan expenses; the own party's wage when there is no finance model.</summary>
        public static int DailyExpenses(int partyWage)
        {
            try
            {
                ClanFinanceModel model = Campaign.Current?.Models?.ClanFinanceModel;
                if (model != null && Clan.PlayerClan != null)
                {
                    // Without applyWithdrawals the model only reports: nothing is paid and the wages are the full ones.
                    return Math.Abs(model.CalculateClanExpenses(Clan.PlayerClan).RoundedResultNumber);
                }
            }
            catch (Exception e)
            {
                AutoTraderHelpers.LogError("ClanFinances.DailyExpenses", e);
            }
            return partyWage;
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
