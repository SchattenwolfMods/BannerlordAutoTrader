using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace AutoTrader.Report
{
    /// <summary>The last few trade reports of a save, newest first (D2: five, saved with the game).</summary>
    public sealed class TradeReportHistory
    {
        public const int MaxReports = 5;

        private readonly List<TradeRunReport> _reports = new List<TradeRunReport>();

        // The entry of the last waiting restock. Not saved: after a load the next restock starts its own entry.
        private TradeRunReport _lastRestock;

        /// <summary>Newest first.</summary>
        public IReadOnlyList<TradeRunReport> Reports
        {
            get { return _reports; }
        }

        /// <summary>
        /// Adds a closed report in front and drops the oldest beyond <see cref="MaxReports"/>. A run without
        /// lines is ignored, aborted or not (A2, A7): repeated clicks must not push real runs out, and an aborted
        /// run without lines has nothing to show (its chat message says it failed).
        /// </summary>
        /// <returns>True when the report was added.</returns>
        public bool Add(TradeRunReport report)
        {
            if (report == null || report.Lines.Count == 0)
            {
                return false;
            }
            _reports.Insert(0, report);
            if (_reports.Count > MaxReports)
            {
                _reports.RemoveRange(MaxReports, _reports.Count - MaxReports);
            }
            return true;
        }

        /// <summary>
        /// <see cref="Add"/> for a waiting restock: while the newest entry is the last restock of the same town, the
        /// run is merged into it, so that waiting does not push the other reports out.
        /// </summary>
        /// <returns>True when the report was added or merged.</returns>
        public bool AddRestock(TradeRunReport report)
        {
            if (report == null || report.Lines.Count == 0)
            {
                return false;
            }
            if (_reports.Count > 0 && ReferenceEquals(_reports[0], _lastRestock) && _lastRestock.Town == report.Town)
            {
                Merge(_lastRestock, report);
                return true;
            }
            _lastRestock = report;
            return Add(report);
        }

        private static void Merge(TradeRunReport into, TradeRunReport later)
        {
            foreach (ReportLine line in later.Lines)
            {
                // A kept line says what is held back now, so the later one replaces it; the others are flows and add up.
                bool kept = line.Action == ReportAction.Kept;
                int at = into.Lines.FindIndex(l => l.Action == line.Action && l.ItemId == line.ItemId
                    && l.ItemName == line.ItemName && (kept || l.Reason == line.Reason));
                if (at < 0)
                {
                    into.Lines.Add(line);
                    continue;
                }
                ReportLine first = into.Lines[at];
                if (!kept)
                {
                    line.Quantity += first.Quantity;
                    line.Total += first.Total;
                    if (first.Profit.HasValue)
                    {
                        line.Profit = first.Profit.Value + (line.Profit ?? 0);
                    }
                    line.ReasonDetail = line.ReasonDetail ?? first.ReasonDetail;
                    if (line.NearbyBest.Count == 0)
                    {
                        line.NearbyBest = first.NearbyBest;
                    }
                }
                into.Lines[at] = line;
            }

            // Only the runs' own gold changes count: wages or manual trades between them are not the trader's.
            into.GoldAfter += later.GoldAfter - later.GoldBefore;
            into.Day = later.Day;
            into.AtSea = later.AtSea;
            into.WeightAfter = later.WeightAfter;
            into.Capacity = later.Capacity;
            into.SpeedAfter = later.SpeedAfter;
            into.CashFloor = later.CashFloor ?? into.CashFloor;
            into.GrainDays = later.GrainDays ?? into.GrainDays;
            into.GrainTarget = later.GrainTarget ?? into.GrainTarget;
            into.Aborted |= later.Aborted;
        }

        /// <summary>
        /// The string for the savegame, never longer than <see cref="SaveStringLimit.MaxBytes"/>. When the history
        /// is too long, the oldest reports are left out; a newest report that is too long on its own loses its
        /// nearby prices and then lines from the end. The reports in memory are not changed. What was left out is
        /// reported to <paramref name="log"/> in one line.
        /// </summary>
        public string Serialize(Action<string> log = null)
        {
            for (int count = _reports.Count; count > 0; count--)
            {
                string data = TradeReportSerializer.Write(_reports.GetRange(0, count));
                if (SaveStringLimit.Fits(data))
                {
                    if (count < _reports.Count)
                    {
                        NoteShortened(log, _reports.Count - count, 0, 0, data);
                    }
                    return data;
                }
            }
            if (_reports.Count == 0)
            {
                return TradeReportSerializer.Write(_reports);
            }

            TradeRunReport newest = _reports[0];
            int keptLines;
            string shortened = SerializeShortened(newest, out keptLines);
            if (shortened == null)
            {
                string empty = TradeReportSerializer.Write(new TradeRunReport[0]);
                NoteShortened(log, _reports.Count, 0, 0, empty);
                return empty;
            }
            int nearby = 0;
            foreach (ReportLine line in newest.Lines)
            {
                nearby += line.NearbyBest.Count;
            }
            NoteShortened(log, _reports.Count - 1, newest.Lines.Count - keptLines, nearby, shortened);
            return shortened;
        }

        private static void NoteShortened(Action<string> log, int reports, int lines, int nearby, string saved)
        {
            if (log != null)
            {
                log(string.Format(CultureInfo.InvariantCulture,
                    "Trade report history: shortened to fit the save (dropped reports={0}, lines={1}, nearby prices={2}; saved bytes={3})",
                    reports, lines, nearby, SaveStringLimit.Bytes(saved)));
            }
        }

        // The report without nearby prices and with as many of its first lines as fit; null when not even one fits.
        private static string SerializeShortened(TradeRunReport report, out int keptLines)
        {
            keptLines = 0;
            var single = new[] { report };
            string best = null;
            int low = 1;
            int high = report.Lines.Count;
            while (low <= high)
            {
                int middle = low + (high - low) / 2;
                string data = TradeReportSerializer.Write(single, false, middle);
                if (SaveStringLimit.Fits(data))
                {
                    best = data;
                    keptLines = middle;
                    low = middle + 1;
                }
                else
                {
                    high = middle - 1;
                }
            }
            return best;
        }

        /// <summary>Reads a history written by <see cref="Serialize"/>. Null, empty or damaged data gives an empty history; never throws.
        /// Non-empty data that yields nothing is reported to <paramref name="log"/> (a debug line; the data is not kept).</summary>
        public static TradeReportHistory Deserialize(string data, Action<string> log = null)
        {
            var history = new TradeReportHistory();
            List<TradeRunReport> reports = TradeReportSerializer.Read(data, log);
            // Oldest first, so the newest ends up in front.
            for (int i = Math.Min(reports.Count, MaxReports) - 1; i >= 0; i--)
            {
                history.Add(reports[i]);
            }
            return history;
        }
    }

    /// <summary>
    /// Writes reports into one plain string for the savegame (no saveable types, so removing the mod
    /// does not break a save). Every value is a token "length:text", so names may contain any
    /// character. Enums are stored by name, numbers in the invariant culture.
    /// </summary>
    public static class TradeReportSerializer
    {
        public const string Header = "ATR3";

        // The first format, without the cash floor of each report; still read.
        private const string HeaderV1 = "ATR1";

        // The second format, without the grain reserve figures of each report; still read.
        private const string HeaderV2 = "ATR2";

        // Guards against absurd counts in damaged data before anything is allocated.
        private const int MaxCount = 100000;

        public static string Write(IReadOnlyList<TradeRunReport> reports)
        {
            return Write(reports, true, int.MaxValue);
        }

        /// <summary>Like <see cref="Write(IReadOnlyList{TradeRunReport})"/>, optionally without the nearby prices and
        /// with only the first <paramref name="maxLines"/> lines of each report. The format is the same.</summary>
        public static string Write(IReadOnlyList<TradeRunReport> reports, bool withNearby, int maxLines)
        {
            var sb = new StringBuilder();
            Put(sb, Header);
            Put(sb, reports.Count);
            foreach (TradeRunReport r in reports)
            {
                Put(sb, r.Town);
                Put(sb, r.Day);
                Put(sb, r.AtSea ? 1 : 0);
                Put(sb, r.GoldBefore);
                Put(sb, r.GoldAfter);
                Put(sb, r.WeightBefore);
                Put(sb, r.WeightAfter);
                Put(sb, r.Capacity);
                Put(sb, r.SpeedBefore);
                Put(sb, r.SpeedAfter);
                Put(sb, r.Aborted ? 1 : 0);
                Put(sb, r.CashFloor.HasValue ? r.CashFloor.Value.ToString(CultureInfo.InvariantCulture) : string.Empty);
                Put(sb, r.GrainDays.HasValue ? r.GrainDays.Value.ToString(CultureInfo.InvariantCulture) : string.Empty);
                Put(sb, r.GrainTarget.HasValue ? r.GrainTarget.Value.ToString(CultureInfo.InvariantCulture) : string.Empty);
                int lineCount = Math.Min(r.Lines.Count, maxLines);
                Put(sb, lineCount);
                for (int i = 0; i < lineCount; i++)
                {
                    ReportLine l = r.Lines[i];
                    Put(sb, l.ItemId);
                    Put(sb, l.ItemName);
                    Put(sb, l.Action.ToString());
                    Put(sb, l.Quantity);
                    Put(sb, l.Total);
                    Put(sb, l.Profit.HasValue ? l.Profit.Value.ToString(CultureInfo.InvariantCulture) : string.Empty);
                    Put(sb, l.Reason.ToString());
                    Put(sb, l.ReasonDetail);
                    int nearbyCount = withNearby ? l.NearbyBest.Count : 0;
                    Put(sb, nearbyCount);
                    for (int k = 0; k < nearbyCount; k++)
                    {
                        NearbyPrice n = l.NearbyBest[k];
                        Put(sb, n.TownName);
                        Put(sb, n.Price);
                        Put(sb, n.Distance);
                    }
                }
            }
            return sb.ToString();
        }

        /// <summary>The reports in stored order; an empty list for null, empty, foreign or damaged data.</summary>
        public static List<TradeRunReport> Read(string data, Action<string> log = null)
        {
            if (string.IsNullOrEmpty(data))
            {
                return new List<TradeRunReport>();
            }

            try
            {
                var reader = new Reader(data);
                string header = reader.Next();
                if (header != Header && header != HeaderV1 && header != HeaderV2)
                {
                    Note(log, "unknown header");
                    return new List<TradeRunReport>();
                }

                int count = reader.NextCount();
                var reports = new List<TradeRunReport>();
                for (int i = 0; i < count; i++)
                {
                    var r = new TradeRunReport
                    {
                        Town = reader.Next(),
                        Day = reader.NextInt(),
                        AtSea = reader.NextInt() != 0,
                        GoldBefore = reader.NextInt(),
                        GoldAfter = reader.NextInt(),
                        WeightBefore = reader.NextFloat(),
                        WeightAfter = reader.NextFloat(),
                        Capacity = reader.NextFloat(),
                        SpeedBefore = reader.NextFloat(),
                        SpeedAfter = reader.NextFloat(),
                        Aborted = reader.NextInt() != 0
                    };
                    if (header != HeaderV1)
                    {
                        string floor = reader.Next();
                        r.CashFloor = floor.Length == 0 ? (int?)null : int.Parse(floor, CultureInfo.InvariantCulture);
                    }
                    if (header == Header)
                    {
                        string grainDays = reader.Next();
                        r.GrainDays = grainDays.Length == 0 ? (int?)null : int.Parse(grainDays, CultureInfo.InvariantCulture);
                        string grainTarget = reader.Next();
                        r.GrainTarget = grainTarget.Length == 0 ? (int?)null : int.Parse(grainTarget, CultureInfo.InvariantCulture);
                    }

                    int lineCount = reader.NextCount();
                    for (int j = 0; j < lineCount; j++)
                    {
                        r.Lines.Add(ReadLine(reader));
                    }
                    reports.Add(r);
                }

                if (!reader.AtEnd)
                {
                    Note(log, "data after the last report");
                    return new List<TradeRunReport>();
                }
                return reports;
            }
            catch (FormatException e)
            {
                Note(log, e.Message);
                return new List<TradeRunReport>();
            }
            catch (OverflowException e)
            {
                Note(log, e.Message);
                return new List<TradeRunReport>();
            }
            catch (ArgumentException e)
            {
                Note(log, e.Message);
                return new List<TradeRunReport>();
            }
        }

        private static void Note(Action<string> log, string why)
        {
            if (log != null)
            {
                log("Trade report history: stored data could not be read and is dropped (" + why + ")");
            }
        }

        private static ReportLine ReadLine(Reader reader)
        {
            var line = new ReportLine
            {
                ItemId = reader.Next(),
                ItemName = reader.Next()
            };

            ReportAction action;
            if (!Enum.TryParse(reader.Next(), false, out action) || !Enum.IsDefined(typeof(ReportAction), action))
            {
                throw new FormatException("Unknown report action");
            }
            line.Action = action;
            line.Quantity = reader.NextInt();
            line.Total = reader.NextInt();
            string profit = reader.Next();
            line.Profit = profit.Length == 0 ? (int?)null : int.Parse(profit, NumberStyles.Integer, CultureInfo.InvariantCulture);

            // A reason a later version added (or removed) is not worth losing the whole history over.
            ReportReason reason;
            line.Reason = Enum.TryParse(reader.Next(), false, out reason) && Enum.IsDefined(typeof(ReportReason), reason)
                ? reason
                : ReportReason.None;
            string detail = reader.Next();
            line.ReasonDetail = detail.Length == 0 ? null : detail;

            int nearbyCount = reader.NextCount();
            var nearby = new NearbyPrice[nearbyCount];
            for (int k = 0; k < nearbyCount; k++)
            {
                nearby[k] = new NearbyPrice(reader.Next(), reader.NextInt(), reader.NextFloat());
            }
            line.NearbyBest = nearby;
            return line;
        }

        private static void Put(StringBuilder sb, string value)
        {
            string v = value ?? string.Empty;
            sb.Append(v.Length.ToString(CultureInfo.InvariantCulture)).Append(':').Append(v);
        }

        private static void Put(StringBuilder sb, int value)
        {
            Put(sb, value.ToString(CultureInfo.InvariantCulture));
        }

        private static void Put(StringBuilder sb, float value)
        {
            Put(sb, value.ToString("R", CultureInfo.InvariantCulture));
        }

        /// <summary>Reads "length:text" tokens; any malformed token throws <see cref="FormatException"/>.</summary>
        private sealed class Reader
        {
            private readonly string _data;
            private int _pos;

            public Reader(string data)
            {
                _data = data;
            }

            public bool AtEnd
            {
                get { return _pos == _data.Length; }
            }

            public string Next()
            {
                int colon = _data.IndexOf(':', _pos);
                if (colon <= _pos || colon - _pos > 9)
                {
                    throw new FormatException("Token length missing");
                }

                int length = 0;
                for (int i = _pos; i < colon; i++)
                {
                    char c = _data[i];
                    if (c < '0' || c > '9')
                    {
                        throw new FormatException("Token length is not a number");
                    }
                    length = length * 10 + (c - '0');
                }

                int start = colon + 1;
                if (length > _data.Length - start)
                {
                    throw new FormatException("Token runs past the end");
                }
                _pos = start + length;
                return _data.Substring(start, length);
            }

            public int NextInt()
            {
                return int.Parse(Next(), NumberStyles.Integer, CultureInfo.InvariantCulture);
            }

            public int NextCount()
            {
                int count = NextInt();
                if (count < 0 || count > MaxCount)
                {
                    throw new FormatException("Count out of range");
                }
                return count;
            }

            public float NextFloat()
            {
                return float.Parse(Next(), NumberStyles.Float, CultureInfo.InvariantCulture);
            }
        }
    }
}
