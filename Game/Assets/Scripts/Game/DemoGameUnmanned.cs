namespace TerribleTransit.Game
{
    /// <summary>
    /// A bus nobody drives (host and offline): it stops at the next stop and waits there (<see cref="UnmannedStop"/>). After the
    /// recovery layer's usual wait for a parked bus (30 s, PROVISIONAL) Clunky Auto moves it on by one stop, so no shift can stick.
    /// </summary>
    public sealed partial class DemoGame
    {
        /// <summary>On for a played game; automated runs, which let Clunky Auto drive whole routes, ask for it.</summary>
        public bool DriverlessStops { get; set; }
        public UnmannedStop Unmanned { get; } = new UnmannedStop();
        bool _saidUnmanned, _saidWaiting;

        void TickUnmanned(float speedMps)
        {
            if (!DriverlessStops || !Cockpit.Operator.IsNone)
            {
                Bus.Controller.AutoCapMps = float.PositiveInfinity; ResetUnmanned(); return;
            }
            var bus = Bus.Controller.Bus;
            if (Parked) { Bus.Controller.AutoCapMps = 0f; return; }          // left standing by its driver: held already
            Bus.Controller.AutoCapMps = Unmanned.Cap(Roaming ? bus.RouteDistanceM : BusDistance, speedMps, _stopDistances, Shift.Served, !Roaming || bus.OnRoad);
            if (!_saidUnmanned && !Unmanned.Waiting) { _saidUnmanned = true; Announce("hud.unmanned.next_stop"); }
            if (Unmanned.Waiting && !_saidWaiting) { _saidWaiting = true; Announce("hud.unmanned.waiting"); }
            if (!Unmanned.Waiting) _saidWaiting = false;
        }

        // every new bus (leg, shift, restart) starts with nothing chosen: the stop it was making for is on the old road
        void ResetUnmanned() { Unmanned.Clear(); _saidUnmanned = _saidWaiting = false; }

        /// <summary>The bus stands because nobody drives it: the recovery layer treats it as parked and sends Clunky Auto on.</summary>
        bool StandsUnmanned => DriverlessStops && Cockpit.Operator.IsNone && Unmanned.Waiting;
    }
}
