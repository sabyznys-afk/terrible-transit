using System;
using System.Collections.Generic;

namespace TerribleTransit.CityGen
{
    public enum TurnKind { SharpLeft, Left, SlightLeft, KeepLeft, KeepRight, SlightRight, Right, SharpRight, Stop }

    /// <summary>One thing the navigator says: what to do, and where along the route it begins.</summary>
    public readonly struct Maneuver
    {
        public readonly TurnKind Kind;
        public readonly double DistanceM;
        /// <summary>The street turned into, when it has a name worth saying; the stop's name for a stop; else null.</summary>
        public readonly string Street;

        public Maneuver(TurnKind kind, double distanceM, string street) { Kind = kind; DistanceM = distanceM; Street = street; }
    }

    /// <summary>Reads a route's instructions as the bus goes along it (DR-0029). Pure: the same on every screen.</summary>
    public static class TurnGuide
    {
        /// <summary>Nearer than this the instruction is "now".</summary>
        public const double NowM = 15;

        /// <summary>The first instruction still ahead of the bus, or null when the route is done.</summary>
        /// <param name="atM">Metres the bus has driven along the route.</param>
        /// <param name="metres">How far ahead the instruction is.</param>
        public static Maneuver? Next(IReadOnlyList<Maneuver> turns, double atM, out double metres)
        {
            foreach (var turn in turns)
                if (turn.DistanceM > atM) { metres = turn.DistanceM - atM; return turn; }
            metres = 0;
            return null;
        }

        /// <summary>What goes to a localisation table; the table rows do not exist yet.</summary>
        public static string Key(TurnKind kind)
        {
            switch (kind)
            {
                case TurnKind.SharpLeft: return "nav.turn.sharp_left";
                case TurnKind.Left: return "nav.turn.left";
                case TurnKind.SlightLeft: return "nav.turn.slight_left";
                case TurnKind.KeepLeft: return "nav.turn.keep_left";
                case TurnKind.KeepRight: return "nav.turn.keep_right";
                case TurnKind.SlightRight: return "nav.turn.slight_right";
                case TurnKind.Right: return "nav.turn.right";
                case TurnKind.SharpRight: return "nav.turn.sharp_right";
                default: return "nav.turn.stop";
            }
        }

        /// <summary>The distance as said aloud: tens of metres, fives when close, zero for "now".</summary>
        public static int Spoken(double metres)
        {
            if (metres < NowM) return 0;
            double step = metres < 50 ? 5 : 10;
            return (int)(Math.Round(metres / step) * step);
        }

        /// <summary>English only, for tests and logs; a screen must use <see cref="Key"/> and <see cref="Spoken"/>.</summary>
        public static string English(TurnKind kind, double metres)
        {
            string what;
            switch (kind)
            {
                case TurnKind.SharpLeft: what = "turn sharp left"; break;
                case TurnKind.Left: what = "turn left"; break;
                case TurnKind.SlightLeft: what = "bear left"; break;
                case TurnKind.KeepLeft: what = "keep left"; break;
                case TurnKind.KeepRight: what = "keep right"; break;
                case TurnKind.SlightRight: what = "bear right"; break;
                case TurnKind.Right: what = "turn right"; break;
                case TurnKind.SharpRight: what = "turn sharp right"; break;
                default: what = "stop"; break;
            }
            int said = Spoken(metres);
            return said == 0 ? what + " now" : "in " + said + " m " + what;
        }

        /// <summary>What to say at a junction, from the turn taken and the other ways there were; null to stay silent.</summary>
        internal static TurnKind? Classify(double degrees, IReadOnlyList<double> others)
        {
            double size = Math.Abs(degrees);
            bool right = degrees > 0;
            if (size >= 120) return right ? TurnKind.SharpRight : TurnKind.SharpLeft;
            if (size >= 55) return right ? TurnKind.Right : TurnKind.Left;
            if (size >= 30) return right ? TurnKind.SlightRight : TurnKind.SlightLeft;
            // nearly straight on: only a fork needs saying
            foreach (double other in others)
                if (Math.Abs(other) < 45 && Math.Abs(other - degrees) > 5) return other > degrees ? TurnKind.KeepLeft : TurnKind.KeepRight;
            return null;
        }
    }
}
