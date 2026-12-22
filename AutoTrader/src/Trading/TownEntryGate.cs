using System;

namespace AutoTrader.Trading
{
    /// <summary>What happens with a town visit's automatic trade run.</summary>
    public enum TownEntryResult
    {
        /// <summary>Nothing to decide (and nothing to log).</summary>
        None,
        /// <summary>A new visit: the run waits for the first menu that carries the manual trade option.</summary>
        Wait,
        Run,
        SkipOff,
        /// <summary>The manual option is hidden by the game's rules or disabled.</summary>
        SkipNotAllowed,
        /// <summary>The visit ended without any menu that carries the manual option (siege, army wait, ...).</summary>
        SkipNoTradeMenu
    }

    /// <summary>
    /// Decides the "trade automatically when entering a town" run: at most once per visit. A visit starts when the main
    /// party enters a town or, without that event (member of another lord's army), at the first trade menu. It ends when
    /// the party leaves or is found elsewhere. Held in memory only; after a load the current town is marked with
    /// <see cref="AlreadyInside"/>. Engine-free so it is unit-tested.
    /// </summary>
    public sealed class TownEntryGate
    {
        private string _visit;
        private bool _waiting;
        private bool _ruledOut;
        private bool _partyInside;

        /// <summary>The town of the running visit, or null.</summary>
        public string VisitTown
        {
            get { return _visit; }
        }

        /// <summary>
        /// True when this visit gets no run: the switch was off, the manual option not usable or the game loaded inside.
        /// </summary>
        public bool RunRuledOut(string townId)
        {
            return _ruledOut && IsVisit(townId);
        }

        /// <summary>A loaded game that already is inside a town: that visit never triggers a run.</summary>
        public void AlreadyInside(string townId)
        {
            Start(townId, false);
            // The manual option stays. PartyAt tells whether the party itself is inside or only the encounter.
            _ruledOut = true;
        }

        /// <summary>The main party entered a town. A second event for the same visit changes nothing.</summary>
        public TownEntryResult Entered(string townId, bool enabled)
        {
            if (IsVisit(townId))
            {
                return TownEntryResult.None;
            }
            Start(townId, enabled);
            _partyInside = true;
            _ruledOut = !enabled;
            return enabled ? TownEntryResult.Wait : TownEntryResult.SkipOff;
        }

        /// <summary>A menu carrying the manual trade option opened in <paramref name="townId"/>.</summary>
        /// <param name="enabled">The automatic trade switch as it is now.</param>
        /// <param name="tradeAllowed">The manual option's own condition: shown and enabled.</param>
        public TownEntryResult TradeMenuOpened(string townId, bool enabled, bool tradeAllowed)
        {
            if (!IsVisit(townId))
            {
                Start(townId, true);
            }
            if (!_waiting)
            {
                return TownEntryResult.None;
            }
            _waiting = false;
            _ruledOut = !enabled || !tradeAllowed;
            if (!enabled)
            {
                return TownEntryResult.SkipOff;
            }
            return tradeAllowed ? TownEntryResult.Run : TownEntryResult.SkipNotAllowed;
        }

        /// <summary>
        /// Ends a visit the game did not report as left. The party's own position counts once it was seen inside; a visit
        /// reached through the encounter alone lasts while the game's current settlement is still that town.
        /// </summary>
        /// <param name="partyTownId">The settlement the main party is in, or null.</param>
        /// <param name="hereTownId">The game's current settlement (encounter included), or null.</param>
        public TownEntryResult PartyAt(string partyTownId, string hereTownId)
        {
            if (_visit == null)
            {
                return TownEntryResult.None;
            }
            if (IsVisit(partyTownId))
            {
                _partyInside = true;
                return TownEntryResult.None;
            }
            return !_partyInside && IsVisit(hereTownId) ? TownEntryResult.None : Left();
        }

        /// <summary>The main party left the settlement: the visit is over.</summary>
        public TownEntryResult Left()
        {
            TownEntryResult result = _waiting ? TownEntryResult.SkipNoTradeMenu : TownEntryResult.None;
            Start(null, false);
            return result;
        }

        /// <summary>
        /// Whether the manual trade option of a town or port menu is shown (before the game's own access rules). The
        /// automatic run replaces it in towns, except in a visit that gets no run. Village menus do not ask.
        /// </summary>
        public static bool ShowMenuOption(bool autoTradeOn, bool isTown, bool runRuledOut)
        {
            return !(autoTradeOn && isTown && !runRuledOut);
        }

        private bool IsVisit(string townId)
        {
            return _visit != null && string.Equals(_visit, townId, StringComparison.Ordinal);
        }

        private void Start(string townId, bool waiting)
        {
            _visit = townId;
            _waiting = waiting;
            _ruledOut = false;
            _partyInside = false;
        }
    }
}
