using System;
using System.Collections.Generic;
using System.Globalization;
using AutoTrader.Report;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core.ViewModelCollection.Information;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace AutoTrader.UI
{
    /// <summary>
    /// Data source of the trade report window (prefab AutoTraderSpeedTradeReport). Shows one run of the
    /// history at a time, newest first, and one of its three tabs.
    /// </summary>
    public sealed class TradeReportVM : ViewModel
    {
        private const int TabBought = 0;
        private const int TabSold = 1;
        private const int TabKept = 2;

        private readonly IReadOnlyList<TradeRunReport> _history;
        private readonly Action _close;
        private readonly CultureInfo _culture = GameCulture();
        private readonly MBBindingList<TradeReportRowVM> _rows = new MBBindingList<TradeReportRowVM>();

        private TradeReportView _view;
        private int _runIndex; // 0-based, 0 = newest
        private int _tab = TabBought;

        private string _contextText = string.Empty;
        // Colour properties start valid: Gauntlet binds them on the empty state too, and its colour parser
        // throws on "" (the window then never opens).
        private string _netGoldText = string.Empty;
        private string _netGoldColor = ColorOf(ReportStatus.Neutral);
        private string _profitText = string.Empty;
        private string _profitColor = ColorOf(ReportStatus.Neutral);
        private string _cargoLabel = string.Empty;
        private string _cargoBeforeText = string.Empty;
        private string _cargoAfterText = string.Empty;
        private string _cargoAfterColor = ColorOf(ReportStatus.Neutral);
        private string _speedBeforeText = string.Empty;
        private string _speedAfterText = string.Empty;
        private string _grainLabel = string.Empty;
        private HintViewModel _speedHint;
        private string _cashFloorText = string.Empty;
        private string _investedText = string.Empty;
        private string _grainDaysText = string.Empty;
        private string _speedColor = ColorOf(ReportStatus.Neutral);
        private string _boughtTabText = string.Empty;
        private string _soldTabText = string.Empty;
        private string _keptTabText = string.Empty;
        private bool _cargoOver;
        private bool _hasRuns;
        private bool _isAborted;
        private readonly bool _firstIsPending;
        private bool _isPendingShown;
        private float _listHeight;
        private float _popupHeight = ReportListSize.PopupFullHeight;
        private bool _isListEmpty;
        private bool _canShowNewer;
        private bool _canShowOlder;
        private bool _isBoughtSelected;
        private bool _isSoldSelected;
        private bool _isKeptSelected;

        /// <param name="firstIsPending">The first run of <paramref name="history"/> still waits for Done in the open trade
        /// screen: it is shown with the "applied with Done" note.</param>
        public TradeReportVM(IReadOnlyList<TradeRunReport> history, Action close, bool firstIsPending = false)
        {
            _history = history ?? new TradeRunReport[0];
            _close = close;
            _firstIsPending = firstIsPending && _history.Count > 0;
            _hasRuns = _history.Count > 0;

            // Static texts and hints, created once.
            TitleText = new TextObject(ReportTexts.Title).ToString();
            EmptyText = new TextObject(ReportTexts.EmptyState).ToString();
            AbortedText = new TextObject(ReportTexts.AbortedNote).ToString();
            PendingText = new TextObject(ReportTexts.PendingNote).ToString();
            TabEmptyText = new TextObject(ReportTexts.TabEmpty).ToString();
            SummaryHeader = new TextObject(ReportTexts.SectionSummary).ToString();
            GoodsHeader = new TextObject(ReportTexts.SectionGoods).ToString();
            DoneText = new TextObject(ReportTexts.Done).ToString();
            NetGoldLabel = new TextObject(ReportTexts.LabelNetGold).ToString();
            ProfitLabel = new TextObject(ReportTexts.LabelRealisedProfit).ToString();
            SpeedLabel = new TextObject(ReportTexts.LabelSpeed).ToString();
            CashFloorLabel = new TextObject(ReportTexts.LabelCashFloor).ToString();
            InvestedLabel = new TextObject(ReportTexts.LabelInvested).ToString();
            ColumnBefore = new TextObject(ReportTexts.ColumnBefore).ToString();
            ColumnAfter = new TextObject(ReportTexts.ColumnAfter).ToString();
            ColumnItem = new TextObject(ReportTexts.ColumnItem).ToString();
            ColumnQuantity = new TextObject(ReportTexts.ColumnQuantity).ToString();
            ColumnPrice = new TextObject(ReportTexts.ColumnPrice).ToString();
            ColumnTotal = new TextObject(ReportTexts.ColumnTotal).ToString();
            ColumnProfit = new TextObject(ReportTexts.ColumnProfit).ToString();
            ColumnReason = new TextObject(ReportTexts.ColumnReason).ToString();

            CargoHint = new HintViewModel(new TextObject(ReportTexts.HintCargo), null);
            CashFloorHint = new HintViewModel(new TextObject(ReportTexts.HintCashFloor), null);
            GrainReserveHint = new HintViewModel(new TextObject(ReportTexts.HintGrainReserve), null);
            InvestedHint = new HintViewModel(new TextObject(ReportTexts.HintInvested), null);
            NetGoldHint = new HintViewModel(new TextObject(ReportTexts.HintNetGold), null);
            ProfitHint = new HintViewModel(new TextObject(ReportTexts.HintRealisedProfit), null);
            // The run arrows and the corner close button have no text label, so they need a hint (rubric 5).
            NewerHint = new HintViewModel(new TextObject(ReportTexts.HintNewerRun), null);
            OlderHint = new HintViewModel(new TextObject(ReportTexts.HintOlderRun), null);
            CloseHint = new HintViewModel(new TextObject(ReportTexts.Done), null);

            ShowRun(0);
        }

        /// <summary>"#RRGGBBAA": Gauntlet's Color parser needs the alpha pair, the rubric values have none.</summary>
        internal static string ColorOf(ReportStatus status)
        {
            return ReportColors.For(status) + "FF";
        }

        private void ShowRun(int runIndex)
        {
            _runIndex = runIndex;
            if (_hasRuns)
            {
                _view = TradeReportPresenter.Present(_history[runIndex], runIndex + 1, _history.Count, _culture);
            }
            else
            {
                _view = TradeReportPresenter.PresentEmpty();
            }

            if (_hasRuns)
            {
                // A day from a corrupt save entry would print vanilla's "ERROR: Text with id str_season_..."; show the town only.
                string place = _view.Day > 0
                    ? new TextObject(ReportTexts.TownAndDay)
                        .SetTextVariable("TOWN", AutoTraderHelpers.TextSafe(_view.Town))
                        .SetTextVariable("DATE", CampaignTime.Days(_view.Day).ToString()).ToString()
                    : AutoTraderHelpers.TextSafe(_view.Town);
                ContextText = place
                    + "  -  "
                    + new TextObject(ReportTexts.RunOf)
                        .SetTextVariable("I", _view.RunIndex.ToString(_culture))
                        .SetTextVariable("N", _view.RunCount.ToString(_culture)).ToString();
                NetGoldText = _view.NetGold.Text;
                NetGoldColor = ColorOf(_view.NetGold.Status);
                ProfitText = _view.RealisedProfit.Text;
                ProfitColor = ColorOf(_view.RealisedProfit.Status);
                CargoLabel = LabelWithNumber(ReportTexts.LabelCargo, _view.CapacityText);
                CargoBeforeText = _view.CargoBeforeText;
                CargoAfterText = _view.CargoAfterText;
                CargoAfterColor = ColorOf(_view.CargoStatus);
                InvestedText = _view.InvestedText;
                CargoOver = _view.CargoOverCapacity;
                SpeedBeforeText = _view.SpeedBeforeText;
                SpeedAfterText = _view.SpeedAfterText;
                SpeedHint = new HintViewModel(new TextObject(ReportTexts.HintSpeed).SetTextVariable("DELTA", _view.SpeedDeltaText), null);
                SpeedColor = ColorOf(_view.SpeedStatus);
                CashFloorText = _view.CashFloorText;
                GrainLabel = LabelWithNumber(ReportTexts.LabelGrainReserve, _view.GrainTargetText);
                GrainDaysText = _view.GrainDaysText;
                IsAborted = _view.Aborted;
                BoughtTabText = TabText(ReportTexts.TabBought, _view.Bought.Count);
                SoldTabText = TabText(ReportTexts.TabSold, _view.Sold.Count);
                KeptTabText = TabText(ReportTexts.TabKept, _view.Kept.Count);
            }
            IsPendingShown = _firstIsPending && _hasRuns && _runIndex == 0;
            int fullestTab = _view.LongestList;
            ListHeight = ReportListSize.Height(fullestTab, IsAborted, IsPendingShown);
            PopupHeight = _hasRuns ? ReportListSize.PopupHeight(fullestTab, IsAborted, IsPendingShown) : ReportListSize.PopupFullHeight;
            CanShowNewer = _runIndex > 0;
            CanShowOlder = _hasRuns && _runIndex < _history.Count - 1;
            SelectTab(_tab);
        }

        private string TabText(string raw, int count)
        {
            return new TextObject(raw).SetTextVariable("N", count.ToString(_culture)).ToString();
        }

        private static string LabelWithNumber(string raw, string number)
        {
            return new TextObject(raw).SetTextVariable("N", number).ToString();
        }

        // The game's text language decides the number format, not the Windows culture.
        private static CultureInfo GameCulture()
        {
            try
            {
                return ReportCulture.FromLanguageId(MBTextManager.ActiveTextLanguage);
            }
            catch (Exception e)
            {
                AutoTraderHelpers.LogError("TradeReportVM.GameCulture", e);
                AutoTraderHelpers.PrintDebugMessage("Trade report: language lookup failed, using invariant numbers: " + e.Message);
                return CultureInfo.InvariantCulture;
            }
        }

        private void SelectTab(int tab)
        {
            _tab = tab;
            IsBoughtSelected = tab == TabBought;
            IsSoldSelected = tab == TabSold;
            IsKeptSelected = tab == TabKept;

            foreach (TradeReportRowVM old in _rows)
            {
                old.OnFinalize();
            }
            _rows.Clear();
            if (_hasRuns)
            {
                IReadOnlyList<ReportRowView> source = tab == TabSold ? _view.Sold : tab == TabKept ? _view.Kept : _view.Bought;
                foreach (ReportRowView row in source)
                {
                    _rows.Add(new TradeReportRowVM(row));
                }
            }
            IsListEmpty = _hasRuns && _rows.Count == 0;
        }

        // --- commands --------------------------------------------------------

        public void ExecuteSelectBought() { SelectTab(TabBought); ProofTab("bought"); }
        public void ExecuteSelectSold() { SelectTab(TabSold); ProofTab("sold"); }
        public void ExecuteSelectKept() { SelectTab(TabKept); ProofTab("kept"); }

        // Proof log: the click and its result (the tab now shown and its row count).
        private void ProofTab(string tab)
        {
            AutoTraderHelpers.Proof("ui", "click tab " + tab + " -> run " + (_runIndex + 1) + "/" + _history.Count + " rows=" + _rows.Count);
        }

        /// <summary>"&lt;": the next newer run.</summary>
        public void ExecuteShowNewer()
        {
            if (CanShowNewer) { ShowRun(_runIndex - 1); }
            AutoTraderHelpers.Proof("ui", "click newer run -> run " + (_runIndex + 1) + "/" + _history.Count);
        }

        /// <summary>"&gt;": the next older run.</summary>
        public void ExecuteShowOlder()
        {
            if (CanShowOlder) { ShowRun(_runIndex + 1); }
            AutoTraderHelpers.Proof("ui", "click older run -> run " + (_runIndex + 1) + "/" + _history.Count);
        }

        public void ExecuteClose()
        {
            AutoTraderHelpers.Proof("ui", "click close/done");
            if (_close != null) { _close(); }
        }

        public override void OnFinalize()
        {
            base.OnFinalize();
            foreach (TradeReportRowVM row in _rows)
            {
                row.OnFinalize();
            }
            _rows.Clear();
        }

        // --- properties ------------------------------------------------------

        [DataSourceProperty] public string TitleText { get; }
        [DataSourceProperty] public string EmptyText { get; }
        [DataSourceProperty] public string AbortedText { get; }
        [DataSourceProperty] public string PendingText { get; }
        [DataSourceProperty] public string TabEmptyText { get; }
        [DataSourceProperty] public string DoneText { get; }
        [DataSourceProperty] public string SummaryHeader { get; }
        [DataSourceProperty] public string GoodsHeader { get; }
        [DataSourceProperty] public string NetGoldLabel { get; }
        [DataSourceProperty] public string ProfitLabel { get; }
        [DataSourceProperty] public string SpeedLabel { get; }
        [DataSourceProperty] public string CashFloorLabel { get; }
        [DataSourceProperty] public string ColumnBefore { get; }
        [DataSourceProperty] public string ColumnAfter { get; }
        [DataSourceProperty] public string InvestedLabel { get; }
        [DataSourceProperty] public HintViewModel InvestedHint { get; }
        [DataSourceProperty] public string ColumnItem { get; }
        [DataSourceProperty] public string ColumnQuantity { get; }
        [DataSourceProperty] public string ColumnPrice { get; }
        [DataSourceProperty] public string ColumnTotal { get; }
        [DataSourceProperty] public string ColumnProfit { get; }
        [DataSourceProperty] public string ColumnReason { get; }
        [DataSourceProperty] public HintViewModel CargoHint { get; }
        [DataSourceProperty] public HintViewModel CashFloorHint { get; }
        [DataSourceProperty] public HintViewModel GrainReserveHint { get; }
        [DataSourceProperty] public HintViewModel NetGoldHint { get; }
        [DataSourceProperty] public HintViewModel ProfitHint { get; }
        [DataSourceProperty] public HintViewModel NewerHint { get; }
        [DataSourceProperty] public HintViewModel OlderHint { get; }
        [DataSourceProperty] public HintViewModel CloseHint { get; }

        [DataSourceProperty] public MBBindingList<TradeReportRowVM> Rows { get { return _rows; } }

        [DataSourceProperty] public bool IsEmpty { get { return !_hasRuns; } }

        [DataSourceProperty] public bool HasRuns { get { return _hasRuns; } }

        [DataSourceProperty]
        public string ContextText
        {
            get { return _contextText; }
            private set { if (_contextText != value) { _contextText = value; OnPropertyChangedWithValue(value, "ContextText"); } }
        }

        [DataSourceProperty]
        public string NetGoldText
        {
            get { return _netGoldText; }
            private set { if (_netGoldText != value) { _netGoldText = value; OnPropertyChangedWithValue(value, "NetGoldText"); } }
        }

        [DataSourceProperty]
        public string NetGoldColor
        {
            get { return _netGoldColor; }
            private set { if (_netGoldColor != value) { _netGoldColor = value; OnPropertyChangedWithValue(value, "NetGoldColor"); } }
        }

        [DataSourceProperty]
        public string ProfitText
        {
            get { return _profitText; }
            private set { if (_profitText != value) { _profitText = value; OnPropertyChangedWithValue(value, "ProfitText"); } }
        }

        [DataSourceProperty]
        public string ProfitColor
        {
            get { return _profitColor; }
            private set { if (_profitColor != value) { _profitColor = value; OnPropertyChangedWithValue(value, "ProfitColor"); } }
        }

        [DataSourceProperty]
        public string CargoLabel
        {
            get { return _cargoLabel; }
            private set { if (_cargoLabel != value) { _cargoLabel = value; OnPropertyChangedWithValue(value, "CargoLabel"); } }
        }

        [DataSourceProperty]
        public string CargoBeforeText
        {
            get { return _cargoBeforeText; }
            private set { if (_cargoBeforeText != value) { _cargoBeforeText = value; OnPropertyChangedWithValue(value, "CargoBeforeText"); } }
        }

        [DataSourceProperty]
        public string CargoAfterText
        {
            get { return _cargoAfterText; }
            private set { if (_cargoAfterText != value) { _cargoAfterText = value; OnPropertyChangedWithValue(value, "CargoAfterText"); } }
        }

        [DataSourceProperty]
        public string CargoAfterColor
        {
            get { return _cargoAfterColor; }
            private set { if (_cargoAfterColor != value) { _cargoAfterColor = value; OnPropertyChangedWithValue(value, "CargoAfterColor"); } }
        }

        [DataSourceProperty]
        public bool CargoOver
        {
            get { return _cargoOver; }
            private set { if (_cargoOver != value) { _cargoOver = value; OnPropertyChangedWithValue(value, "CargoOver"); } }
        }

        [DataSourceProperty]
        public string CashFloorText
        {
            get { return _cashFloorText; }
            private set { if (_cashFloorText != value) { _cashFloorText = value; OnPropertyChangedWithValue(value, "CashFloorText"); } }
        }

        [DataSourceProperty]
        public string InvestedText
        {
            get { return _investedText; }
            private set { if (_investedText != value) { _investedText = value; OnPropertyChangedWithValue(value, "InvestedText"); } }
        }

        [DataSourceProperty]
        public string GrainLabel
        {
            get { return _grainLabel; }
            private set { if (_grainLabel != value) { _grainLabel = value; OnPropertyChangedWithValue(value, "GrainLabel"); } }
        }

        [DataSourceProperty]
        public string GrainDaysText
        {
            get { return _grainDaysText; }
            private set { if (_grainDaysText != value) { _grainDaysText = value; OnPropertyChangedWithValue(value, "GrainDaysText"); } }
        }

        [DataSourceProperty]
        public string SpeedBeforeText
        {
            get { return _speedBeforeText; }
            private set { if (_speedBeforeText != value) { _speedBeforeText = value; OnPropertyChangedWithValue(value, "SpeedBeforeText"); } }
        }

        [DataSourceProperty]
        public string SpeedAfterText
        {
            get { return _speedAfterText; }
            private set { if (_speedAfterText != value) { _speedAfterText = value; OnPropertyChangedWithValue(value, "SpeedAfterText"); } }
        }

        [DataSourceProperty]
        public HintViewModel SpeedHint
        {
            get { return _speedHint; }
            private set { if (_speedHint != value) { _speedHint = value; OnPropertyChangedWithValue(value, "SpeedHint"); } }
        }

        [DataSourceProperty]
        public string SpeedColor
        {
            get { return _speedColor; }
            private set { if (_speedColor != value) { _speedColor = value; OnPropertyChangedWithValue(value, "SpeedColor"); } }
        }

        [DataSourceProperty]
        public bool IsAborted
        {
            get { return _isAborted; }
            private set { if (_isAborted != value) { _isAborted = value; OnPropertyChangedWithValue(value, "IsAborted"); } }
        }

        /// <summary>The shown run is the one that waits for Done in the open trade screen (the "applied with Done" note).</summary>
        [DataSourceProperty]
        public bool IsPendingShown
        {
            get { return _isPendingShown; }
            private set { if (_isPendingShown != value) { _isPendingShown = value; OnPropertyChangedWithValue(value, "IsPendingShown"); } }
        }

        [DataSourceProperty]
        public float PopupHeight
        {
            get { return _popupHeight; }
            private set { if (_popupHeight != value) { _popupHeight = value; OnPropertyChangedWithValue(value, "PopupHeight"); } }
        }

        [DataSourceProperty]
        public float ListHeight
        {
            get { return _listHeight; }
            private set { if (_listHeight != value) { _listHeight = value; OnPropertyChangedWithValue(value, "ListHeight"); } }
        }

        [DataSourceProperty]
        public bool IsListEmpty
        {
            get { return _isListEmpty; }
            private set { if (_isListEmpty != value) { _isListEmpty = value; OnPropertyChangedWithValue(value, "IsListEmpty"); } }
        }

        [DataSourceProperty]
        public bool CanShowNewer
        {
            get { return _canShowNewer; }
            private set
            {
                if (_canShowNewer != value)
                {
                    _canShowNewer = value;
                    OnPropertyChangedWithValue(value, "CanShowNewer");
                }
            }
        }

        [DataSourceProperty]
        public bool CanShowOlder
        {
            get { return _canShowOlder; }
            private set
            {
                if (_canShowOlder != value)
                {
                    _canShowOlder = value;
                    OnPropertyChangedWithValue(value, "CanShowOlder");
                }
            }
        }

        [DataSourceProperty]
        public string BoughtTabText
        {
            get { return _boughtTabText; }
            private set { if (_boughtTabText != value) { _boughtTabText = value; OnPropertyChangedWithValue(value, "BoughtTabText"); } }
        }

        [DataSourceProperty]
        public string SoldTabText
        {
            get { return _soldTabText; }
            private set { if (_soldTabText != value) { _soldTabText = value; OnPropertyChangedWithValue(value, "SoldTabText"); } }
        }

        [DataSourceProperty]
        public string KeptTabText
        {
            get { return _keptTabText; }
            private set { if (_keptTabText != value) { _keptTabText = value; OnPropertyChangedWithValue(value, "KeptTabText"); } }
        }

        [DataSourceProperty]
        public bool IsBoughtSelected
        {
            get { return _isBoughtSelected; }
            private set { if (_isBoughtSelected != value) { _isBoughtSelected = value; OnPropertyChangedWithValue(value, "IsBoughtSelected"); } }
        }

        [DataSourceProperty]
        public bool IsSoldSelected
        {
            get { return _isSoldSelected; }
            private set { if (_isSoldSelected != value) { _isSoldSelected = value; OnPropertyChangedWithValue(value, "IsSoldSelected"); } }
        }

        [DataSourceProperty]
        public bool IsKeptSelected
        {
            get { return _isKeptSelected; }
            private set { if (_isKeptSelected != value) { _isKeptSelected = value; OnPropertyChangedWithValue(value, "IsKeptSelected"); } }
        }
    }
}
