using System;

namespace AutoTrader.Report
{
    /// <summary>
    /// Height of the trade report list and its popup: whole rows, as many as the fullest of the three tabs needs, so a
    /// long list does not end in a cut row, a short one leaves no empty table and switching tabs moves nothing.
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

        /// <summary>Height of the popup with the largest list; same value as the frame around PopupContainer.</summary>
        public const int PopupFullHeight = 940;

        /// <summary>A note line (aborted, pending) takes room above the list, so one row less fits.</summary>
        public static int VisibleRows(bool aborted, bool pending)
        {
            return aborted || pending ? 3 : 4;
        }

        /// <summary>Rows the list shows: those of the fullest tab, at least one (the "nothing in this list" text).</summary>
        public static int Rows(int fullestTab, bool aborted, bool pending)
        {
            return Math.Max(1, Math.Min(fullestTab, VisibleRows(aborted, pending)));
        }

        public static int Height(int fullestTab, bool aborted, bool pending)
        {
            return Rows(fullestTab, aborted, pending) * (RowHeight + RowGap) + ScrollMargins;
        }

        /// <summary>The popup is lower by the rows the list does not need; a note line has taken its row already.</summary>
        public static int PopupHeight(int fullestTab, bool aborted, bool pending)
        {
            int missing = VisibleRows(aborted, pending) - Rows(fullestTab, aborted, pending);
            return PopupFullHeight - missing * (RowHeight + RowGap);
        }
    }
}
