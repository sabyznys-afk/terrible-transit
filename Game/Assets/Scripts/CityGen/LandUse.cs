using System;
using System.Collections.Generic;

namespace TerribleTransit.CityGen
{
    public enum ZoneKind
    {
        CentralPark, RiversidePark, BotanicalGarden, SportsPark, NeighbourhoodPark,
        HeavyIndustry, Workshops, Logistics, RailFreight, Utility,
        LandmarkPlaza,
        RetailPark, BusinessPark, BusStation, BusDepot, Woodland, Farmland
    }

    /// <summary>
    /// Land the masterplan sets aside: no district street crosses it and no ordinary parcel is cut from it. The outline
    /// is convex. What stands inside is planned by <see cref="Parks"/>, <see cref="Industry"/> or a landmark.
    /// </summary>
    public sealed class LandUseZone
    {
        public string Name;
        public ZoneKind Kind;
        public List<P2> Outline;

        public bool IsPark => Kind <= ZoneKind.NeighbourhoodPark;
        public bool IsIndustry => Kind >= ZoneKind.HeavyIndustry && Kind <= ZoneKind.Utility;
        /// <summary>Commerce, bus transport, woods and farms: planned by <see cref="Hubs"/>.</summary>
        public bool IsHub => Kind >= ZoneKind.RetailPark;
        /// <summary>Inside the outline, or within <paramref name="slack"/> metres of it (negative: that far inside).</summary>
        public bool Contains(P2 p, double slack = 0) => Poly.Contains(Outline, p, slack);

        /// <summary>The parts of a convex region farther than <paramref name="margin"/> from a convex cut.</summary>
        public static List<List<P2>> Subtract(List<P2> region, List<P2> cut, double margin)
        {
            var result = new List<List<P2>>();
            var rest = region;
            for (int i = 0; i < cut.Count && rest.Count >= 3; i++)
            {
                var inward = Poly.InwardNormal(cut, i);
                var on = cut[i] - inward * margin;
                var outside = Poly.Clip(rest, on, inward * -1);
                if (outside.Count >= 3 && Poly.Area(outside) > 500) result.Add(outside);
                rest = Poly.Clip(rest, on, inward);
            }
            return result;
        }
    }

    /// <summary>A landmark as placed, with the bus stop it gives a name to.</summary>
    public sealed class LandmarkInfo
    {
        public string Name;
        /// <summary>Short Czech name for stop signs.</summary>
        public string StopName;
        public Family Family;
        public P2 At;
        /// <summary>One of the city's fifteen monuments.</summary>
        public bool Major;
        /// <summary>Index into the route's stops in driving order; -1 when no stop serves it.</summary>
        public int Stop = -1;
    }

    /// <summary>
    /// One thing standing in a park, an industrial complex or the forest. What <see cref="Kind"/>, the sizes and the
    /// points mean belongs to the system that planned it.
    /// </summary>
    public sealed class SiteItem
    {
        public int Kind;
        public P2 At;
        public double Yaw, Y, W, D, H;
        public int Color;
        public ulong Variant;
        public P2[] Points;
    }
}
