namespace AutoTrader.Warehouse
{
    /// <summary>Adds up the warehouse sales of one game day for its one chat line. Not saved: each sale is already in
    /// the mod log.</summary>
    public sealed class WarehouseDayTally
    {
        private int _units;
        private int _gold;

        public void Add(int units, int gold)
        {
            _units += units;
            _gold += gold;
        }

        /// <summary>The sales since the last call; false when there were none.</summary>
        public bool TryTake(out int units, out int gold)
        {
            units = _units;
            gold = _gold;
            _units = 0;
            _gold = 0;
            return units > 0;
        }
    }
}
