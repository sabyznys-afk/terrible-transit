using System;

namespace TerribleTransit.Sim
{
    /// <summary>
    /// Where the panes of each bus are, metres, bus-local (z forward). The numbers are the bus recipe's
    /// (ASSET_PIPELINE_RECIPES/city_bus_14m5/layout.py) and the layout files'; a test holds them to it.
    /// Heights are in the city bus's frame: a bus with a higher floor adds its lift.
    /// </summary>
    public sealed class BusGlazing
    {
        /// <summary>Pane numbers, as the save and the wire carry them: add only at the end.</summary>
        public const int Windscreen = 0, RearWindow = 1, DoorFront = 2, DoorMiddle = 3, FirstLeft = 4, FirstRight = 12, MaxPerSide = 8, PaneCount = 20;

        /// <summary>One side window from back edge to front edge.</summary>
        public readonly struct Span
        {
            public readonly float Z0, Z1;
            public Span(float z0, float z1) { Z0 = z0; Z1 = z1; }
            public float Middle => (Z0 + Z1) * 0.5f;
            public float Width => Z1 - Z0;
        }

        public readonly string Name;
        public readonly Span[] Left, Right;
        public readonly float ContactHalfLength, DoorFrontZ, DoorMiddleZ, DoorHalfFront, DoorHalfMiddle;
        public readonly float WindowLow, WindowHigh, ScreenHalf, ScreenLow, ScreenHigh, RearHalf;
        public const float RearLow = 1.98f, RearHigh = 2.46f;

        BusGlazing(string name, float contactHalfLength, float doorFront, float doorFrontWidth, float doorMiddle, float doorMiddleWidth,
            float windowLow, float windowHigh, float screenHalf, float rearGlassWidth, Span[] left, Span[] right)
        {
            Name = name; ContactHalfLength = contactHalfLength;
            DoorFrontZ = doorFront; DoorHalfFront = doorFrontWidth * 0.5f; DoorMiddleZ = doorMiddle; DoorHalfMiddle = doorMiddleWidth * 0.5f;
            WindowLow = windowLow; WindowHigh = windowHigh; ScreenHalf = screenHalf; ScreenLow = 1.10f; ScreenHigh = 2.45f;
            RearHalf = rearGlassWidth * 0.5f; Left = left; Right = right;
        }

        static Span S(float z0, float z1) => new Span(z0, z1);

        public static readonly BusGlazing City = new BusGlazing("CityBus14", 7.11f, 6.15f, 1.3f, 1.3f, 1.3f, 1.25f, 2.35f, 1.09f, 1.82f,
            new[] { S(-6.9f, -5.4f), S(-5.3f, -3.7f), S(-3.6f, -2.0f), S(-1.9f, -0.35f), S(-0.25f, 1.4f), S(1.5f, 3.1f), S(3.2f, 4.8f), S(4.9f, 6.5f) },
            new[] { S(-6.9f, -5.4f), S(-5.3f, -3.7f), S(-3.6f, -2.0f), S(-1.9f, -0.35f), S(-0.25f, 0.55f), S(2.05f, 3.7f), S(3.8f, 5.4f) });

        public static readonly BusGlazing Minibus = new BusGlazing("Minibus", 3.96f, 3.0f, 1.1f, -0.15f, 1.0f, 1.25f, 2.35f, 1.04f, 1.62f,
            new[] { S(-3.70f, -2.6f), S(-2.5f, -1.35f), S(-1.25f, -0.1f), S(0.0f, 1.15f), S(1.25f, 2.3f), S(2.4f, 3.45f) },
            new[] { S(-3.70f, -2.6f), S(-2.5f, -1.35f), S(-1.25f, -0.75f), S(0.45f, 1.35f), S(1.45f, 2.35f) });

        public static readonly BusGlazing Regional = new BusGlazing("RegionalCoach", 5.36f, 4.4f, 1.1f, -0.3f, 1.0f, 1.27f, 2.40f, 1.08f, 1.66f,
            new[] { S(-5.0f, -3.35f), S(-3.27f, -1.62f), S(-1.54f, 0.11f), S(0.19f, 1.84f), S(1.92f, 3.55f), S(3.63f, 4.9f) },
            new[] { S(-5.0f, -3.25f), S(-3.17f, -1.45f), S(-1.37f, -0.95f), S(0.35f, 2.15f), S(2.23f, 3.75f) });

        public static readonly BusGlazing Highway = new BusGlazing("HighwayCoach", 6.36f, 5.4f, 1.1f, -0.8f, 1.0f, 1.33f, 2.43f, 1.08f, 1.42f,
            new[] { S(-6.0f, -4.1f), S(-4.02f, -2.12f), S(-2.04f, -0.14f), S(-0.06f, 1.84f), S(1.92f, 3.82f), S(3.9f, 5.9f) },
            new[] { S(-6.0f, -4.05f), S(-3.97f, -2.02f), S(-1.94f, -1.45f), S(-0.15f, 1.75f), S(1.83f, 3.73f), S(3.81f, 4.75f) });

        public static readonly BusGlazing Party = new BusGlazing("PartyBus", 5.61f, 4.65f, 1.2f, 0.9f, 1.3f, 1.25f, 2.35f, 1.08f, 1.66f,
            new[] { S(-5.4f, -3.9f), S(-3.8f, -2.3f), S(-2.2f, -0.7f), S(-0.6f, 0.9f), S(1.0f, 2.5f), S(2.6f, 4.4f) },
            new[] { S(-5.4f, -3.9f), S(-3.8f, -2.3f), S(-2.2f, -0.7f), S(-0.6f, 0.15f), S(1.65f, 2.75f), S(2.85f, 3.95f) });

        /// <summary>The glazing of a bus by its art's name (TT_Minibus and so on); anything unknown is the city bus.</summary>
        public static BusGlazing For(string art)
        {
            if (art != null)
                foreach (var g in new[] { Minibus, Regional, Highway, Party })
                    if (art.IndexOf(g.Name, StringComparison.Ordinal) >= 0) return g;
            return City;
        }

        public bool Exists(int pane) =>
            pane >= 0 && pane < PaneCount && (pane < FirstLeft || (pane < FirstRight ? pane - FirstLeft < Left.Length : pane - FirstRight < Right.Length));

        /// <summary>The side window with this pane number.</summary>
        public Span SideSpan(int pane) => pane < FirstRight ? Left[pane - FirstLeft] : Right[pane - FirstRight];

        public static BusZone ZoneOf(int pane) =>
            pane == Windscreen ? BusZone.Windscreen : pane == RearWindow ? BusZone.RearBody : pane == DoorFront ? BusZone.DoorFront
            : pane == DoorMiddle ? BusZone.DoorMiddle : pane < FirstRight ? BusZone.WindowsLeft : BusZone.WindowsRight;

        /// <summary>Which panes lie at one contact of the outline, and how much of the hit each takes (each pane its largest share).</summary>
        public void Weigh(in BusContact c, float[] share)
        {
            bool right = c.U > 0f;
            float corner = Math.Abs(c.U);
            void Put(int pane, float weight) { if (weight > share[pane]) share[pane] = weight; }
            if (c.W > 0.985f) { if (corner < 0.92f) Put(Windscreen, 1f); }
            else if (c.W < -0.985f) { if (corner < 0.92f) Put(RearWindow, 0.9f); }
            else
            {
                float z = c.W * ContactHalfLength;
                if (c.W > 0.93f) Put(Windscreen, 0.6f);
                if (c.W < -0.93f) Put(RearWindow, 0.5f);
                if (right && Math.Abs(z - DoorFrontZ) <= DoorHalfFront) Put(DoorFront, 1f);
                if (right && Math.Abs(z - DoorMiddleZ) <= DoorHalfMiddle) Put(DoorMiddle, 1f);
                var side = right ? Right : Left;
                int first = right ? FirstRight : FirstLeft;
                for (int i = 0; i < side.Length; i++)
                    if (z >= side[i].Z0 - 0.06f && z <= side[i].Z1 + 0.06f) Put(first + i, Math.Abs(c.W) > 0.93f ? 0.7f : 1f);
            }
        }
    }
}
