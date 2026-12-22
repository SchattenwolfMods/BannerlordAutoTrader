using System;
using System.Collections.Generic;

namespace AutoTrader.Trading
{
    /// <summary>One trade rumour as the game keeps it: what a town charged and paid for an item when it was heard.</summary>
    public readonly struct PriceRumor
    {
        public readonly string TownId;
        public readonly string ItemId;
        public readonly int BuyPrice;
        public readonly int SellPrice;
        public readonly double DaysLeft;

        public PriceRumor(string townId, string itemId, int buyPrice, int sellPrice, double daysLeft)
        {
            TownId = townId;
            ItemId = itemId;
            BuyPrice = buyPrice;
            SellPrice = sellPrice;
            DaysLeft = daysLeft;
        }
    }

    /// <summary>
    /// The prices the party knows of other towns (T-0743): the game's unexpired trade rumours, newest per town and item.
    /// Engine-free; the connector fills it from the game's rumour list.
    /// </summary>
    public sealed class KnownPriceBook
    {
        private readonly Dictionary<string, PriceRumor> _rumors = new Dictionary<string, PriceRumor>();

        public KnownPriceBook(IEnumerable<PriceRumor> rumors)
        {
            foreach (PriceRumor rumor in rumors)
            {
                if (rumor.DaysLeft <= 0.0 || rumor.TownId == null || rumor.ItemId == null)
                {
                    continue;
                }
                // The game may hold several rumours for one town and item; the one that lasts longest is the newest.
                string key = Key(rumor.TownId, rumor.ItemId);
                PriceRumor held;
                if (!_rumors.TryGetValue(key, out held) || rumor.DaysLeft > held.DaysLeft)
                {
                    _rumors[key] = rumor;
                }
            }
        }

        public int Count
        {
            get { return _rumors.Count; }
        }

        public bool TryGet(string townId, string itemId, out PriceRumor rumor)
        {
            return _rumors.TryGetValue(Key(townId, itemId), out rumor);
        }

        /// <summary>The rumours of one item for the proof log: "town_ES1 sell=12 buy=14 daysLeft=7.2", or "rumours=none".</summary>
        public string Describe(string itemId, int limit = 6)
        {
            var parts = new List<string>();
            int more = 0;
            foreach (PriceRumor rumor in _rumors.Values)
            {
                if (rumor.ItemId != itemId)
                {
                    continue;
                }
                if (parts.Count >= limit)
                {
                    more++;
                    continue;
                }
                parts.Add(rumor.TownId + " sell=" + rumor.SellPrice + " buy=" + rumor.BuyPrice
                    + " daysLeft=" + rumor.DaysLeft.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture));
            }
            if (parts.Count == 0)
            {
                return "rumours=none";
            }
            return "rumours: " + string.Join("; ", parts) + (more > 0 ? "; +" + more + " more" : "");
        }

        private static string Key(string townId, string itemId)
        {
            return townId + "|" + itemId;
        }
    }

    public static class KnownPriceRules
    {
        /// <summary>Share of the average known price up to which the rumour mode buys (the margin of the vanilla-factor gate).</summary>
        public const float RumorBuyShare = 0.8f;

        /// <summary>Days shown to the player: a price that lasts a few more hours still counts as one day.</summary>
        public static int WholeDays(double daysLeft)
        {
            return Math.Max(1, (int)Math.Ceiling(daysLeft));
        }

        /// <summary>
        /// True when the average must be the item value: only known prices count and no other market is known, so the
        /// average would be nothing but the price of the market the party stands in.
        /// </summary>
        public static bool NeedsItemValue(bool knownOnly, int otherMarketsKnown)
        {
            return knownOnly && otherMarketsKnown == 0;
        }

        public static bool RumorBuyAllowed(int price, float averagePrice)
        {
            return price <= averagePrice * RumorBuyShare;
        }

        /// <summary>The price a town counts with: live where the party stands, else the rumour, else the item value.</summary>
        public static double TownPrice(bool partyIsThere, double livePrice, bool rumored, double rumoredPrice, double itemValue)
        {
            if (partyIsThere)
            {
                return livePrice;
            }
            return rumored ? rumoredPrice : itemValue;
        }

        /// <summary>"[prices] item=Grain source=rumours markets=3" or "[prices] item=Sheep source=item-value value=100".</summary>
        public static string Source(string itemName, int otherMarketsKnown, float itemValue)
        {
            return otherMarketsKnown > 0
                ? "item=" + itemName + " source=rumours markets=" + otherMarketsKnown
                : "item=" + itemName + " source=item-value value=" + (int)itemValue;
        }
    }
}
