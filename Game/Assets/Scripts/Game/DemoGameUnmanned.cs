using TerribleTransit.Sim;
using TerribleTransit.Stations;
using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>
    /// A bus nobody drives does not drive itself (DR-0021, the owner's playtest): it is brought to a gentle stand and held there
    /// until somebody takes the wheel. Automated runs leave <see cref="DriverlessStops"/> off and let Clunky Auto drive whole routes.
    /// </summary>
    public sealed partial class DemoGame
    {
        /// <summary>On for a played game.</summary>
        public bool DriverlessStops { get; set; }
        bool _saidUnmanned, _saidWaiting;

        void TickUnmanned(float speedMps)
        {
            bool empty = DriverlessStops && Cockpit.Operator.IsNone;
            Bus.Controller.AutoCapMps = !empty ? float.PositiveInfinity
                : Parked ? 0f : Mathf.Max(0f, speedMps - DrivingController.HoldBrakeMps2 * Time.fixedDeltaTime);
            if (!empty) { ResetUnmanned(); return; }
            bool stood = speedMps < DemoShift.DockSpeedMps;
            if (!_saidUnmanned && !stood) { _saidUnmanned = true; Announce("hud.unmanned.next_stop"); }
            if (stood && !_saidWaiting) { _saidWaiting = true; Announce("hud.unmanned.waiting"); }
        }

        void ResetUnmanned() { _saidUnmanned = _saidWaiting = false; }

        /// <summary>Nobody at the wheel of a sound bus: it stands because the crew let it, and the recovery layer leaves it alone.</summary>
        bool LeftStanding => DriverlessStops && Cockpit.Operator.IsNone && !BrokenDown && !Shift.Damage.AnyFailed;
    }
}
