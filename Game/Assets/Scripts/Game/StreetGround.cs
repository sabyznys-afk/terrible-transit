using System;
using System.Collections.Generic;
using TerribleTransit.CityGen;

namespace TerribleTransit.Game
{
    /// <summary>
    /// The height of the drawn ground of a generated city, worked out from the same numbers that draw it
    /// (<see cref="CityGround"/>): there are no colliders over the city, so nothing is raycast. World metres, pure C#.
    /// Covered: the route's road, gutter, kerb, pavement and junctions, side streets, the blocks, and outside the city the
    /// terrain's own triangles and the country roads. Not covered: models standing on the ground (plinths, steps, decks).
    /// </summary>
    public sealed class StreetGround
    {
        /// <summary>The outer edge of the route's pavement from the middle of the street.</summary>
        public const double PavementEdge = CityGround.RoadHalfM + CityGround.WalkWidthM;
        /// <summary>A figure goes up or down a kerb at this speed (m/s) instead of jumping; a difference above SnapM is a teleport.</summary>
        public const float StepMps = 1.2f, SnapM = 0.6f;

        readonly CityPlan _city;
        readonly LandBounds _bounds;
        readonly Path2 _street;
        readonly Carriageway _carriage;
        readonly Dictionary<long, float> _kerbs = new Dictionary<long, float>();     // figures ask every frame
        readonly Func<double, double, float> _land;
        List<CountryRoad> _country;
        readonly List<(Road Road, Path2 Path, double X0, double Z0, double X1, double Z1)> _side = new List<(Road, Path2, double, double, double, double)>();

        /// <summary>The middle line of the route's street.</summary>
        public Path2 Street => _street;

        public StreetGround(CityPlan city)
        {
            _city = city;
            _bounds = LandBounds.Of(city.Masterplan);
            _land = (x, z) => Landscape.Height(_bounds, x, z);
            _street = new Path2(city.Roads[0].Points);
            _carriage = Carriageway.For(city);
            foreach (var road in city.Roads)
            {
                if (road.Class == RoadClass.Route || road.Points.Count < 2) continue;
                double x0 = double.MaxValue, z0 = double.MaxValue, x1 = double.MinValue, z1 = double.MinValue;
                foreach (var p in road.Points) { x0 = Math.Min(x0, p.X); z0 = Math.Min(z0, p.Z); x1 = Math.Max(x1, p.X); z1 = Math.Max(z1, p.Z); }
                double reach = road.Width * 0.5 + CityGround.KerbStoneM;
                _side.Add((road, new Path2(road.Points), x0 - reach, z0 - reach, x1 + reach, z1 + reach));
            }
        }

        /// <summary>The route street's cross-section, for places no further than <see cref="PavementEdge"/> from its middle.</summary>
        public static float Section(double fromMiddle, bool junction)
        {
            double a = Math.Abs(fromMiddle);
            if (a <= CityGround.RoadHalfM) return CityGround.RoadTopY;          // road and gutter lie level
            if (junction) return CityGround.JunctionY;
            double chamfer = (a - CityGround.RoadHalfM) / CityGround.KerbChamferM;
            if (chamfer < 1) return (float)(CityGround.KerbTopY - 0.02 * (1 - chamfer));
            return a <= CityGround.RoadHalfM + CityGround.KerbStoneM ? CityGround.KerbTopY : CityGround.PavementY;
        }

        /// <summary>
        /// Where a place lies along the route's street: metres along it, and metres right of its middle (left negative).
        /// False beyond either end of the street.
        /// </summary>
        public bool Project(double x, double z, out double along, out double right)
        {
            var p = new P2(x, z);
            double d = _street.Nearest(p, out var closest, out var dir, out along);
            right = P2.Dot(p - closest, dir.Right) >= 0 ? d : -d;
            bool atEnd = along <= 1e-6 || along >= _street.Length - 1e-6;
            return !atEnd || Math.Abs(P2.Dot(p - closest, dir)) <= 0.05;
        }

        /// <summary>How far from the street's middle the kerb runs here (side -1 left, 1 right).</summary>
        public double Kerb(double along, int side)
        {
            const double Every = 0.1;
            long key = (long)Math.Round(along / Every) * 2 + (side < 0 ? 0 : 1);
            if (_kerbs.TryGetValue(key, out float known)) return known;
            double at = Math.Max(0, Math.Min(_street.Length, Math.Round(along / Every) * Every));
            double kerb = _carriage.KerbOffset(_street, at, side < 0 ? -1 : 1, CityGround.RoadHalfM, PavementEdge);
            _kerbs[key] = (float)kerb;
            return kerb;
        }

        /// <summary>Whether the pavement gives way to another street here, at its middle (side -1 left, 1 right).</summary>
        public bool InJunction(double along, int side) => Kerb(along, side) >= (CityGround.RoadHalfM + PavementEdge) * 0.5;

        public float Height(double x, double z)
        {
            if (_bounds.Outside(x, z) > 0) return Country(x, z);
            if (Project(x, z, out double along, out double right) && Math.Abs(right) <= PavementEdge)
            {
                double a = Math.Abs(right);
                if (a <= CityGround.RoadHalfM + 1e-6) return CityGround.RoadTopY;
                double kerb = Kerb(along, right < 0 ? -1 : 1);
                // the kerb and its pavement keep their shape, wherever the kerb line runs
                return kerb > CityGround.RoadHalfM && a <= kerb ? CityGround.JunctionY : Section(a - (kerb - CityGround.RoadHalfM), false);
            }
            float y = Math.Abs(right) <= _city.Masterplan.CorridorHalfWidth + 1 ? CityGround.VergeY : CityGround.BlockY;
            var p = new P2(x, z);
            if (_carriage.InCorner(p)) y = Math.Max(y, CityGround.SideRoadY(RoadClass.Local));
            foreach (var s in _side)
            {
                if (x < s.X0 || x > s.X1 || z < s.Z0 || z > s.Z1) continue;
                // the kerbstones along a side street lie level with it
                if (s.Path.Distance(p) <= s.Road.Width * 0.5 + CityGround.KerbStoneM) y = Math.Max(y, CityGround.SideRoadY(s.Road.Class));
            }
            return y;
        }

        // open country: the terrain mesh lies 4 cm under Landscape's surface, the roads are draped on it
        float Country(double x, double z)
        {
            float surface = Landscape.Surface(_bounds, x, z, _land);
            if (_country == null) _country = Landscape.CountryRoads(_city.Masterplan);
            var p = new P2(x, z);
            float lift = -0.04f;
            foreach (var road in _country)
            {
                if (road.Points.Count < 2) continue;
                for (int i = 0; i + 1 < road.Points.Count; i++)
                {
                    P2 a = road.Points[i], ab = road.Points[i + 1] - a;
                    double len = P2.Dot(ab, ab);
                    double t = len < 1e-12 ? 0 : Math.Max(0, Math.Min(1, P2.Dot(p - a, ab) / len));
                    double d = P2.Distance(p, a + ab * t);
                    if (d <= road.Width * 0.5) return surface + 0.045f;
                    if (d <= road.Width * 0.5 + 0.9) lift = 0.015f;
                }
            }
            return surface + lift;
        }

        /// <summary>The ground's upward normal: straight up in town, the slope of the land outside it.</summary>
        public void Normal(double x, double z, out float nx, out float ny, out float nz)
        {
            nx = 0f; ny = 1f; nz = 0f;
            if (_bounds.Outside(x, z) <= 0) return;
            const double e = 0.5;
            double dx = (Landscape.Surface(_bounds, x + e, z, _land) - Landscape.Surface(_bounds, x - e, z, _land)) / (2 * e);
            double dz = (Landscape.Surface(_bounds, x, z + e, _land) - Landscape.Surface(_bounds, x, z - e, _land)) / (2 * e);
            double length = Math.Sqrt(dx * dx + 1 + dz * dz);
            nx = (float)(-dx / length); ny = (float)(1 / length); nz = (float)(-dz / length);
        }

        /// <summary>One frame of a body going from the height it has to the ground's: a kerb takes a moment, a teleport none.</summary>
        public static float Ease(float current, float target, float dt)
        {
            float diff = target - current;
            if (Math.Abs(diff) > SnapM) return target;
            float step = StepMps * Math.Max(0f, dt);
            return Math.Abs(diff) <= step ? target : current + Math.Sign(diff) * step;
        }
    }
}
