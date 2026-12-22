using System.Collections.Generic;

namespace AutoTrader.Report
{
    /// <summary>The localized pieces of the chat line of one run; null or empty pieces are left out.</summary>
    public sealed class RunChatParts
    {
        /// <summary>Units sold and bought and the trade result.</summary>
        public string Summary { get; set; }

        /// <summary>"Invested X gold in animals."; null when nothing was invested.</summary>
        public string Invested { get; set; }

        /// <summary>Goods stored in the warehouse; null when none.</summary>
        public string Stored { get; set; }

        /// <summary>Stands in for <see cref="Summary"/> when the run traded nothing but has something to tell.</summary>
        public string NothingTraded { get; set; }

        /// <summary>Points to the trade report window.</summary>
        public string Hint { get; set; }

        /// <summary>What the trade report window shows (released, food, held, quest goods).</summary>
        public List<string> Details { get; } = new List<string>();

        /// <summary>What the window does not show (no fleet, quests unreadable).</summary>
        public List<string> Warnings { get; } = new List<string>();
    }

    /// <summary>One run gives at most one chat line (docs/design/PRINZIPIEN.md, principle 8).</summary>
    public static class RunChatLine
    {
        /// <param name="traded">The run sold or bought at least one unit.</param>
        /// <param name="windowHasDetails">The trade report window will show the run, so the details stay out of the chat.</param>
        /// <returns>The line, or null when there is nothing to say.</returns>
        public static string Compose(bool traded, bool windowHasDetails, RunChatParts parts)
        {
            var line = new List<string>();
            if (traded)
            {
                Add(line, parts.Summary);
                Add(line, parts.Invested);
                Add(line, parts.Stored);
                if (!windowHasDetails)
                {
                    parts.Details.ForEach(d => Add(line, d));
                }
                parts.Warnings.ForEach(w => Add(line, w));
                if (windowHasDetails)
                {
                    Add(line, parts.Hint);
                }
            }
            else
            {
                // Without a trade there may be no report to open, so the line itself carries the details.
                Add(line, parts.Stored);
                parts.Details.ForEach(d => Add(line, d));
                if (line.Count > 0 && !string.IsNullOrEmpty(parts.NothingTraded))
                {
                    line.Insert(0, parts.NothingTraded);
                }
                parts.Warnings.ForEach(w => Add(line, w));
            }
            return line.Count == 0 ? null : string.Join(" ", line);
        }

        private static void Add(List<string> line, string piece)
        {
            if (!string.IsNullOrEmpty(piece))
            {
                line.Add(piece);
            }
        }
    }
}
