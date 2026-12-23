using System;
using System.Collections.Generic;
using AutoTrader.Report;

namespace AutoTrader.Diagnostics
{
    /// <summary>
    /// Shadow of the riding-mount price hold (T-0696): the spare mounts a run sold although the hold would have kept
    /// them, counted per item once each unit is booked. Engine-free; read once at the run end, one "[held] ... shadow"
    /// line per item, ordered by name.
    /// </summary>
    public sealed class MountHoldShadowTally
    {
        private readonly Dictionary<string, int> _units = new Dictionary<string, int>(StringComparer.Ordinal);

        public void Note(string item)
        {
            string key = item ?? string.Empty;
            int units;
            _units.TryGetValue(key, out units);
            _units[key] = units + 1;
        }

        public IList<string> Lines()
        {
            var names = new List<string>(_units.Keys);
            names.Sort(StringComparer.Ordinal);
            var lines = new List<string>(names.Count);
            foreach (string name in names)
            {
                lines.Add(ProofLines.MountHoldShadow(name, _units[name]));
            }
            return lines;
        }

        public void Clear()
        {
            _units.Clear();
        }
    }

    /// <summary>
    /// What one run spent on stock, by kind, and the realized margin of its sales against their purchase price
    /// (T-0696). Engine-free; fed unit by unit, read once for the "[run] end" line. A negative run net is mostly
    /// this stock bought and kept, not a loss.
    /// </summary>
    public sealed class RunBreakdown
    {
        public long Goods { get; private set; }
        public long Mounts { get; private set; }
        public long Food { get; private set; }
        public long Wood { get; private set; }
        public long Herd { get; private set; }

        /// <summary>Gold of all buys (the sum of the five kinds).</summary>
        public long Stocked { get { return Goods + Mounts + Food + Wood + Herd; } }

        /// <summary>Gold of the buys that are an investment (<see cref="ReportReasons.IsInvestment"/>), part of Mounts and Herd.</summary>
        public long Invested { get; private set; }

        private sealed class SoldStack
        {
            public long Total;
            public int Quantity;
            public long PurchasePrice;
            public int PurchasedUnits;
        }

        private readonly Dictionary<string, SoldStack> _sold = new Dictionary<string, SoldStack>(StringComparer.Ordinal);

        /// <summary>Realised profit of the sold stacks, as the trade report figures it (<see cref="TradeReportRecorder.RealisedProfit"/>).</summary>
        public long Margin
        {
            get
            {
                long sum = 0;
                foreach (SoldStack s in _sold.Values)
                {
                    sum += TradeReportRecorder.RealisedProfit(s.Total, s.Quantity, s.PurchasePrice, s.PurchasedUnits) ?? 0;
                }
                return sum;
            }
        }

        /// <summary>The sold units that went into <see cref="Margin"/>.</summary>
        public int MarginUnits
        {
            get
            {
                int sum = 0;
                foreach (SoldStack s in _sold.Values)
                {
                    if (TradeReportRecorder.RealisedProfit(s.Total, s.Quantity, s.PurchasePrice, s.PurchasedUnits) != null)
                    {
                        sum += Math.Min(s.PurchasedUnits, s.Quantity);
                    }
                }
                return sum;
            }
        }

        public void AddBuy(ReportReason reason, long price)
        {
            if (ReportReasons.IsInvestment(reason))
            {
                Invested += price;
            }
            switch (reason)
            {
                case ReportReason.RidingMountForSpeed:
                case ReportReason.PackAnimalForCargo:
                    Mounts += price;
                    break;
                case ReportReason.GrainReserve:
                case ReportReason.FoodStopgap:
                case ReportReason.FoodReserveRestock:
                    Food += price;
                    break;
                case ReportReason.HardwoodForSmithing:
                    Wood += price;
                    break;
                case ReportReason.LivestockForHerd:
                case ReportReason.LivestockForTrade:
                    Herd += price;
                    break;
                default:
                    Goods += price;
                    break;
            }
        }

        /// <summary>A sold unit; the purchase price and recorded units of the stack's first unit count.</summary>
        public void AddSell(string stackKey, long price, long purchasePrice, int purchasedUnits)
        {
            SoldStack stack;
            if (!_sold.TryGetValue(stackKey ?? string.Empty, out stack))
            {
                stack = new SoldStack { PurchasePrice = purchasePrice, PurchasedUnits = purchasedUnits };
                _sold.Add(stackKey ?? string.Empty, stack);
            }
            stack.Total += price;
            stack.Quantity++;
        }
    }

    /// <summary>
    /// The runs counted since the last "[day]" line. A run is booked when it ends, but its transfers are only staged
    /// until Done: Cancel/Reset of the trade screen reverts them, so the run must leave the day totals again (T-0696).
    /// </summary>
    public sealed class DayLedger
    {
        private sealed class Entry
        {
            public int Id;
            public long Net;
            public int ForcedSales;
            public int Stopgaps;
        }

        private readonly List<Entry> _runs = new List<Entry>();

        public int Runs { get { return _runs.Count; } }

        public long Net
        {
            get
            {
                long sum = 0;
                foreach (Entry e in _runs)
                {
                    sum += e.Net;
                }
                return sum;
            }
        }

        public int ForcedSales
        {
            get
            {
                int sum = 0;
                foreach (Entry e in _runs)
                {
                    sum += e.ForcedSales;
                }
                return sum;
            }
        }

        public int Stopgaps
        {
            get
            {
                int sum = 0;
                foreach (Entry e in _runs)
                {
                    sum += e.Stopgaps;
                }
                return sum;
            }
        }

        public void Book(int runId, long net, int forcedSales, int stopgaps)
        {
            _runs.Add(new Entry { Id = runId, Net = net, ForcedSales = forcedSales, Stopgaps = stopgaps });
        }

        /// <summary>
        /// Takes the run out of the open day. False when it is not in it (unknown id, or the "[day]" line was
        /// already written with it).
        /// </summary>
        public bool Revert(int runId)
        {
            int index = _runs.FindIndex(e => e.Id == runId);
            if (index < 0)
            {
                return false;
            }
            _runs.RemoveAt(index);
            return true;
        }

        /// <summary>Starts the next day: the counters are empty again.</summary>
        public void Clear()
        {
            _runs.Clear();
        }
    }
}
