using System.Collections.Generic;
using System.Linq;

namespace AutoTrader.Report
{
    /// <summary>The localized pieces of the chat line of one run; null or empty pieces are left out.</summary>
    public sealed class RunChatParts
    {
        /// <summary>Units sold and bought and the trade result.</summary>
        public string Summary { get; set; }

        /// <summary>Stands in for <see cref="Summary"/> when the run traded nothing but has something to tell.</summary>
        public string NothingTraded { get; set; }

        /// <summary>The setting asks for ship capacity and there is no fleet.</summary>
        public string NoFleet { get; set; }

        /// <summary>The quests could not be read.</summary>
        public string QuestsUnreadable { get; set; }

        /// <summary>Goods stored in the warehouse.</summary>
        public string Stored { get; set; }

        /// <summary>Goods sold to cover wages; set for a run without trade screen.</summary>
        public string WageSale { get; set; }

    }

    /// <summary>One run gives at most one chat line (docs/design/PRINZIPIEN.md, principle 8) of at most
    /// <see cref="MaxLength"/> characters. Long texts go to the trade report and the mod log only.</summary>
    public static class RunChatLine
    {
        public const int MaxLength = 90;

        /// <param name="traded">The run sold or bought at least one unit.</param>
        /// <returns>The line, or null when there is nothing to say.</returns>
        public static string Compose(bool traded, RunChatParts parts)
        {
            bool news = new[] { parts.NoFleet, parts.QuestsUnreadable, parts.Stored, parts.WageSale }
                .Any(piece => !string.IsNullOrEmpty(piece));
            if (!traded && !news)
            {
                return null;
            }

            // In order of priority: a piece that is listed first gets the room first.
            string[] ranked = { parts.QuestsUnreadable, parts.NoFleet, parts.WageSale, parts.Stored };
            return string.Join(" ", Fit(traded ? parts.Summary : parts.NothingTraded, ranked));
        }

        /// <summary>The one line of a run that threw: the failure message, then the warnings the run had collected,
        /// ranked as in <see cref="Compose"/>.</summary>
        public static string Aborted(string failure, string noFleet, string questsUnreadable)
        {
            return string.Join(" ", Fit(failure, new[] { questsUnreadable, noFleet }));
        }

        /// <summary>The notes the chat line does not carry word for word; they need a log line of their own.</summary>
        public static IEnumerable<string> Unshown(string line, IEnumerable<string> notes)
        {
            return notes.Where(note => !string.IsNullOrEmpty(note) && (line == null || !line.Contains(note)));
        }

        private static List<string> Fit(string head, IEnumerable<string> ranked)
        {
            var line = new List<string> { head };
            int length = head.Length;
            foreach (string piece in ranked)
            {
                if (!string.IsNullOrEmpty(piece) && length + 1 + piece.Length <= MaxLength)
                {
                    line.Add(piece);
                    length += 1 + piece.Length;
                }
            }
            return line;
        }
    }
}
