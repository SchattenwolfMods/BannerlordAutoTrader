using System;

namespace AutoTrader.Trading
{
    /// <summary>
    /// When the party waits in a town, decides if a food restock is due (docs/SPEC-GRAIN-RESERVE.md, "While waiting
    /// in a town"). One instance per campaign, state per visit, nothing is saved. Engine-free.
    /// </summary>
    public sealed class WaitRestockGate
    {
        /// <summary>Game hours until the next try after one that left the food short.</summary>
        public const int RetryHours = 24;

        private string _town;
        private double _attemptHour;
        private double _nextTryHour;
        private bool _reported;

        /// <summary>
        /// Total food days below which a restock runs: half the top-up target, so one purchase covers several days,
        /// but never below the grain reserve. 0 (both settings off) never triggers.
        /// </summary>
        public static int Threshold(int keepGrainDays, int keepFoodDays)
        {
            return Math.Max(keepGrainDays, (keepFoodDays + 1) / 2);
        }

        /// <summary>Below this many days the player is told that the market could not supply the party.</summary>
        public static int WarningFloor(int keepGrainDays)
        {
            return Math.Max(keepGrainDays, 1);
        }

        public bool Due(string town, bool restockOn, int foodDays, int threshold, double hourNow)
        {
            if (town != _town)
            {
                Left();
                _town = town;
            }
            return town != null && restockOn && foodDays < threshold && hourNow >= _nextTryHour;
        }

        /// <summary>Call before the run, so a run that throws is not repeated every hour.</summary>
        public void Attempted(double hourNow)
        {
            _attemptHour = hourNow;
            _nextTryHour = hourNow + RetryHours;
        }

        /// <summary>Call after the run with the food days it left. True when the shortage has to be reported now
        /// (once per visit).</summary>
        public bool Finished(int foodDays, int threshold, int warningFloor)
        {
            if (foodDays >= threshold)
            {
                _nextTryHour = _attemptHour;
            }
            if (foodDays >= warningFloor || _reported)
            {
                return false;
            }
            _reported = true;
            return true;
        }

        public void Left()
        {
            _town = null;
            _nextTryHour = 0;
            _reported = false;
        }
    }
}
