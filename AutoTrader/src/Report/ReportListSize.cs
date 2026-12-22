namespace AutoTrader.Report
{
    /// <summary>
    /// Height of the trade report list: a whole number of rows, so a long list does not end in a cut row.
    /// </summary>
    public static class ReportListSize
    {
        /// <summary>Same value as the Row.Height constant of the prefab.</summary>
        public const int RowHeight = 59;

        /// <summary>Gap under each row plate (MarginBottom of RowTemplate in the prefab).</summary>
        public const int RowGap = 4;

        /// <summary>
        /// Height the vanilla Standard.ScrollablePanel does not show rows in: 20 above and 10 below the panel,
        /// 5 above and 5 below its ClipRect.
        /// </summary>
        public const int ScrollMargins = 40;

        /// <summary>A note line (aborted, pending) takes room above the list, so one row less fits.</summary>
        public static int VisibleRows(bool aborted, bool pending)
        {
            return aborted || pending ? 3 : 4;
        }

        public static int Height(bool aborted, bool pending)
        {
            return VisibleRows(aborted, pending) * (RowHeight + RowGap) + ScrollMargins;
        }
    }
}
