using System.Collections.Generic;
using TerribleTransit.Contracts;
using TerribleTransit.Sim;
using TerribleTransit.Stations;
using System.Linq;
using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>
    /// The manual gearbox (lever mode, see Documentation/GEARBOX.md) and its selector (DR-0023). The local driver's choice between
    /// automatic and manual is <see cref="GameSettings.ManualGearbox"/>; a remote driver's is what they last picked on their selector.
    /// Shift keys (X/Z) are not sent over the network, so a remote driver changes gear on the selector only.
    /// </summary>
    public sealed partial class DemoGame
    {
        /// <summary>The selector's D: the automatic gearbox.</summary>
        public const int GearAuto = -2;

        readonly HashSet<ulong> _manualDrivers = new HashSet<ulong>();
        GearSelectorView _selector;

        /// <summary>True when this machine's own player is the driver and this machine runs the simulation.</summary>
        public bool ManualGearboxAllowed => Bus != null && Cockpit != null && !Replica && !Me.IsNone && Cockpit.Operator == Me;

        /// <summary>Gearbox-lever mode of the running bus (false for a replica, a remote driver on automatic, or when the option is off).</summary>
        public bool ManualGearboxActive => Bus != null && Bus.Controller != null && Bus.Controller.IsManual;

        public bool GearSelectorOpen => _selector != null && _selector.Visible;
        public GearSelectorView GearSelector => _selector;

        /// <summary>What the box stands in: <see cref="GearAuto"/>, -1 reverse, 0 neutral or a forward gear. A client reads the host's.</summary>
        public int GearShown
        {
            get
            {
                if (Replica) return View.GearBox == 0 ? GearAuto : View.GearBox - 2;
                var c = Bus != null ? Bus.Controller : null;
                return c != null && c.IsManual ? c.Gear : GearAuto;
            }
        }

        /// <summary>Q: opens or closes the selector. Only the driver has one.</summary>
        public void ToggleGearSelector()
        {
            if (GearSelectorOpen) { _selector.Hide(); return; }
            if (Bus == null || Bus.Controller == null || Station != StationId.Driver) return;
            if (_selector == null)
            {
                _selector = new GameObject("GearSelectorHost").AddComponent<GearSelectorView>();
                _selector.transform.SetParent(transform, false);
                _selector.Picked += ChooseGear;
            }
            ShowSelector();
        }

        void ShowSelector() => _selector.Show(Bus.Controller.Drive.Spec.GearCount, GearShown, _loc.T, KeyBindings.KeyName(KeyBindings.Active.Primary(KeyBindings.Gears)));

        /// <summary>A click on the selector: the host's box changes at once, a client asks the host.</summary>
        public void ChooseGear(int gear)
        {
            _selector?.Hide();
            if (Replica) { Link.Send(CrewCommand.Gear, (StationId)(gear - GearAuto)); return; }
            var r = SelectGearFor(Me, gear);
            if (!r.HasValue) return;
            string key = StationFeedback.Key(StationId.Driver, r.Value);
            if (key != null) { Notice = _loc.T(key); _noticeFor = NoticeSeconds; }
        }

        /// <summary>Host and offline: the driver picks a gear. Null when this player is not at the wheel; a failure says why the box did not move.</summary>
        public Result? SelectGearFor(PlayerId player, int gear)
        {
            if (Bus == null || Bus.Controller == null || Cockpit == null || player.IsNone || Cockpit.Operator != player) return null;
            bool manual = gear != GearAuto;
            if (player == Me) { if (Settings != null && Settings.ManualGearbox != manual) { Settings.ManualGearbox = manual; Settings.Save(); } }
            else if (manual) _manualDrivers.Add(player.Value);
            else _manualDrivers.Remove(player.Value);
            ApplyGearbox();
            if (!manual) return Result.Ok;
            switch (Bus.Controller.SelectGear(gear))
            {
                case GearChoice.TooFast: return Result.Fail(ErrorCode.InvalidState, "gear fast");
                case GearChoice.TooSlow: return Result.Fail(ErrorCode.InvalidState, "gear slow");
                case GearChoice.Moving: return Result.Fail(ErrorCode.InvalidState, "gear moving");
                case GearChoice.Busy:
                case GearChoice.Unavailable: return Result.Fail(ErrorCode.InvalidState, "gear busy");
                default: return Result.Ok;
            }
        }

        /// <summary>Every frame (every restart builds a new controller), and at once when the settings switch or the selector changes.</summary>
        public void ApplyGearbox()
        {
            var c = Bus != null ? Bus.Controller : null; if (c == null || Settings == null) return;
            var driver = Cockpit != null ? Cockpit.Operator : PlayerId.None;
            bool remote = !Replica && !driver.IsNone && driver != Me && _manualDrivers.Contains(driver.Value);
            // a run that drives itself has no hand for a lever, whatever box this PC has stored
            c.SetManual(remote || Settings.ManualGearbox && !Args.Any(IsAutomatedArg)); c.ManualAllowed = remote || ManualGearboxAllowed;
            _lever?.Tick(c.IsManual && FirstPerson && Station == StationId.Driver, c.Gear, c.Drive.Spec.GearCount, Time.deltaTime);
            if (!GearSelectorOpen) return;
            if (Station != StationId.Driver || LevelOver || Menu != null && Menu.Open) _selector.Hide();
            else ShowSelector();
        }
    }
}
