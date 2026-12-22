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
    /// Decides the "trade automatically when entering a town" run: at most once per visit, which lasts from the main
    /// party entering a town until it leaves. Held in memory only; after a load the current town is marked with
    /// <see cref="AlreadyInside"/>. Engine-free so it is unit-tested.
    /// </summary>
    public sealed class TownEntryGate
    {
        private string _visit;
        private bool _waiting;
        private bool _entrySeen;

        public bool IsWaiting
        {
            get { return _waiting; }
        }

        /// <summary>True when the main party was seen entering this town in the current visit.</summary>
        public bool SawEntry(string townId)
        {
            return _entrySeen && string.Equals(_visit, townId, StringComparison.Ordinal);
        }

        /// <summary>A loaded game that already is inside a town: that visit never triggers a run.</summary>
        public void AlreadyInside(string townId)
        {
            _visit = townId;
            _waiting = false;
            _entrySeen = false;
        }

        /// <summary>The main party entered a town. A second event for the same visit changes nothing.</summary>
        public TownEntryResult Entered(string townId, bool enabled)
        {
            if (string.Equals(_visit, townId, StringComparison.Ordinal))
            {
                return TownEntryResult.None;
            }
            _visit = townId;
            _entrySeen = true;
            _waiting = enabled;
            return enabled ? TownEntryResult.Wait : TownEntryResult.SkipOff;
        }

        /// <summary>A menu carrying the manual trade option opened in <paramref name="townId"/>.</summary>
        /// <param name="tradeAllowed">The manual option's own condition: shown and enabled.</param>
        public TownEntryResult TradeMenuOpened(string townId, bool tradeAllowed)
        {
            if (!_waiting || !string.Equals(_visit, townId, StringComparison.Ordinal))
            {
                return TownEntryResult.None;
            }
            _waiting = false;
            return tradeAllowed ? TownEntryResult.Run : TownEntryResult.SkipNotAllowed;
        }

        /// <summary>The main party left the settlement: the visit is over.</summary>
        public TownEntryResult Left()
        {
            TownEntryResult result = _waiting ? TownEntryResult.SkipNoTradeMenu : TownEntryResult.None;
            _visit = null;
            _waiting = false;
            _entrySeen = false;
            return result;
        }

        /// <summary>
        /// Whether the manual trade option of a town or port menu is shown (before the game's own access rules). The
        /// automatic run replaces it in towns. The naval story's virtual port keeps it unless the visit's entry was seen,
        /// because without an entry there is no automatic run. Village menus do not ask.
        /// </summary>
        public static bool ShowMenuOption(bool autoTradeOn, bool isTown, bool isVirtualPort, bool entrySeen)
        {
            return !(autoTradeOn && isTown && (!isVirtualPort || entrySeen));
        }
    }
}
