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
        /// <summary>Which way local +z (the back) points, for a landmark placed directly in a zone.</summary>
        public double Yaw;
        public bool Major;
        public string StopName;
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
        public const string Version = "A-4";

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
        /// <summary>Parks, industrial complexes and landmark squares (MEGACITY_URBAN_DIVERSITY_MASTERPLAN.md).</summary>
        public readonly List<LandUseZone> Zones = new List<LandUseZone>();

        public LandUseZone ZoneAt(P2 p, double slack = 0)
        {
            foreach (var z in Zones) if (z.Contains(p, slack)) return z;
            return null;
        }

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

            // ---------------------------------------------------- land use: parks, industry, monument squares
            void Z(string name, ZoneKind kind, params P2[] outline) => m.Zones.Add(new LandUseZone { Name = name, Kind = kind, Outline = new List<P2>(outline) });
            void R(string name, ZoneKind kind, double x0, double z0, double x1, double z1) => m.Zones.Add(new LandUseZone { Name = name, Kind = kind, Outline = Poly.Rect(x0, z0, x1, z1) });

            R("Lipové sady", ZoneKind.CentralPark, 270, 1064, 552, 1438);
            Z("Vrbové nábřeží", ZoneKind.RiversidePark, new P2(-412, 662), new P2(-150, 634), new P2(-150, 820), new P2(-412, 820));
            Z("Vrbové louky", ZoneKind.RiversidePark, new P2(-692, 700), new P2(-430, 664), new P2(-430, 860), new P2(-692, 860));
            R("Botanická zahrada", ZoneKind.BotanicalGarden, 70, 1466, 360, 1660);
            R("Sportovní park", ZoneKind.SportsPark, 474, 1470, 836, 1790);
            R("Solné sady", ZoneKind.NeighbourhoodPark, -408, 420, -312, 556);
            R("Severní park", ZoneKind.NeighbourhoodPark, -390, 1140, -256, 1290);
            R("Park Na Výsluní", ZoneKind.NeighbourhoodPark, 846, 1240, 984, 1400);

            R("Hutní kombinát", ZoneKind.HeavyIndustry, -412, -342, -196, 112);
            R("Dílny Západ", ZoneKind.Workshops, -178, -300, -32, -96);
            R("Dílny Východ", ZoneKind.Workshops, 32, -342, 186, 112);
            R("Logistický park", ZoneKind.Logistics, 214, -342, 512, 112);
            R("Nákladové nádraží", ZoneKind.RailFreight, 530, -44, 708, 112);
            R("Překladiště", ZoneKind.RailFreight, 732, -44, 992, 112);
            R("Energetika", ZoneKind.Utility, 530, -342, 708, -62);
            R("Teplárna", ZoneKind.Utility, 732, -342, 992, -62);

            // Commerce and bus transport.
            R("Nákupní park Východ", ZoneKind.RetailPark, 736, 668, 988, 868);
            R("Kancelářský park", ZoneKind.BusinessPark, 396, 206, 684, 420);
            R("Autobusové nádraží", ZoneKind.BusStation, -86, 184, -14, 262);
            R("Vozovna", ZoneKind.BusDepot, -178, -80, -22, 106);
            // The countryside quarter beyond the West Ring: two farms, with the villages on the blocks between.
            R("Farma Na Louce", ZoneKind.Farmland, -690, 186, -434, 372);
            R("Farma Pod Lesem", ZoneKind.Farmland, -690, 896, -434, 1032);
            // The terminal of the commercial district, beside the route below the Exchange.
            R("Terminál High Street", ZoneKind.BusStation, 6, 830, 82, 912);

            // Woods and green belts inside the city: they separate districts and ravel the straight edges.
            Z("Městský les Na Hůrce", ZoneKind.Woodland, new P2(-404, 1976), new P2(-150, 1906), new P2(250, 1912), new P2(420, 1984), new P2(420, 2096), new P2(-404, 2096));
            Z("Zelený pás Severní", ZoneKind.Woodland, new P2(-404, 1356), new P2(-200, 1338), new P2(-70, 1372), new P2(-70, 1438), new P2(-404, 1438));
            Z("Zelený pás Lindfield", ZoneKind.Woodland, new P2(572, 1380), new P2(700, 1342), new P2(840, 1370), new P2(840, 1438), new P2(572, 1438));
            Z("Západní les", ZoneKind.Woodland, new P2(-692, 1128), new P2(-520, 1100), new P2(-436, 1220), new P2(-436, 1400), new P2(-520, 1436), new P2(-692, 1436));
            Z("Les Pod Loukami", ZoneKind.Woodland, new P2(-692, 1478), new P2(-520, 1472), new P2(-440, 1600), new P2(-470, 1850), new P2(-692, 1884));
            Z("Východní les", ZoneKind.Woodland, new P2(870, 1475), new P2(992, 1475), new P2(992, 2090), new P2(890, 2090), new P2(850, 1800));
            Z("Jižní remízek", ZoneKind.Woodland, new P2(-692, -340), new P2(-470, -340), new P2(-436, -150), new P2(-470, 60), new P2(-692, 60));

            // The monuments: a square for each new one, and which of all landmarks are the major fifteen.
            void Monument(string name, Family family, double x, double z, double width, double depth, double height, double yaw, int wall, int roofColor)
            {
                L(name, family, x, z, width, depth, height, RoofType.Flat, wall, roofColor);
                m.Landmarks[m.Landmarks.Count - 1].Yaw = yaw;
            }
            void Square(string name, double x, double z, double width, double depth) => R(name, ZoneKind.LandmarkPlaza, x - width * 0.5, z - depth * 0.5, x + width * 0.5, z + depth * 0.5);

            Monument("Old Market Hall", Family.MarketHall, 105, 430, 46, 30, 19, 90, Palette.BrickRed, Palette.CopperPatina);
            Square("Tržní náměstí", 105, 430, 66, 54);
            Monument("National Museum", Family.Museum, 178, 505, 52, 34, 28, 90, Palette.Limestone, Palette.CopperPatina);
            Square("Muzejní náměstí", 178, 505, 72, 56);
            Monument("City Library", Family.Library, 250, 830, 40, 30, 27, 90, Palette.Ashlar, Palette.SlateRoof);
            Square("Knihovní náměstí", 250, 830, 64, 52);
            Monument("Republic Fountain", Family.Fountain, 26, 725, 22, 22, 11, -90, Palette.Limestone, Palette.Bronze);
            Square("Náměstí Republiky", 27, 725, 62, 60);
            Monument("Charles University", Family.University, 175, 1300, 64, 44, 32, -90, Palette.Butter, Palette.ClayRoof);
            Square("Univerzitní náměstí", 175, 1300, 94, 76);
            Monument("Palm House", Family.Conservatory, 200, 1560, 56, 30, 22, -90, Palette.Cream, Palette.CopperPatina);
            Monument("City Stadium", Family.Stadium, 655, 1625, 130, 104, 30, 90, Palette.TowerConcrete, Palette.Steel);
            Monument("Exhibition Palace", Family.ExhibitionCentre, 860, 930, 90, 56, 26, 90, Palette.GlassSky, Palette.TowerStone);
            Square("Výstaviště", 860, 930, 128, 92);
            Monument("Old Water Tower", Family.WaterTower, -70, 60, 16, 16, 40, 0, Palette.BrickBrown, Palette.CopperPatina);

            void Mark(string name, string stopName)
            {
                var slot = m.Landmarks.Find(l => l.Name == name);
                slot.Major = true; slot.StopName = stopName;
            }
            Mark("St Vitus Cathedral", "Katedrála"); Mark("Central Station", "Hlavní nádraží"); Mark("Town Hall", "Radnice");
            Mark("River Opera", "Opera"); Mark("Exchange Needle", "Vyhlídková věž"); Mark("Old Market Hall", "Tržnice");
            Mark("National Museum", "Národní muzeum"); Mark("City Library", "Knihovna"); Mark("Republic Fountain", "Náměstí Republiky");
            Mark("Charles University", "Univerzita"); Mark("Palm House", "Botanická zahrada"); Mark("City Stadium", "Stadion");
            Mark("Exhibition Palace", "Výstaviště"); Mark("Old Water Tower", "Vodárenská věž");
            return m;
        }
    }
}
