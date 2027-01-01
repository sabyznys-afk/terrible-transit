using System;
using System.Globalization;
using System.Linq;

namespace TerribleTransit.Sim
{
    /// <summary>What a pane looks like. A tempered pane (all but the windscreen) goes from cracked straight to shattered.</summary>
    public enum PaneStage { Intact, Chipped, Cracked, Crazed, Shattered }

    /// <summary>What no longer works, from where the bus was struck.</summary>
    [Flags]
    public enum BusFault { None = 0, Steering = 1, Brakes = 2, Suspension = 4, Engine = 8, Tyres = 16, Cooling = 32, Electrical = 64, Doors = 128 }

    /// <summary>
    /// The panes of the body zones, one by one, and the faults the zones add up to. All numbers are PROVISIONAL (assumed, not played).
    /// A pane belongs to a zone (<see cref="BusGlazing.ZoneOf"/>): mending that zone mends it.
    /// </summary>
    public sealed partial class BusBodyDamage
    {
        /// <summary>The laminated windscreen holds together longer than a tempered window, which lets go at <see cref="HeavyAt"/>.</summary>
        public const float ScreenShatterAt = 90f;
        /// <summary>The share of a lesser hit that reaches the laminated windscreen; a hit of <see cref="ScreenShatterAt"/> or more goes through whole.</summary>
        public const float LaminatedShare = 0.7f;
        /// <summary>A pane already cracked takes this much more from the next hit.</summary>
        public const float CrackedWeakness = 1.3f;
        /// <summary>A bumper or a mirror with this many points is torn off.</summary>
        public const float DetachAt = 90f;
        /// <summary>Extra engine heat per second of a holed cooling system, and how much slower a struck door moves.</summary>
        public const float CoolingLeakHeatPerSec = 0.8f, BentDoorFactor = 1.8f, WreckedDoorFactor = 3f;

        readonly float[] _panes = new float[BusGlazing.PaneCount];

        /// <summary>This bus's windows.</summary>
        public BusGlazing Glazing = BusGlazing.City;

        public float PanePoints(int pane) => _panes[pane];
        public PaneStage Pane(int pane) => StageOf(pane, _panes[pane]);
        public bool Shattered(int pane) => Pane(pane) == PaneStage.Shattered;
        public int ShatteredCount { get { int n = 0; for (int i = 0; i < _panes.Length; i++) if (Shattered(i)) n++; return n; } }

        public static PaneStage StageOf(int pane, float points)
        {
            points = (float)Math.Floor(points);
            if (points < LightAt) return PaneStage.Intact;
            if (points < MediumAt) return PaneStage.Chipped;
            if (points < HeavyAt) return PaneStage.Cracked;
            return pane == BusGlazing.Windscreen && points < ScreenShatterAt ? PaneStage.Crazed : PaneStage.Shattered;
        }

        /// <summary>Sets one pane; its zone is brought up far enough that it shows in the books and can be mended.</summary>
        public void SetPane(int pane, float points)
        {
            if (float.IsNaN(points) || !Glazing.Exists(pane)) return;
            _panes[pane] = Math.Max(0f, Math.Min(Max, points));
            var zone = BusGlazing.ZoneOf(pane);
            if (_panes[pane] >= LightAt) _points[(int)zone] = Math.Max(_points[(int)zone], Math.Max(LightAt, _panes[pane] * 0.5f));
        }

        /// <summary>A hit on one pane at this bus speed: glass stays whole under <see cref="BusImpact.GlassMps"/>.</summary>
        public void StrikePane(int pane, float points, float busMps = float.MaxValue, float most = Max)
        {
            if (!(points > 0f) || float.IsInfinity(points) || busMps < BusImpact.GlassMps || !Glazing.Exists(pane)) return;
            if (pane == BusGlazing.Windscreen && points < ScreenShatterAt) points *= LaminatedShare;
            if (_panes[pane] >= MediumAt) points *= CrackedWeakness;
            float room = Math.Min(most, BusImpact.CeilingAt(busMps)) - _panes[pane];
            if (room > 0f) SetPane(pane, _panes[pane] + Math.Min(room, points));
        }

        /// <summary>
        /// For damage recorded by zone only (an older save or host): cracked glass where the zone is damaged, never a hole, since
        /// nothing says which window it was.
        /// </summary>
        public void PanesFromZones()
        {
            Array.Clear(_panes, 0, _panes.Length);
            void Show(int pane, int level, float most) { if (Level(BusGlazing.ZoneOf(pane)) >= level) _panes[pane] = Math.Min(most, Points(BusGlazing.ZoneOf(pane))); }
            Show(BusGlazing.Windscreen, 1, ScreenShatterAt - 1f);
            Show(BusGlazing.DoorFront, 2, HeavyAt - 1f); Show(BusGlazing.DoorMiddle, 2, HeavyAt - 1f);
            Show(BusGlazing.FirstLeft + Glazing.Left.Length / 2, 1, HeavyAt - 1f);
            Show(BusGlazing.FirstRight + Glazing.Right.Length / 2, 1, HeavyAt - 1f);
        }

        void ClearPanesOf(BusZone zone)
        {
            for (int i = 0; i < _panes.Length; i++) if (BusGlazing.ZoneOf(i) == zone) _panes[i] = 0f;
        }

        // a pane cannot be broken in a zone that has been mended
        void ReconcilePanes()
        {
            for (int i = 0; i < _panes.Length; i++) if (_points[(int)BusGlazing.ZoneOf(i)] < LightAt) _panes[i] = 0f;
        }

        /// <summary>The panes as a single line of whole points.</summary>
        public string WritePanes() => string.Join(",", _panes.Select(p => ((int)Math.Floor(p)).ToString(CultureInfo.InvariantCulture)));

        /// <summary>A shorter list leaves the later panes whole; anything malformed is refused as a whole.</summary>
        public bool ReadPanes(string text)
        {
            if (!TryParsePoints(text, BusGlazing.PaneCount, out var read)) return false;
            Array.Copy(read, _panes, _panes.Length);
            ReconcilePanes();
            return true;
        }

        static bool TryParsePoints(string text, int count, out float[] read)
        {
            read = new float[count];
            if (string.IsNullOrEmpty(text)) return false;
            var parts = text.Split(',');
            if (parts.Length > count) return false;
            for (int i = 0; i < parts.Length; i++)
            {
                if (!int.TryParse(parts[i], NumberStyles.None, CultureInfo.InvariantCulture, out int v) || v > Max) return false;
                read[i] = v;
            }
            return true;
        }

        // ------------------------------------------------------------ what comes off, and what stops working

        /// <summary>Torn off and gone: only bumpers and mirrors.</summary>
        public bool Detached(BusZone zone) =>
            (zone == BusZone.FrontBumper || zone == BusZone.RearBumper || zone == BusZone.MirrorLeft || zone == BusZone.MirrorRight)
            && Math.Floor(Points(zone)) >= DetachAt;

        /// <summary>
        /// The faults, each from its own part of the bus: steering and suspension at the front wheels and nose, cooling at the rear
        /// left corner, electrics at the left flank and the headlamps, doors at the doors.
        /// </summary>
        public BusFault Faults
        {
            get
            {
                bool Bent(BusZone z) => Level(z) >= 2;
                bool Gone(BusZone z) => Level(z) >= 3;
                bool anyBent = Bent(BusZone.WheelFrontLeft) || Bent(BusZone.WheelFrontRight) || Bent(BusZone.WheelRearLeft) || Bent(BusZone.WheelRearRight);
                bool anyGone = Gone(BusZone.WheelFrontLeft) || Gone(BusZone.WheelFrontRight) || Gone(BusZone.WheelRearLeft) || Gone(BusZone.WheelRearRight);
                var f = BusFault.None;
                if (Gone(BusZone.FrontPanel) || Bent(BusZone.WheelFrontLeft) || Bent(BusZone.WheelFrontRight)) f |= BusFault.Steering;
                if (Gone(BusZone.FrontPanel) || anyGone) f |= BusFault.Brakes;
                if (anyBent) f |= BusFault.Suspension;
                if (anyGone) f |= BusFault.Tyres;
                if (Bent(BusZone.RearBody)) f |= BusFault.Engine;
                if (Gone(BusZone.RearBody) || Gone(BusZone.TailLampLeft)) f |= BusFault.Cooling;
                if (Gone(BusZone.SideLeft) || Gone(BusZone.HeadlampLeft) && Gone(BusZone.HeadlampRight)) f |= BusFault.Electrical;
                if (Bent(BusZone.DoorFront) || Bent(BusZone.DoorMiddle)) f |= BusFault.Doors;
                return f;
            }
        }

        /// <summary>How many times longer the doors take to move, 1 when sound.</summary>
        public float DoorSlowFactor
        {
            get
            {
                int level = Math.Max(Level(BusZone.DoorFront), Level(BusZone.DoorMiddle));
                return level >= 3 ? WreckedDoorFactor : level == 2 ? BentDoorFactor : 1f;
            }
        }
    }
}
