using System;
using System.Collections;
using System.Reflection;

namespace AutoTrader.Report
{
    /// <summary>
    /// Reads how many units of an item vanilla holds a purchase record for. TradeSkillCampaignBehavior counts
    /// only those in its trade profit (RecordSales: min(NumItemsPurchased, amount sold)), but offers the average
    /// price alone, so the count is read by reflection from its private ItemsTradeData. Engine-free.
    /// </summary>
    public sealed class PurchaseRecords
    {
        public const int Unknown = -1;

        private const BindingFlags Fields = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        private readonly Action<string> _log;
        private bool _failureLogged;

        public PurchaseRecords(Action<string> log)
        {
            _log = log ?? throw new ArgumentNullException("log");
        }

        /// <returns>The recorded units, 0 without a record, <see cref="Unknown"/> when the data cannot be read.</returns>
        public int Units(object tradeBehavior, object item)
        {
            try
            {
                var data = (IDictionary)tradeBehavior.GetType().GetField("ItemsTradeData", Fields).GetValue(tradeBehavior);
                if (!data.Contains(item))
                {
                    return 0;
                }
                object entry = data[item];
                return (int)entry.GetType().GetField("NumItemsPurchased", Fields).GetValue(entry);
            }
            catch (Exception e)
            {
                if (!_failureLogged)
                {
                    _failureLogged = true;
                    _log("The game's purchase records cannot be read, realised profit is shown as unknown: "
                        + e.GetType().Name + ": " + e.Message);
                }
                return Unknown;
            }
        }
    }
}
