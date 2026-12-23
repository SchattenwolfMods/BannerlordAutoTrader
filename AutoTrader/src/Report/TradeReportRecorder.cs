using System;
using System.Collections.Generic;
using System.Linq;

namespace AutoTrader.Report
{
    /// <summary>
    /// Collects the report of one trade run: aggregates the booked units per stack and action,
    /// notes the items a rule held back (once per stack) and closes the report at the end.
    /// Engine-free; AutoTraderLogic feeds it from ProcessTransaction and the keep decisions.
    /// </summary>
    public sealed class TradeReportRecorder
    {
        public const int MaxNearbyPrices = 3;

        private TradeRunReport _report;
        private readonly Dictionary<string, ReportLine> _lines = new Dictionary<string, ReportLine>();
        // Purchase price and recorded units of a sold line, read at its first unit.
        private readonly Dictionary<string, KeyValuePair<int, int>> _purchases = new Dictionary<string, KeyValuePair<int, int>>();

        public bool IsRecording
        {
            get { return _report != null; }
        }

        /// <summary>True while a report is open and has at least one line (it would be kept in the history).</summary>
        public bool HasLines
        {
            get { return _report != null && _report.Lines.Count > 0; }
        }

        /// <summary>Notes the cash floor C the run worked with.</summary>
        public void SetCashFloor(int floor)
        {
            if (_report != null)
            {
                _report.CashFloor = floor;
            }
        }

        /// <summary>Notes the days the grain lasts at the end of the run and the grain reserve R.</summary>
        public void SetGrainReserve(int grainDays, int target)
        {
            if (_report != null)
            {
                _report.GrainDays = grainDays;
                _report.GrainTarget = target;
            }
        }

        /// <summary>Starts a new report; an unclosed earlier one is discarded.</summary>
        public void Begin(string town, int day, bool atSea, int goldBefore, float weightBefore, float speedBefore)
        {
            _lines.Clear();
            _purchases.Clear();
            _report = new TradeRunReport
            {
                Town = town ?? string.Empty,
                Day = day,
                AtSea = atSea,
                GoldBefore = goldBefore,
                WeightBefore = weightBefore,
                SpeedBefore = speedBefore
            };
        }

        /// <summary>
        /// Books one bought or sold unit. <paramref name="averagePurchasePrice"/> is vanilla's average
        /// paid price of the stack and <paramref name="purchasedUnits"/> the units it holds a purchase record for
        /// (sold units only, see <see cref="RealisedProfit"/>).
        /// </summary>
        public void RecordUnit(ReportAction action, string stackKey, string itemId, string itemName, int unitPrice,
            ReportReason reason, int averagePurchasePrice = 0, int purchasedUnits = int.MaxValue)
        {
            if (_report == null)
            {
                return;
            }
            if (action != ReportAction.Bought && action != ReportAction.Sold)
            {
                throw new ArgumentException("Only bought and sold units are booked", nameof(action));
            }

            ReportLine line = GetOrAddLine(action, stackKey, itemId, itemName, reason, null);
            line.Quantity++;
            line.Total += unitPrice;

            if (action == ReportAction.Sold)
            {
                string key = LineKey(action, stackKey);
                KeyValuePair<int, int> purchase;
                if (!_purchases.TryGetValue(key, out purchase))
                {
                    purchase = new KeyValuePair<int, int>(averagePurchasePrice, purchasedUnits);
                    _purchases[key] = purchase;
                }
                line.Profit = (int?)RealisedProfit(line.Total, line.Quantity, purchase.Key, purchase.Value);
            }
        }

        /// <summary>
        /// Realised profit of <paramref name="quantity"/> sold units that brought <paramref name="total"/> gold. As in
        /// vanilla, only the units with a purchase record count (the rest was looted or found), at the average sale
        /// price of all of them. Null without a price or without such a unit (also when the record is unreadable).
        /// </summary>
        public static long? RealisedProfit(long total, int quantity, long purchasePrice, int purchasedUnits)
        {
            int units = Math.Min(purchasedUnits, quantity);
            if (purchasePrice <= 0 || units <= 0)
            {
                return null;
            }
            return (long)Math.Round((double)total * units / quantity) - purchasePrice * units;
        }

        /// <summary>Books goods moved into the warehouse; they are no longer reported as kept.</summary>
        public void RecordStored(string stackKey, string itemId, string itemName, int quantity, ReportReason reason)
        {
            if (_report == null || quantity <= 0)
            {
                return;
            }

            ReportLine kept;
            string keptKey = LineKey(ReportAction.Kept, stackKey);
            if (_lines.TryGetValue(keptKey, out kept))
            {
                _lines.Remove(keptKey);
                _report.Lines.Remove(kept);
            }

            ReportLine line = GetOrAddLine(ReportAction.Stored, stackKey, itemId, itemName, reason, null);
            line.Quantity += quantity;
        }

        /// <summary>Drops the kept line of a stack that was sold out after all (the release pass sold what a rule had held).</summary>
        public void RemoveKept(string stackKey)
        {
            ReportLine kept;
            string keptKey = LineKey(ReportAction.Kept, stackKey);
            if (_report != null && _lines.TryGetValue(keptKey, out kept))
            {
                _lines.Remove(keptKey);
                _report.Lines.Remove(kept);
            }
        }

        /// <summary>
        /// Notes that a rule held this stack back. Only rule-based holds are reported
        /// (<see cref="ReportReasons.IsReportedKeep"/>), and only the first one per stack.
        /// </summary>
        /// <returns>True when a new kept line was added.</returns>
        public bool RecordKept(string stackKey, string itemId, string itemName, ReportReason reason, string detail, int keptUnits = 0)
        {
            if (_report == null || !ReportReasons.IsReportedKeep(reason))
            {
                return false;
            }
            if (_lines.ContainsKey(LineKey(ReportAction.Kept, stackKey)))
            {
                return false;
            }

            GetOrAddLine(ReportAction.Kept, stackKey, itemId, itemName, reason, detail).KeptUnits = keptUnits;
            return true;
        }

        /// <summary>
        /// True when the stack has a sold or kept line (with <paramref name="includeBought"/> also a bought one)
        /// whose nearby prices were not read yet.
        /// </summary>
        public bool NeedsNearbyPrices(string stackKey, bool includeBought = false)
        {
            return LinesOf(stackKey, includeBought).Any(line => line.NearbyBest.Count == 0);
        }

        /// <summary>Adds a note about the price source to every line of the stack, once.</summary>
        public void SetPriceNote(string stackKey, string note)
        {
            if (_report == null || string.IsNullOrEmpty(note))
            {
                return;
            }
            foreach (ReportLine line in LinesOf(stackKey, true))
            {
                // Gear, food or quest lines were not decided by a price; a price note there would only mislead.
                if (!ReportReasons.IsPriceBased(line.Reason))
                {
                    continue;
                }
                if (string.IsNullOrEmpty(line.ReasonDetail))
                {
                    line.ReasonDetail = note;
                }
                else if (line.ReasonDetail.IndexOf(note, StringComparison.Ordinal) < 0)
                {
                    line.ReasonDetail += "\n" + note;
                }
            }
        }

        /// <summary>
        /// Attaches the best offers (highest price, then shortest distance) to the stack's sold, kept and,
        /// when they are asked for, bought lines.
        /// </summary>
        public void SetNearbyPrices(string stackKey, IEnumerable<NearbyPrice> offers, bool includeBought = false)
        {
            if (_report == null)
            {
                return;
            }

            NearbyPrice[] best = (offers ?? Enumerable.Empty<NearbyPrice>())
                .Where(o => o.Price > 0)
                .OrderByDescending(o => o.Price)
                .ThenBy(o => o.Distance)
                .Take(MaxNearbyPrices)
                .ToArray();

            foreach (ReportLine line in LinesOf(stackKey, includeBought))
            {
                line.NearbyBest = best;
            }
        }

        /// <summary>Closes the report with the figures after the run; null when nothing was begun.</summary>
        public TradeRunReport Close(int goldAfter, float weightAfter, float capacity, float speedAfter, bool aborted)
        {
            TradeRunReport report = _report;
            if (report == null)
            {
                return null;
            }

            report.GoldAfter = goldAfter;
            report.WeightAfter = weightAfter;
            report.Capacity = capacity;
            report.SpeedAfter = speedAfter;
            report.Aborted = aborted;

            _report = null;
            _lines.Clear();
            _purchases.Clear();
            return report;
        }

        // Bought lines have one key per reason ("action|stack|reason").
        private IEnumerable<ReportLine> LinesOf(string stackKey, bool includeBought)
        {
            string bought = LineKey(ReportAction.Bought, stackKey) + "|";
            string sold = LineKey(ReportAction.Sold, stackKey);
            string kept = LineKey(ReportAction.Kept, stackKey);
            return _lines.Where(pair => pair.Key == sold || pair.Key == kept
                    || (includeBought && pair.Key.StartsWith(bought, StringComparison.Ordinal)))
                .Select(pair => pair.Value);
        }

        private ReportLine GetOrAddLine(ReportAction action, string stackKey, string itemId, string itemName,
            ReportReason reason, string detail)
        {
            // Bought units get one line per reason: one run can buy the same grain or fish for the grain reserve,
            // as a stopgap and as the food top-up, and the report must not book all of them under the first reason.
            string key = action == ReportAction.Bought
                ? LineKey(action, stackKey) + "|" + reason
                : LineKey(action, stackKey);
            ReportLine line;
            if (!_lines.TryGetValue(key, out line))
            {
                // Other lines: the first unit's reason names the line; later units of the same stack rarely differ.
                line = new ReportLine
                {
                    ItemId = itemId ?? string.Empty,
                    ItemName = itemName ?? string.Empty,
                    Action = action,
                    Reason = reason,
                    ReasonDetail = detail
                };
                _lines.Add(key, line);
                _report.Lines.Add(line);
            }
            return line;
        }

        private static string LineKey(ReportAction action, string stackKey)
        {
            return ((int)action).ToString(System.Globalization.CultureInfo.InvariantCulture) + "|" + (stackKey ?? string.Empty);
        }
    }
}
