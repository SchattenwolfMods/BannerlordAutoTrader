using AutoTrader.Trading;
using System;
using System.Collections.Generic;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Localization;

namespace AutoTrader
{
    // Part of AutoTraderLogicConnector: the game's trade rumours as the only source of other towns' prices (T-0743).
    partial class AutoTraderLogicConnector
    {
        private const string ValidDaysText = "{=AutoTrader_Price_ValidDays}{TOWN} (valid {DAYS} d)";

        // Read once per run (ReleaseRunCaches); the workshop scan outside a run builds its own.
        private KnownPriceBook _priceBook;

        private KnownPriceBook PriceBook
        {
            get { return _priceBook ?? (_priceBook = ReadPriceBook()); }
        }

        // An unreadable rumour list leaves the book empty: every other price then counts as unknown.
        private static KnownPriceBook ReadPriceBook()
        {
            var rumors = new List<PriceRumor>();
            try
            {
                ITradeRumorCampaignBehavior behavior = Campaign.Current.GetCampaignBehavior<ITradeRumorCampaignBehavior>();
                if (behavior != null)
                {
                    foreach (TradeRumor rumor in behavior.TradeRumors)
                    {
                        if (rumor.Settlement != null && rumor.ItemCategory != null)
                        {
                            rumors.Add(new PriceRumor(rumor.Settlement.StringId, rumor.ItemCategory.StringId,
                                rumor.BuyPrice, rumor.SellPrice, rumor.RumorEndTime.RemainingDaysFromNow));
                        }
                    }
                }
            }
            catch (Exception e)
            {
                AutoTraderHelpers.LogError("AutoTraderLogicConnector.KnownPrices.ReadPriceBook", e);
            }
            var book = new KnownPriceBook(rumors);
            AutoTraderHelpers.Proof("prices", "rumours read=" + rumors.Count + " town-item pairs=" + book.Count);
            return book;
        }

        /// <summary>Proof log: the rumours (town, prices, days left) behind the current item's price.</summary>
        public string GetKnownPriceDetail()
        {
            return PriceBook.Describe(_currentItemRosterElement.EquipmentElement.Item.StringId);
        }

        private bool TryGetRumor(Town town, ItemObject item, out PriceRumor rumor)
        {
            rumor = default(PriceRumor);
            return town != null && item != null && PriceBook.TryGet(town.Settlement.StringId, item.StringId, out rumor);
        }

        // "Sargot (valid 7 d)": how long the price stays known. Part of the name, so it needs no new save field.
        private static string RumoredTownName(Town town, in PriceRumor rumor)
        {
            var text = new TextObject(ValidDaysText);
            text.SetTextVariable("TOWN", town.Name.ToString());
            text.SetTextVariable("DAYS", KnownPriceRules.WholeDays(rumor.DaysLeft));
            return text.ToString();
        }
    }
}
