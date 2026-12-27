namespace TerribleTransit.Game
{
    /// <summary>The night shift, played alone for now: a session would need the host to tell the clients about it.</summary>
    public sealed partial class DemoGame
    {
        /// <summary>The night shift is chosen for the next spawned bus. Choosing anything else clears it.</summary>
        public bool NightShift { get; private set; }
        /// <summary>Played alone, in the full game, with free driving on.</summary>
        public bool NightShiftOffered => !DemoMode && FreeRoam && (Net == null || Net.Session == null);

        public bool SelectNightShift()
        {
            if (!NightShiftOffered || !SelectLevel(0)) return false;
            NightShift = true;
            return true;
        }

        // the rules of the shift being built, or null for anything but a night shift
        NightRules NightRulesNow => NightShift && Run == null && NightShiftOffered ? new NightRules() : null;

        /// <summary>The driver calls it a night: the shift is booked once.</summary>
        public void EndNightShift()
        {
            if (Shift == null || Shift.Night == null || Shift.Finished) return;
            Shift.EndShift();
            if (ShiftStars == 0) BookShift();
            Menu?.Reshape();
        }
    }
}
