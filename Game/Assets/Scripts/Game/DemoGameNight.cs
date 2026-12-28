namespace TerribleTransit.Game
{
    /// <summary>
    /// The night shift, alone or as the host of a session. The host alone runs, ends and books it; a client is told which
    /// kind of shift it joins by the start parameters and books the host's receipt.
    /// </summary>
    public sealed partial class DemoGame
    {
        /// <summary>The night shift is chosen for the next spawned bus. Choosing anything else clears it.</summary>
        public bool NightShift { get; private set; }
        /// <summary>Played alone or hosted, in the full game, with free driving on, and no lost shift waiting to be resumed.</summary>
        public bool NightShiftOffered => !DemoMode && FreeRoam && _resume == null && (Net == null || Net.Session == null || Net.Session.IsHost);
        /// <summary>The next shift started from here is a night shift.</summary>
        public bool NightChosen => NightShift && NightShiftOffered;

        public bool SelectNightShift()
        {
            if (!NightShiftOffered || !SelectLevel(0)) return false;
            NightShift = true;
            return true;
        }

        /// <summary>
        /// ShiftStartParams.Stage of a night shift: the stage field already carries the level (DR-0009), and no level is
        /// negative, so no message changes shape. It is sent at the start and again to whoever joins or rejoins.
        /// </summary>
        public const int NightStage = -1;
        bool _netNight;          // client: the running shift is a night shift
        bool _netCounted;        // client: the host's receipt says the night was long enough to count

        /// <summary>
        /// Which stops a client marks on a night shift. The host does not send which are served, so a client marks the next
        /// stop and every stop somebody stands at: an open stop with nobody at it is marked only while it is the next one.
        /// </summary>
        public static bool MarkedFromView(ShiftView view, int stop)
        {
            if (view.NextStop == stop) return true;
            foreach (var p in view.Passengers) if (p.Stop == stop) return true;
            return false;
        }

        /// <summary>This screen shows the gold marker over the stop.</summary>
        public bool StopMarkerShown(int stop) =>
            _markers != null && stop >= 0 && stop < _markers.transform.childCount && _markers.transform.GetChild(stop).gameObject.activeSelf;

        // the rules of the shift being built, or null for anything but a night shift
        NightRules NightRulesNow => (IsNetClient ? _netNight : NightChosen && Run == null) ? new NightRules() : null;

        /// <summary>The driver (in a session, the host) calls it a night: the shift is booked once.</summary>
        public void EndNightShift()
        {
            if (IsNetClient || Replica) return;          // a client books only what the host's receipt says
            if (Shift == null || Shift.Night == null || Shift.Finished) return;
            Shift.EndShift();
            if (ShiftStars == 0) BookShift();
            Menu?.Reshape();
        }
    }
}
