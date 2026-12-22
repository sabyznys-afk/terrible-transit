using TerribleTransit.Contracts;
using TerribleTransit.Stations;
using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>
    /// The manual gearbox option (lever mode, see Documentation/GEARBOX.md): applies <see cref="GameSettings.ManualGearbox"/> to the bus's DrivingController.
    /// A remote driver and a replica cannot send shift pulses (no network change), so the box is forced automatic unless the LOCAL player sits at the wheel on a solo or host machine.
    /// </summary>
    public sealed partial class DemoGame
    {
        /// <summary>True when this machine's own player is the driver and this machine runs the simulation.</summary>
        public bool ManualGearboxAllowed => Bus != null && Cockpit != null && !Replica && !Me.IsNone && Cockpit.Operator == Me;

        /// <summary>Gearbox-lever mode of the running bus (false for a remote driver, a replica, or when the option is off).</summary>
        public bool ManualGearboxActive => Bus != null && Bus.Controller != null && Bus.Controller.IsManual;

        /// <summary>The settings switch changed: applies it at once. Also called every frame, because every restart builds a new controller.</summary>
        public void ApplyGearbox()
        {
            var c = Bus != null ? Bus.Controller : null; if (c == null || Settings == null) return;
            c.SetManual(Settings.ManualGearbox); c.ManualAllowed = ManualGearboxAllowed;
            _lever?.Tick(c.IsManual && FirstPerson && Station == StationId.Driver, c.Gear, c.Drive.Spec.GearCount, Time.deltaTime);
        }
    }
}
