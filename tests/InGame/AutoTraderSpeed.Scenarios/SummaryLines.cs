using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace AutoTraderSpeed.Scenarios
{
    /// <summary>
    /// The run summaries of the mod log, one per run. A run's chat line is written as the proof line "[chat] ..." (proof
    /// log on), as the plain line (proof log off), or as both (proof log and Debug logging on). Engine-free, so the unit
    /// tests cover all three.
    /// </summary>
    internal static class SummaryLines
    {
        private static readonly Regex Summary = new Regex(
            @"AutoTrader: sold (\d+), bought (\d+) items, net ([+-]?\d[\d.,\u00a0]*) gold", RegexOptions.CultureInvariant);

        private const string ProofPrefix = "[chat] ";

        /// <summary>Groups: 1 = units sold, 2 = units bought, 3 = net gold.</summary>
        public static List<Match> Matches(string log)
        {
            ILookup<bool, Match> byForm = Summary.Matches(log).Cast<Match>().ToLookup(m => IsProofLine(log, m.Index));
            List<Match> plain = byForm[false].ToList();
            List<Match> proof = byForm[true].ToList();
            // Where both forms are written they pair up one to one; else only one of them is there.
            return proof.Count > plain.Count ? proof : plain;
        }

        private static bool IsProofLine(string log, int index)
        {
            int lineStart = log.LastIndexOf('\n', index) + 1;
            return string.CompareOrdinal(log, lineStart, ProofPrefix, 0, ProofPrefix.Length) == 0;
        }
    }
}
