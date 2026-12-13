using System;
using System.Collections.Generic;

namespace TerribleTransit.CityGen
{
    /// <summary>A landmark the masterplan puts in a particular place. The seed only nudges it within its block.</summary>
    public sealed class LandmarkSlot
    {
        public string Name;
        public Family Family;
        public P2 Target;
        public double Width, Depth, Height;
        public RoofType Roof;
        public int Wall, RoofColor;
    }

    /// <summary>A fixed road of the masterplan. Districts are bounded by these.</summary>
    public sealed class Arterial
    {
        public string Name;
        public RoadClass Class = RoadClass.Arterial;
        public double Width = 12;
        public P2[] Points;
    }

    /// <summary>
    /// The design of the city around RouteA_DowntownLoop (Documentation/MEGACITY_URBAN_MASTERPLAN.md). Everything here is
    /// authored, not random: the seed varies what happens inside this plan, never the plan itself.
    /// World coordinates are the route's: it starts at the origin heading +z and runs north for 1800 m.
    /// </summary>
    public sealed class Masterplan
    {
        public const string Version = "A-1";

        public double MinX = -700, MaxX = 1000, MinZ = -350, MaxZ = 2100;
        /// <summary>The rail line runs east-west on an embankment; nothing is built inside this band.</summary>
        public double RailZ = 147, RailHalfWidth = 17, RailDeckHeight = 11.5;
        public double RiverHalfWidth = 26;
        /// <summary>No building stands closer than this to the river centreline (water, quay walk, embankment road).</summary>
        public double RiverClearance = 54;
        /// <summary>The hinterland keeps this far from the route's street; the strip between is the street front.</summary>
        public double CorridorHalfWidth = 27;

        public readonly List<District> Districts = new List<District>();
        public readonly List<Arterial> Arterials = new List<Arterial>();
        public readonly List<LandmarkSlot> Landmarks = new List<LandmarkSlot>();

        /// <summary>River centreline: z at a given x.</summary>
        public static double RiverZ(double x) => 612 + 34 * Math.Sin((x - 76) * 0.0062);

        public Path2 River()
        {
            var points = new List<P2>();
            for (double x = MinX - 250; x <= MaxX + 250; x += 25) points.Add(new P2(x, RiverZ(x)));
            return new Path2(points);
        }

        public District DistrictAt(P2 p)
        {
            foreach (var d in Districts) if (d.Contains(p)) return d;
            return Districts[0];
        }

        /// <summary>The district type of a place, with the river banks overriding what lies behind them.</summary>
        public DistrictType TypeAt(P2 p)
        {
            var d = DistrictAt(p);
            double fromRiver = Math.Abs(p.Z - RiverZ(p.X));
            if (fromRiver < 105 && d.Type != DistrictType.Industrial && d.Type != DistrictType.Outskirts) return DistrictType.Waterfront;
            return d.Type;
        }

        public static Masterplan CreateDefault()
        {
            var m = new Masterplan();
            void D(string name, DistrictType type, double x0, double z0, double x1, double z1) =>
                m.Districts.Add(new District { Name = name, Type = type, X0 = x0, Z0 = z0, X1 = x1, Z1 = z1 });

            D("Depot Quarter", DistrictType.Industrial, -420, -350, 200, 130);
            D("Freight Yards", DistrictType.Industrial, 200, -350, 1000, 130);
            D("West Fringe South", DistrictType.Outskirts, -700, -350, -420, 612);
            D("West Fringe North", DistrictType.Outskirts, -700, 612, -420, 2100);
            D("Saltmarket Terraces", DistrictType.Residential, -420, 164, -300, 612);
            D("Old Town", DistrictType.Historic, -300, 164, 380, 612);
            D("Station East", DistrictType.Residential, 380, 164, 700, 612);
            D("East Sidings", DistrictType.Industrial, 700, 164, 1000, 612);
            D("High Street", DistrictType.Commercial, -420, 612, 190, 1050);
            D("Exchange District", DistrictType.Business, 190, 612, 720, 1050);
            D("Eastgate Estate", DistrictType.Residential, 720, 612, 1000, 1050);
            D("Northern Quarter", DistrictType.Residential, -420, 1050, 560, 1450);
            D("Lindfield Estate", DistrictType.Residential, 560, 1050, 1000, 1450);
            D("Meadow Hills", DistrictType.Suburban, -420, 1450, 1000, 2100);

            void A(string name, double width, params P2[] points) => m.Arterials.Add(new Arterial { Name = name, Width = width, Points = points });
            double n = m.MaxZ, s = m.MinZ, w = m.MinX, e = m.MaxX;
            A("West Ring", 12, new P2(-420, s), new P2(-420, n));
            // Old Town East carries on over the river; the others end on an embankment.
            A("Old Town West", 10, new P2(-300, 164), new P2(-300, RiverZ(-300) - 44));
            A("Old Town East", 10, new P2(380, 164), new P2(380, RiverZ(380) + 44));
            A("Sidings Road", 10, new P2(700, 164), new P2(700, RiverZ(700) - 44));
            A("Exchange Avenue", 12, new P2(190, RiverZ(190) + 44), new P2(190, 1050));
            A("East Ring", 12, new P2(720, s), new P2(720, 1050));
            A("Estate Road", 10, new P2(560, 1050), new P2(560, 1450));
            A("Depot Road", 10, new P2(200, s), new P2(200, 130));
            A("Railside South", 9, new P2(w, 125), new P2(e, 125));
            A("Railside North", 9, new P2(w, 169), new P2(e, 169));
            A("Northern Boulevard", 14, new P2(w, 1050), new P2(e, 1050));
            A("Meadow Road", 12, new P2(w, 1450), new P2(e, 1450));
            foreach (var bank in new[] { -1, 1 })
            {
                var points = new List<P2>();
                for (double x = w; x <= e + 0.1; x += 34) points.Add(new P2(x, RiverZ(x) + bank * 44));
                m.Arterials.Add(new Arterial { Name = bank < 0 ? "South Embankment" : "North Embankment", Width = 10, Points = points.ToArray() });
            }

            void L(string name, Family family, double x, double z, double width, double depth, double height, RoofType roof, int wall, int roofColor) =>
                m.Landmarks.Add(new LandmarkSlot { Name = name, Family = family, Target = new P2(x, z), Width = width, Depth = depth, Height = height, Roof = roof, Wall = wall, RoofColor = roofColor });

            L("St Vitus Cathedral", Family.Cathedral, -110, 370, 30, 52, 68, RoofType.Gable, Palette.Limestone, Palette.CopperPatina);
            L("Town Hall", Family.TownHall, 150, 330, 34, 24, 42, RoofType.Hip, Palette.Butter, Palette.CopperPatina);
            L("Market Clock Tower", Family.ClockTower, -160, 270, 9, 9, 36, RoofType.Hip, Palette.Terracotta, Palette.CopperPatina);
            L("Central Station", Family.RailwayStation, -120, 225, 58, 26, 24, RoofType.Vault, Palette.Limestone, Palette.Charcoal);
            L("River Opera", Family.OperaHouse, -190, 530, 36, 30, 27, RoofType.Dome, Palette.Cream, Palette.CopperPatina);
            L("Grand Arcade", Family.DepartmentStore, 20, 800, 46, 30, 26, RoofType.Flat, Palette.Peach, Palette.Charcoal);
            L("Exchange Needle", Family.TowerNeedle, 560, 870, 22, 22, 170, RoofType.Flat, Palette.TowerStone, Palette.SlateRoof);
            L("Crown House", Family.TowerCrown, 370, 920, 30, 30, 132, RoofType.Flat, Palette.DustyBlue, Palette.Bronze);
            L("Twin Gates", Family.TowerTwin, 430, 730, 44, 22, 112, RoofType.Flat, Palette.TowerConcrete, Palette.SlateRoof);
            L("St Anne's", Family.ParishChurch, -190, 1230, 16, 28, 34, RoofType.Gable, Palette.Cream, Palette.ClayRoof);
            L("Meadow Chapel", Family.ParishChurch, 500, 1690, 14, 24, 28, RoofType.Gable, Palette.Limestone, Palette.SlateRoof);
            L("Harbour Silos", Family.GrainSilo, 470, -110, 34, 18, 34, RoofType.Flat, Palette.TowerStone, Palette.Charcoal);
            L("Goods Crane", Family.PortCrane, 640, 50, 22, 14, 36, RoofType.Flat, Palette.Bronze, Palette.Charcoal);
            L("Works Chimney", Family.ChimneyStack, -240, -110, 8, 8, 52, RoofType.Flat, Palette.BrickRed, Palette.DarkStone);
            return m;
        }
    }
}
