using System;
using System.Collections.Generic;
using AutoTrader.Diagnostics;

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

        /// <summary>Replaces <see cref="Stored"/> where the line carries the details, so the goods are named.</summary>
        public string StoredWithNames { get; set; }

        /// <summary>Stands in for <see cref="Summary"/> when the run traded nothing but has something to tell.</summary>
        public string NothingTraded { get; set; }

        /// <summary>Points to the trade report window.</summary>
        public string Hint { get; set; }

        /// <summary>What the trade report window shows (released, food, held, quest goods).</summary>
        public List<string> Details { get; } = new List<string>();

        /// <summary>Details that stay in the line although the window holds them: nothing led the player to the window.</summary>
        public List<string> KeptInChat { get; } = new List<string>();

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
            string stored = traded && windowHasDetails ? parts.Stored : parts.StoredWithNames ?? parts.Stored;
            if (traded)
            {
                Add(line, parts.Summary);
                Add(line, parts.Invested);
                Add(line, stored);
                if (!windowHasDetails)
                {
                    parts.Details.ForEach(d => Add(line, d));
                }
                if (windowHasDetails)
                {
                    parts.KeptInChat.ForEach(d => Add(line, d));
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
                Add(line, stored);
                parts.Details.ForEach(d => Add(line, d));
                if (line.Count > 0 && !string.IsNullOrEmpty(parts.NothingTraded))
                {
                    line.Insert(0, parts.NothingTraded);
                }
                parts.Warnings.ForEach(w => Add(line, w));
            }
            return line.Count == 0 ? null : string.Join(" ", line);
        }

        /// <summary>What the chat says about the error itself; the stack trace goes to the log only.</summary>
        public static string FailureDetail(Exception e)
        {
            return e.GetType().Name + ": " + ProofLines.Flatten(e.Message);
        }

        /// <summary>The one line of a run that threw: the failure message, then the warnings the run had collected.</summary>
        public static string Aborted(string failure, params string[] warnings)
        {
            var line = new List<string>();
            Add(line, failure);
            foreach (string warning in warnings)
            {
                Add(line, warning);
            }
            return string.Join(" ", line);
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
