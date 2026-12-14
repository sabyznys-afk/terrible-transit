using System;
using System.Collections.Generic;

namespace TerribleTransit.CityGen
{
    // The parks themselves. Positions are the masterplan's: these zones never move.
    public static partial class Parks
    {
        static P2 V(double x, double z) => new P2(x, z);

        static readonly int[] ParkMix = { Linden, Linden, Oak, Oak, Birch, Conifer, Blossom };
        static readonly int[] WildMix = { Oak, Birch, Birch, Poplar, Willow, Linden };

        // ================================================================ Lipové sady

        static void Central(Design d)
        {
            var south = d.Gate(V(451, 1064), 45);
            var north = d.Gate(V(457, 1438), 45);
            var west = d.Gate(V(306, 1280), 45);
            var east = d.Gate(V(552, 1297), 45);
            var bridgeGate = d.Gate(V(552, 1194), 30);

            d.Water(true, V(478, 1150), V(486, 1133), V(504, 1127), V(525, 1132), V(536, 1150), V(532, 1173), V(517, 1186),
                V(515, 1194), V(518, 1204), V(533, 1216), V(538, 1232), V(527, 1247), V(505, 1253), V(485, 1247), V(474, 1230),
                V(480, 1211), V(496, 1200), V(498, 1194), V(495, 1188), V(480, 1172));

            // Flower parterre: four beds around a small fountain, hedged.
            var parterre = V(404, 1328);
            d.Box(parterre.X, parterre.Z, 56, 34, AxisY, Palette.Ashlar, Surface.Stone);
            int[] bedColor = { Palette.BrickRed, Palette.Butter, Palette.Butter, Palette.BrickRed };
            for (int i = 0; i < 4; i++)
            {
                double sx = i % 2 == 0 ? -1 : 1, sz = i < 2 ? -1 : 1;
                var bed = V(parterre.X + sx * 15, parterre.Z + sz * 9);
                d.Box(bed.X, bed.Z, 20, 11, PlazaY, Palette.HedgeGreen, Surface.Vegetation);
                d.Flat(Ellipse(bed.X, bed.Z, 7.5, 3.8, 14), InlayY, bedColor[i], Surface.Vegetation);
                d.Flat(Ellipse(bed.X, bed.Z, 3.4, 1.8, 10), BedY, Palette.Peach, Surface.Vegetation);
                d.Scatter(Flowers, bed, 7, 3.4, 34, bedColor[i], true);
                foreach (double z in new[] { bed.Z - 5.8, bed.Z + 5.8 })
                    d.Add(Hedge, V(bed.X, z), 0, 0.7, 0, 0.6, 0, new[] { V(bed.X - 10, z), V(bed.X + 10, z) });
                double x = bed.X + sx * 10.3;
                d.Add(Hedge, V(x, bed.Z), 0, 0.7, 0, 0.6, 0, new[] { V(x, bed.Z - 5.8), V(x, bed.Z + 5.8) });
            }
            d.Solids.Add(new OBB(parterre, 60, 39, 0));
            d.Add(Fountain, parterre, 0, 7, 7, 1.6);

            // The rondel where the two axes cross.
            var rondel = V(455, 1290);
            d.Flat(Ellipse(rondel.X, rondel.Z, 17, 17, 32), PlazaY, Palette.Paving, Surface.Stone);
            d.Flat(Ellipse(rondel.X, rondel.Z, 9, 9, 24), InlayY, Palette.HedgeGreen, Surface.Vegetation);
            d.Flat(Ellipse(rondel.X, rondel.Z, 7, 7, 24), BedY, Palette.BrickRed, Surface.Vegetation);
            d.Solid(Monument, rondel, 0, 9, 9, 17);
            d.Solids.Add(new OBB(rondel, 27, 27, 0));
            d.Scatter(Flowers, rondel, 8, 8, 70, Palette.Butter, true);

            // Plazas of the bandstand and the café.
            var band = V(384, 1182);
            d.Flat(Ellipse(band.X, band.Z, 12, 12, 28), PlazaY, Palette.Limestone, Surface.Stone);
            d.Solid(Bandstand, band, 90, 11, 11, 7);
            var cafe = V(427, 1224);
            d.Box(440, 1224, 12, 24, PlazaY, Palette.Paving, Surface.Stone);
            d.Solid(Cafe, cafe, -90, 17, 10, 6);
            for (int i = 0; i < 4; i++)
                d.Solid(Table, V(439 + (i % 2) * 3.4, 1215 + i * 5.6), 25 * i, 1.6, 1.6, 0, 1);

            var playground = V(522, 1397);
            d.Box(playground.X, playground.Z, 32, 24, SurfaceY, Palette.Terracotta, Surface.Rubber);
            d.Box(playground.X - 8, playground.Z + 5, 10, 9, LineY, Palette.DustyBlue, Surface.Rubber);
            d.Solid(Playground, playground, 0, 30, 22);

            // Axes: the lime avenue west to east, and south to north.
            var avenueW = d.Walk(6.5, Palette.Paving, AxisY, west.At, west.At + west.In * 14, V(345, 1286), V(404, 1290), V(439, 1290));
            var avenueE = d.Walk(6.5, Palette.Paving, AxisY, V(471, 1290), V(510, 1293), east.At + east.In * 14, east.At);
            var axisS = d.Walk(5, Palette.Paving, AxisY, south.At, south.At + south.In * 12, V(451, 1110), V(448, 1150), V(449, 1194), V(451, 1245), V(455, 1274));
            var axisN = d.Walk(5, Palette.Paving, AxisY, V(455, 1306), V(456, 1350), V(457, 1400), north.At + north.In * 12, north.At);
            d.Loop(3.5, Palette.Paving, PathY, V(455, 1276), V(469, 1290), V(455, 1304), V(441, 1290));

            // Curving paths: the great meadow, the west and north rounds, the lake walk.
            var meadow = d.Loop(3.2, Palette.Limestone, PathY, V(322, 1096), V(350, 1076), V(395, 1086), V(430, 1105), V(448, 1148),
                V(424, 1178), V(384, 1182), V(345, 1168), V(318, 1130));
            var westWalk = d.Walk(3, Palette.Limestone, PathY, V(384, 1182), V(352, 1212), V(338, 1250), V(347, 1286));
            var northWalk = d.Walk(3.2, Palette.Limestone, PathY, V(347, 1286), V(354, 1345), V(372, 1392), V(420, 1417), V(470, 1398),
                V(502, 1374), V(540, 1348), V(544, 1318), V(538, 1293));
            var lake = d.Walk(3, Palette.Limestone, PathY, V(448, 1150), V(462, 1122), V(497, 1108), V(536, 1121), V(546, 1155),
                V(538, 1190), V(547, 1225), V(543, 1258), V(520, 1268), V(488, 1266), V(466, 1254), V(451, 1245));
            var cross = d.Walk(3.5, Palette.Limestone, PathY, V(449, 1194), V(470, 1194), V(495, 1194));
            var crossE = d.Walk(3.5, Palette.Limestone, PathY, V(517, 1194), V(534, 1194), bridgeGate.At);
            d.Walk(3, Palette.Limestone, PathY, V(384, 1182), V(415, 1198), V(449, 1194));
            d.Add(Bridge, V(506, 1194), 90, 4.2, 28, 2.1);
            d.Solids.Add(new OBB(V(506, 1194), 4.2, 30, 90));

            // The lawns that stay open, mown in stripes.
            Stripes(d, V(384, 1130), 40, 33);
            Stripes(d, V(505, 1338), 25, 20);
            Stripes(d, V(403, 1378), 30, 18);
            d.Open.Add((V(314, 1240), 14, 30));

            // The boathouse end of the lake.
            d.Add(Jetty, V(491, 1137), 180, 3, 10);
            d.Add(Boat, V(498, 1140), 25, 1.6, 3.4, 0, Palette.BrickRed);
            d.Add(Boat, V(510, 1163), 110, 1.6, 3.4, 0, Palette.DustyBlue);
            d.Add(Boat, V(503, 1229), -50, 1.6, 3.4, 0, Palette.Butter);
            d.Add(Ducks, V(512, 1147), 0, 0, 0, 0, 0, new[] { V(508, 1148), V(511, 1146), V(514, 1147.5), V(516, 1144), V(494, 1222), V(497, 1226) });
            d.Add(LilyPads, V(525, 1232), 0, 0, 0, 0, 0, new[] { V(522, 1230), V(525, 1234), V(527, 1229), V(521, 1238), V(528, 1237), V(524, 1226), V(530, 1233) });
            d.Reedbank(d.Waters[0], 9, 7);

            // Monuments and sculpture.
            d.Solid(Sculpture, V(403, 1264), 20, 3.4, 3.4, 4, 0);
            d.Solid(Sculpture, V(490, 1310), 0, 2.4, 2.4, 3.5, 3);
            d.Solid(Sculpture, V(423, 1132), -30, 3, 3, 4, 1);
            d.Solid(Sculpture, V(535, 1302), 0, 2.4, 2.4, 3.6, 2);
            d.Solid(Sculpture, V(330, 1304), 90, 2.4, 2.4, 3.5, 3);

            d.Connect(3, Palette.Limestone);
            d.Gateways(true);
            d.Enclose(0.6, Palette.Charcoal);
            foreach (var way in new[] { avenueW, avenueE, axisS, axisN }) d.Furnish(way, 17, 26);
            d.Furnish(meadow, 26, 30);
            d.Furnish(northWalk, 28, 36);
            d.Furnish(lake, 24, 27);
            d.Furnish(westWalk, 26, 33);

            // Lipové sady: double lines of limes along both axes.
            foreach (var way in new[] { avenueW, avenueE }) d.Avenue(way, 9.5, 6.4, Linden);
            foreach (var way in new[] { axisS, axisN }) d.Avenue(way, 10.5, 5.2, Linden);
            d.Grove(V(486, 1122), 9, 3, Willow);
            d.Grove(V(540, 1205), 8, 2, Willow);
            d.Grove(V(466, 1236), 8, 2, Willow);
            d.Woodland(23, 0.66, 2, 6, ParkMix);
            d.Scatter(Shrubs, V(384, 1196), 16, 5, 14, 0);
            d.Scatter(Shrubs, V(418, 1232), 5, 16, 10, 0);
            d.Scatter(Shrubs, V(522, 1420), 20, 4, 16, 0);
            d.Scatter(Shrubs, V(315, 1085), 12, 14, 14, 0);
            d.Scatter(Flowers, V(384, 1182), 16, 16, 60, Palette.Peach);
        }

        /// <summary>A mown lawn: stripes clipped to an ellipse.</summary>
        static void Stripes(Design d, P2 c, double rx, double rz)
        {
            var oval = Ellipse(c.X, c.Z, rx, rz, 28);
            for (double x = c.X - rx; x < c.X + rx; x += 8)
            {
                var strip = Poly.Clip(Poly.Clip(oval, V(x, c.Z), V(1, 0)), V(x + 4, c.Z), V(-1, 0));
                if (strip.Count >= 3) d.Flat(strip, MeadowY, Palette.CanopyBright, Surface.Vegetation);
            }
            d.Open.Add((c, rx, rz));
        }

        // ================================================================ the river parks

        static void Meadows(Design d, P2 c, double rx, double rz, int color, int flower, bool open = true)
        {
            d.Flat(Ellipse(c.X, c.Z, rx, rz, 18, 0.22, d.Seed), MeadowY, color, Surface.Vegetation);
            d.Scatter(Flowers, c, rx * 0.85, rz * 0.85, (int)(rx * rz / 11), flower);
            d.Scatter(Flowers, c + V(rx * 0.2, -rz * 0.15), rx * 0.6, rz * 0.6, (int)(rx * rz / 26), Palette.Cream);
            if (open) d.Open.Add((c, rx, rz));
        }

        static void Nabrezi(Design d)
        {
            d.Water(false, V(-327, 712), V(-316, 697), V(-296, 694), V(-279, 704), V(-274, 720), V(-283, 737), V(-299, 742),
                V(-312, 733), V(-326, 728));
            d.Water(false, V(-246, 722), V(-238, 710), V(-222, 712), V(-214, 724), V(-221, 737), V(-236, 738));

            var river = d.Walk(3, Palette.Limestone, PathY, V(-408, 682), V(-376, 690), V(-339, 674), V(-300, 668), V(-264, 664),
                V(-228, 655), V(-190, 661), V(-150, 652));
            var upper = d.Walk(2.6, Palette.Ochre, PathY, V(-408, 762), V(-374, 781), V(-339, 788), V(-300, 763), V(-264, 778),
                V(-228, 793), V(-190, 776), V(-168, 750), V(-150, 742));
            d.Walk(2.4, Palette.Ochre, PathY, V(-339, 674), V(-350, 705), V(-343, 745), V(-339, 788));
            d.Walk(2.4, Palette.Ochre, PathY, V(-228, 655), V(-259, 690), V(-258, 733), V(-264, 778));
            d.Walk(2.4, Palette.Ochre, PathY, V(-190, 661), V(-194, 700), V(-188, 742), V(-190, 776));

            Meadows(d, V(-382, 727), 22, 27, Palette.HillGrass, Palette.Butter);
            Meadows(d, V(-222, 768), 24, 13, Palette.Sage, Palette.Peach);
            Meadows(d, V(-300, 797), 30, 13, Palette.HillGrass, Palette.Butter);
            Meadows(d, V(-168, 704), 16, 24, Palette.Sage, Palette.DustyBlue);

            d.Add(Jetty, V(-299, 697.5), 0, 3, 11);
            d.Add(Boat, V(-293, 703), 70, 1.6, 3.4, 0, Palette.Sage);
            d.Add(Ducks, V(-292, 724), 0, 0, 0, 0, 0, new[] { V(-292, 724), V(-289, 722), V(-296, 728), V(-232, 724), V(-228, 728) });
            d.Add(LilyPads, V(-307, 724), 0, 0, 0, 0, 0, new[] { V(-308, 722), V(-305, 726), V(-311, 726), V(-303, 721), V(-226, 717), V(-223, 720) });
            foreach (var pond in d.Waters) d.Reedbank(pond, 4, 8);

            // A timber lookout towards the river, and picnic tables in the western meadow.
            d.Solid(Deck, V(-285, 659), 180, 12, 6, 0);
            for (int i = 0; i < 5; i++)
            {
                var at = V(-394 + i * 8, 748 - (i % 2) * 7 + i);
                if (d.Free(at, 1.6)) d.Solid(Table, at, i * 37, 2.4, 2.4);
            }

            d.Connect(2.4, Palette.Ochre);
            d.Gateways(false);
            d.Furnish(river, 32, 21);
            d.Furnish(upper, 44, 40);

            foreach (var at in new[] { V(-332, 702), V(-318, 686), V(-270, 708), V(-290, 748), V(-250, 715), V(-211, 737), V(-355, 676), V(-245, 668), V(-175, 670) })
                d.Grove(at, 8, 3, Willow);
            d.Woodland(21, 0.6, 2, 6, WildMix);
            d.Scatter(Shrubs, V(-400, 800), 10, 16, 16, 0);
            d.Scatter(Shrubs, V(-240, 808), 22, 7, 18, 0);
            d.Scatter(Rocks, V(-325, 735), 5, 5, 7, Palette.DarkStone);
            d.Scatter(Rocks, V(-214, 715), 4, 5, 5, Palette.DarkStone);
        }

        static void Louky(Design d)
        {
            d.Water(false, V(-648, 752), V(-638, 738), V(-619, 735), V(-603, 747), V(-606, 765), V(-623, 774), V(-640, 768));
            d.Water(false, V(-537, 738), V(-524, 721), V(-500, 718), V(-478, 728), V(-477, 748), V(-497, 761), V(-521, 757));

            var river = d.Walk(2.8, Palette.Limestone, PathY, V(-690, 724), V(-655, 712), V(-600, 706), V(-553, 690), V(-503, 697), V(-470, 683), V(-433, 684));
            var upper = d.Walk(2.6, Palette.Ochre, PathY, V(-690, 776), V(-662, 803), V(-630, 831), V(-596, 820), V(-563, 818),
                V(-525, 790), V(-497, 830), V(-470, 800), V(-433, 781));
            d.Walk(2.4, Palette.Ochre, PathY, V(-600, 706), V(-580, 740), V(-589, 790), V(-563, 818));
            d.Walk(2.4, Palette.Ochre, PathY, V(-503, 697), V(-458, 718), V(-455, 760), V(-470, 800));

            // Wide hay meadows: mostly open country, the trees keeping to the edges and the water.
            Meadows(d, V(-548, 757), 19, 23, Palette.HillGrass, Palette.Butter);
            Meadows(d, V(-668, 748), 17, 20, Palette.Sage, Palette.Peach);
            Meadows(d, V(-545, 838), 32, 15, Palette.HillGrass, Palette.DustyBlue);
            Meadows(d, V(-620, 800), 25, 15, Palette.Ochre, Palette.Butter);
            Meadows(d, V(-460, 838), 20, 15, Palette.Sage, Palette.Cream);

            d.Add(Jetty, V(-508, 720), 0, 2.6, 9);
            d.Add(Boat, V(-495, 728), -20, 1.6, 3.4, 0, Palette.BrickBrown);
            d.Add(Ducks, V(-500, 742), 0, 0, 0, 0, 0, new[] { V(-500, 742), V(-497, 745), V(-504, 747), V(-621, 752) });
            d.Add(LilyPads, V(-627, 760), 0, 0, 0, 0, 0, new[] { V(-628, 760), V(-624, 763), V(-631, 757), V(-489, 751), V(-486, 747) });
            foreach (var pond in d.Waters) d.Reedbank(pond, 3, 8);
            d.Solid(Deck, V(-545, 709), 180, 10, 5, 0);
            for (int i = 0; i < 4; i++)
            {
                var at = V(-675 + i * 9, 835 + (i % 2) * 6);
                if (d.Free(at, 1.6)) d.Solid(Table, at, i * 51, 2.4, 2.4);
            }

            d.Connect(2.4, Palette.Ochre);
            d.Gateways(false);
            d.Furnish(river, 36, 24);
            d.Furnish(upper, 46, 48);

            foreach (var at in new[] { V(-652, 735), V(-598, 770), V(-541, 720), V(-471, 725), V(-500, 768), V(-670, 718), V(-520, 690), V(-452, 690) })
                d.Grove(at, 8, 3, Willow);
            d.Grove(V(-683, 850), 12, 8, Poplar);
            d.Grove(V(-440, 850), 12, 7, Poplar);
            d.Woodland(24, 0.55, 2, 6, WildMix);
            d.Scatter(Shrubs, V(-680, 800), 8, 25, 18, 0);
            d.Scatter(Shrubs, V(-440, 740), 7, 22, 14, 0);
            d.Scatter(Rocks, V(-600, 735), 5, 6, 7, Palette.DarkStone);
        }

        // ================================================================ Botanická zahrada

        static void Botanic(Design d)
        {
            var main = d.Gate(V(332, 1560), 18);
            var westS = d.Gate(V(70, 1529), 30);
            var westN = d.Gate(V(70, 1587), 30);

            // Forecourt and promenade around the Palm House.
            d.Box(228, 1560, 14, 54, AxisY, Palette.Paving, Surface.Stone);
            var promenade = new[] { V(176, 1523), V(224, 1523), V(224, 1597), V(176, 1597) };
            for (int i = 0; i < 4; i++) d.Walk(4, Palette.Paving, PathY, promenade[i], promenade[(i + 1) % 4]);

            // The fountain circle and the main axis from the route.
            var circle = V(250, 1560);
            d.Flat(Ellipse(circle.X, circle.Z, 12, 12, 28), PlazaY, Palette.Limestone, Surface.Stone);
            d.Solid(Fountain, circle, 0, 10, 10, 2.6);
            d.Solids.Add(new OBB(circle, 22, 22, 0));
            d.Solids.Add(new OBB(V(228, 1560), 16, 56, 0));
            var axis = d.Walk(5.5, Palette.Paving, AxisY, V(261, 1560), V(290, 1560), main.At);

            var westA = d.Walk(3, Palette.Limestone, PathY, westS.At, V(100, 1532), V(140, 1550), V(176, 1545));
            var westB = d.Walk(3, Palette.Limestone, PathY, westN.At, V(98, 1590), V(140, 1591), V(176, 1580));
            var cross = d.Walk(3, Palette.Limestone, PathY, V(106, 1656), V(96, 1615), V(108, 1570), V(100, 1532), V(92, 1466));
            var east = d.Walk(3, Palette.Limestone, PathY, V(258, 1466), V(268, 1510), V(268, 1548));
            var eastN = d.Walk(3, Palette.Limestone, PathY, V(268, 1572), V(268, 1610), V(254, 1656));
            var northWalk = d.Walk(3, Palette.Limestone, PathY, V(80, 1640), V(106, 1656), V(150, 1646), V(200, 1627), V(268, 1636), V(322, 1643));
            var southWalk = d.Walk(3, Palette.Limestone, PathY, V(78, 1490), V(130, 1500), V(200, 1486), V(262, 1496), V(322, 1482));
            d.Walk(3.5, Palette.Paving, PathY, V(200, 1486), V(200, 1523));
            d.Walk(3.5, Palette.Paving, PathY, V(200, 1597), V(200, 1627));

            // Rose garden: rings of beds with a hedge broken at four gates.
            var rose = V(301, 1522);
            double[] radius = { 17, 13.5, 9, 4.5 };
            int[] ring = { Palette.HedgeGreen, Palette.Peach, Palette.BrickRed, Palette.Cream };
            for (int i = 0; i < 4; i++) d.Flat(Ellipse(rose.X, rose.Z, radius[i], radius[i], 28), MeadowY + i * 0.006f, ring[i], Surface.Vegetation);
            d.Box(rose.X, rose.Z, 36, 2.4, 0.152f, Palette.Ashlar, Surface.Stone);
            d.Box(rose.X, rose.Z, 2.4, 36, 0.152f, Palette.Ashlar, Surface.Stone);
            HedgeRing(d, rose, 18, 4, 0.8);
            d.Scatter(Flowers, rose, 16, 16, 120, Palette.BrickRed, true);
            d.Scatter(Flowers, rose, 9, 9, 50, Palette.Cream, true);
            d.Solids.Add(new OBB(rose, 33, 33, 0));
            d.Add(RoseArch, rose + V(0, 18.6), 0, 3.2, 1.6, 3);
            d.Add(RoseArch, rose + V(0, -18.6), 0, 3.2, 1.6, 3);

            // Water garden with a lily pool.
            var pool = V(301, 1602);
            d.Flat(Ellipse(pool.X, pool.Z, 17, 17, 28), PlazaY, Palette.Ashlar, Surface.Stone);
            var rim = new P2[10];
            for (int i = 0; i < 10; i++) rim[i] = pool + V(Math.Cos(i * Math.PI / 5), Math.Sin(i * Math.PI / 5)) * 12;
            d.Water(true, rim);
            d.Solids.Add(new OBB(pool, 32, 32, 0));
            d.Add(Fountain, pool, 0, 4, 4, 2.2, 1);
            var pads = new P2[12];
            for (int i = 0; i < 12; i++) pads[i] = pool + V(Math.Cos(i * 0.55 + 0.3), Math.Sin(i * 0.55 + 0.3)) * (6 + i % 4 * 1.3);
            d.Add(LilyPads, pool, 0, 0, 0, 0, 0, pads);
            d.Scatter(Flowers, pool, 16, 16, 40, Palette.Butter);

            // Herb parterre: a grid on purpose - the one place a botanist insists on it.
            int[] herb = { Palette.Sage, Palette.HillGrass, Palette.CanopyBright, Palette.Sage, Palette.DustyBlue, Palette.Ochre };
            d.Box(148, 1524, 40, 30, SurfaceY, Palette.Limestone, Surface.Stone);
            for (int i = 0; i < 4; i++)
                for (int k = 0; k < 3; k++)
                {
                    var bed = V(133.6 + i * 9.6, 1514.5 + k * 9.5);
                    d.Box(bed.X, bed.Z, 7, 6.5, BedY, herb[(i + k * 2) % herb.Length], Surface.Vegetation);
                    d.Scatter(Shrubs, bed, 2.6, 2.4, 3, 1, true);
                    if ((i + k) % 3 == 0) d.Add(Deck, bed + V(0, -3.8), 0, 0.8, 0.3, 0.7, 1);
                }
            d.Solids.Add(new OBB(V(148, 1524), 40, 30, 0));

            // Alpine rockery.
            var alpine = V(140, 1619);
            d.Flat(Ellipse(alpine.X, alpine.Z, 19, 13, 18, 0.2, d.Seed), MeadowY, Palette.Ashlar, Surface.Stone);
            d.Scatter(Rocks, alpine, 16, 11, 34, Palette.DarkStone);
            d.Scatter(Rocks, alpine, 9, 6, 12, Palette.Limestone);
            d.Scatter(Flowers, alpine, 16, 10, 60, Palette.DustyBlue);
            d.Scatter(Shrubs, alpine, 15, 10, 10, 1);
            d.Grove(alpine, 13, 4, Conifer, true);
            d.Solids.Add(new OBB(alpine, 34, 22, 0));

            // Hedge maze.
            var maze = V(137, 1570);
            d.Box(maze.X, maze.Z, 30, 27, SurfaceY, Palette.Limestone, Surface.Stone);
            for (int k = 0; k < 4; k++)
            {
                double hw = 14 - k * 3.4, hd = 12.5 - k * 3.1;
                var c = new[] { V(maze.X - hw, maze.Z - hd), V(maze.X + hw, maze.Z - hd), V(maze.X + hw, maze.Z + hd), V(maze.X - hw, maze.Z + hd) };
                for (int side = 0; side < 4; side++)
                {
                    P2 a = c[side], b = c[(side + 1) % 4];
                    if (side != k % 4) { MazeHedge(d, a, b); continue; }
                    MazeHedge(d, a, a + (b - a) * 0.38);
                    MazeHedge(d, a + (b - a) * 0.62, b);
                }
            }
            d.Solids.Add(new OBB(maze, 30, 27, 0));

            // Herbaceous borders along the main axis, and pergolas.
            foreach (double z in new[] { 1554.6, 1565.4 })
            {
                d.Box(296, z, 56, 2.6, MeadowY, z < 1560 ? Palette.Peach : Palette.Butter, Surface.Vegetation);
                d.Scatter(Flowers, V(296, z), 29, 1.1, 60, z < 1560 ? Palette.BrickRed : Palette.DustyBlue);
                d.Solids.Add(new OBB(V(296, z), 56, 2.6, 0));
            }
            d.Add(Pergola, V(100, 1605), 0, 4.4, 0, 3, 0, new[] { V(98.5, 1622), V(96.5, 1610), V(99, 1598) });
            d.Add(Pergola, V(236, 1491), 0, 4.4, 0, 3, 0, new[] { V(218, 1489.5), V(236, 1492.5), V(254, 1495) });

            d.Connect(2.6, Palette.Limestone);
            d.Gateways(true);
            d.Enclose(0.6, Palette.HedgeGreen);
            d.Furnish(axis, 14, 18);
            foreach (var way in new[] { westA, westB, cross, east, eastN }) d.Furnish(way, 30, 30);
            d.Furnish(northWalk, 30, 34);
            d.Furnish(southWalk, 28, 34);
            foreach (double z in new[] { 1540.0, 1580.0 })
                if (d.Free(V(234, z), 0.8, 0)) d.Solid(Bench, V(234, z), 90, 1.8, 0.8);

            // Arboretum: blossom by the roses, conifers along the north wall.
            d.Grove(V(285, 1493), 10, 4, Blossom);
            d.Grove(V(322, 1540), 8, 3, Blossom);
            d.Grove(V(240, 1520), 9, 4, Blossom);
            for (double x = 80; x < 320; x += 22) d.Grove(V(x, 1653), 7, 3, Conifer);
            d.Woodland(20, 0.55, 2, 4, new[] { Linden, Oak, Birch, Blossom, Conifer, Poplar, Willow });
            d.Scatter(Shrubs, V(120, 1475), 36, 6, 30, 1);
            d.Scatter(Shrubs, V(300, 1630), 24, 6, 22, 1);
        }

        static void MazeHedge(Design d, P2 a, P2 b) => d.Add(Hedge, (a + b) * 0.5, 0, 1.0, 0, 1.3, 0, new[] { a, b });

        static void HedgeRing(Design d, P2 c, double r, int quarters, double height)
        {
            for (int q = 0; q < quarters; q++)
            {
                var run = new P2[5];
                for (int i = 0; i < 5; i++)
                {
                    double a = (q + 0.12 + 0.76 * i / 4) * Math.PI * 2 / quarters;
                    run[i] = c + V(Math.Cos(a), Math.Sin(a)) * r;
                }
                d.Add(Hedge, run[2], 0, 0.8, 0, height, 0, run);
            }
        }

        // ================================================================ Sportovní park

        static void Sports(Design d)
        {
            // Athletics: a 400 m style track around the main pitch.
            var track = V(552, 1565);
            d.Flat(Capsule(track, 40, 44), SurfaceY, Palette.Terracotta, Surface.Rubber);
            d.Flat(Capsule(track, 40, 34), 0.131f, Palette.HillGrass, Surface.Vegetation);
            foreach (double r in new[] { 36.5, 39.0, 41.5 }) Ring(d, Capsule(track, 40, r), 0.22, LineY);
            d.Box(track.X + 39, track.Z + 40, 10, 0.5, 0.1365f, Palette.Cream, Surface.Plastic);
            Pitch(d, track, 56, 90, 0);
            d.Solids.Add(new OBB(track, 90, 172, 0));
            foreach (var corner in new[] { V(510, 1490), V(510, 1640), V(594, 1490), V(594, 1640) }) Mast(d, corner, track, 20);
            d.Solid(Bleachers, V(498, 1565), -90, 56, 9, 5, Palette.DustyBlue);

            // Two more pitches east of the stadium, five-a-side courts above them, sand and games below.
            Pitch(d, V(745, 1580), 45, 84, 0);
            Pitch(d, V(797, 1580), 45, 84, 0);
            foreach (var corner in new[] { V(719, 1535), V(771, 1535), V(771, 1625), V(823, 1625) }) Mast(d, corner, corner + V(20, 0), 16);
            d.Solid(Bleachers, V(718, 1580), -90, 44, 6, 4, Palette.BrickRed);
            Court(d, V(745, 1662), 30, 18, Palette.DustyBlue);
            Court(d, V(790, 1662), 30, 18, Palette.Sage);

            foreach (double x in new[] { 738.0, 764.0 }) Volleyball(d, V(x, 1509));
            var play = V(808, 1509);
            d.Box(play.X, play.Z, 32, 24, SurfaceY, Palette.DustyBlue, Surface.Rubber);
            d.Solid(Playground, play, 180, 30, 22);

            // Basketball and the clubhouse south of the stadium.
            Court(d, V(625, 1502), 28, 15, Palette.Terracotta);
            Court(d, V(625, 1532), 28, 15, Palette.Terracotta);
            d.Box(674, 1517, 44, 34, SurfaceY, Palette.Paving, Surface.Stone);
            d.Solid(Clubhouse, V(674, 1526), 0, 28, 13, 7);
            for (int i = 0; i < 4; i++) d.Solid(Table, V(660 + i * 9, 1509), i * 30, 1.6, 1.6, 0, 1);

            // Tennis in the north, and a training ground beside it.
            d.Box(666, 1747, 104, 40, SurfaceY, Palette.Sage, Surface.Rubber);
            for (int i = 0; i < 6; i++) Tennis(d, V(623.5 + i * 17, 1747));
            var wire = new[] { V(613, 1726), V(719, 1726), V(719, 1768), V(613, 1768) };
            for (int i = 0; i < 4; i++)
            {
                P2 a = wire[i], b = wire[(i + 1) % 4];
                int parts = (int)Math.Ceiling(P2.Distance(a, b) / 30);
                for (int k = 0; k < parts; k++)
                {
                    P2 p = a + (b - a) * ((double)k / parts), q = a + (b - a) * ((double)(k + 1) / parts);
                    d.Add(Fence, (p + q) * 0.5, 0, 0, 0, 3.2, Palette.Steel, new[] { p, q });
                }
            }
            d.Solids.Add(new OBB(V(666, 1747), 106, 42, 0));
            Pitch(d, V(553, 1745), 44, 72, 90);
            // Throwing circle and its sector.
            d.Flat(new List<P2> { V(738, 1722), V(806, 1730), V(806, 1768), V(738, 1735) }, MeadowY, Palette.HillGrass, Surface.Vegetation);
            d.Flat(Ellipse(740, 1728.5, 3, 3, 14), LineY, Palette.Ashlar, Surface.Concrete);
            d.Open.Add((V(775, 1742), 36, 24));

            var south = d.Walk(3.5, Palette.Paving, PathY, V(478, 1474), V(583, 1474), V(712, 1474), V(832, 1474));
            var west = d.Walk(3, Palette.Paving, PathY, V(485, 1474), V(485, 1565), V(485, 1650), V(487, 1668));
            var mid = d.Walk(3.5, Palette.Paving, AxisY, V(599.5, 1474), V(599.5, 1570), V(599.5, 1698));
            var eastWalk = d.Walk(3, Palette.Paving, PathY, V(712.5, 1474), V(712.5, 1560), V(712.5, 1699));
            d.Walk(3, Palette.Paving, PathY, V(487, 1668), V(540, 1668.5), V(599.5, 1668));
            var north = d.Walk(3.5, Palette.Paving, PathY, V(599.5, 1698), V(660, 1699), V(712.5, 1699), V(830, 1699));
            d.Walk(3, Palette.Paving, PathY, V(599.5, 1698), V(599.5, 1716), V(599.5, 1786));
            d.Walk(3, Palette.Paving, PathY, V(712.5, 1699), V(726, 1712), V(728, 1786));

            d.Connect(2.8, Palette.Paving);
            d.Gateways(true);
            d.Enclose(0.6, Palette.Steel);
            foreach (var way in new[] { south, mid, north, eastWalk }) d.Furnish(way, 24, 34);
            d.Furnish(west, 30, 40);

            // A green frame and tree lines between the grounds.
            d.Avenue(south, 12, 4.5, Poplar);
            d.Avenue(north, 13, 4.5, Linden);
            for (double x = 486; x < 830; x += 24) d.Grove(V(x, 1783), 8, 4, x < 650 ? Linden : Oak);
            for (double z = 1488; z < 1780; z += 26) d.Grove(V(830, z), 7, 3, Poplar);
            foreach (var at in new[] { V(495, 1488), V(500, 1650), V(495, 1760), V(727, 1650), V(830, 1760), V(605, 1490) }) d.Grove(at, 9, 5, Oak);
            d.Woodland(26, 0.5, 2, 4, new[] { Linden, Oak, Birch, Poplar });
            d.Scatter(Shrubs, V(645, 1482), 26, 3, 16, 0);
            d.Scatter(Shrubs, V(502, 1700), 6, 14, 10, 0);
        }

        /// <summary>A running-track outline: two straights of 2 x half along z and two half circles.</summary>
        static List<P2> Capsule(P2 c, double half, double r)
        {
            var ring = new List<P2>();
            for (int i = 0; i <= 14; i++) { double a = Math.PI * i / 14; ring.Add(c + V(Math.Cos(a) * r, half + Math.Sin(a) * r)); }
            for (int i = 0; i <= 14; i++) { double a = Math.PI + Math.PI * i / 14; ring.Add(c + V(Math.Cos(a) * r, -half + Math.Sin(a) * r)); }
            return ring;
        }

        /// <summary>A painted line along a closed outline.</summary>
        static void Ring(Design d, List<P2> outline, double width, float y)
        {
            var points = new List<P2>(outline) { outline[0] };
            d.Ways.Add(new Way { Points = points, Width = width, Color = Palette.Cream, Surf = Surface.Plastic, Y = y });
        }

        /// <summary>A painted line. Ways in the list also keep trees off, which pitches want anyway.</summary>
        static void Line(Design d, P2 a, P2 b, float y = LineY) =>
            d.Ways.Add(new Way { Points = new List<P2> { a, b }, Width = 0.25, Color = Palette.Cream, Surf = Surface.Plastic, Y = y });

        /// <summary>A football pitch: length runs along z, or along x when turned by 90.</summary>
        static void Pitch(Design d, P2 c, double width, double length, double yaw)
        {
            bool turned = yaw != 0;
            P2 W(double x, double z) => turned ? c + V(z, x) : c + V(x, z);
            double hw = width * 0.5 - 1.5, hl = length * 0.5 - 2;
            int stripes = 8;
            for (int i = 0; i < stripes; i++)
            {
                double z0 = -length * 0.5 + length * i / stripes, z1 = z0 + length / stripes;
                d.Flat(new List<P2> { W(-width * 0.5, z0), W(width * 0.5, z0), W(width * 0.5, z1), W(-width * 0.5, z1) },
                    SurfaceY + 0.004f, i % 2 == 0 ? Palette.CanopyBright : Palette.Meadow, Surface.Vegetation);
            }
            Line(d, W(-hw, -hl), W(hw, -hl)); Line(d, W(hw, -hl), W(hw, hl)); Line(d, W(hw, hl), W(-hw, hl)); Line(d, W(-hw, hl), W(-hw, -hl));
            Line(d, W(-hw, 0), W(hw, 0));
            var circle = new List<P2>();
            for (int i = 0; i < 20; i++) circle.Add(W(Math.Cos(i * Math.PI / 10) * 7, Math.Sin(i * Math.PI / 10) * 7));
            Ring(d, circle, 0.25, LineY);
            foreach (int end in new[] { -1, 1 })
            {
                double box = Math.Min(14, hw - 3);
                Line(d, W(-box, end * hl), W(-box, end * (hl - 12))); Line(d, W(-box, end * (hl - 12)), W(box, end * (hl - 12)));
                Line(d, W(box, end * (hl - 12)), W(box, end * hl));
                var goal = W(0, end * hl);
                // The goal's open front faces the pitch.
                d.Add(Goal, goal, Heading(W(0, end * (hl + 1)) - goal), 7.3, 1.8, 2.4);
            }
            d.Solids.Add(new OBB(c, turned ? length : width, turned ? width : length, 0));
        }

        /// <summary>A hard court lying east-west, with a hoop at each end.</summary>
        static void Court(Design d, P2 c, double w, double deep, int color)
        {
            d.Box(c.X, c.Z, w + 3, deep + 3, SurfaceY, Palette.DarkStone, Surface.Concrete);
            d.Box(c.X, c.Z, w, deep, SurfaceY + 0.004f, color, Surface.Rubber);
            double hw = w * 0.5 - 0.6, hd = deep * 0.5 - 0.6;
            Line(d, c + V(-hw, -hd), c + V(hw, -hd)); Line(d, c + V(hw, -hd), c + V(hw, hd));
            Line(d, c + V(hw, hd), c + V(-hw, hd)); Line(d, c + V(-hw, hd), c + V(-hw, -hd)); Line(d, c + V(0, -hd), c + V(0, hd));
            Ring(d, Ellipse(c.X, c.Z, 1.9, 1.9, 14), 0.2, LineY);
            d.Add(Hoop, c + V(-w * 0.5 + 0.2, 0), 90, 1.8, 1, 3.05);
            d.Add(Hoop, c + V(w * 0.5 - 0.2, 0), -90, 1.8, 1, 3.05);
            d.Solids.Add(new OBB(c, w + 3, deep + 3, 0));
        }

        static void Tennis(Design d, P2 c)
        {
            d.Box(c.X, c.Z, 11, 24, SurfaceY + 0.004f, Palette.Terracotta, Surface.Rubber);
            foreach (double x in new[] { -5.0, -3.8, 3.8, 5.0 }) Line(d, c + V(x, -11.6), c + V(x, 11.6));
            foreach (double z in new[] { -11.6, 11.6 }) Line(d, c + V(-5, z), c + V(5, z));
            foreach (double z in new[] { -6.4, 6.4 }) Line(d, c + V(-3.8, z), c + V(3.8, z));
            Line(d, c + V(0, -6.4), c + V(0, 6.4));
            d.Add(Net, c, 0, 12, 0, 1.0);
        }

        static void Volleyball(Design d, P2 c)
        {
            d.Box(c.X, c.Z, 20, 26, SurfaceY, Palette.Butter, Surface.Matte);
            foreach (double x in new[] { -4.0, 4.0 }) Line(d, c + V(x, -8), c + V(x, 8));
            foreach (double z in new[] { -8.0, 8.0 }) Line(d, c + V(-4, z), c + V(4, z));
            d.Add(Net, c, 0, 10, 0, 2.3);
            d.Solids.Add(new OBB(c, 20, 26, 0));
        }

        static void Mast(Design d, P2 at, P2 toward, double height) => d.Add(Floodlight, at, Heading(at - toward), 2.6, 0.6, height);

        // ================================================================ the neighbourhood parks

        static void Neighbourhood(Design d)
        {
            double x0 = double.MaxValue, x1 = double.MinValue, z0 = double.MaxValue, z1 = double.MinValue;
            foreach (var p in d.Zone.Outline) { x0 = Math.Min(x0, p.X); x1 = Math.Max(x1, p.X); z0 = Math.Min(z0, p.Z); z1 = Math.Max(z1, p.Z); }
            var c = V((x0 + x1) * 0.5, (z0 + z1) * 0.5);
            double w = x1 - x0, deep = z1 - z0;
            // Each of the three mirrors the plan differently.
            double mx = d.Name == 6 ? -1 : 1, mz = d.Name == 7 ? -1 : 1;
            P2 L(double u, double v) => V(c.X + mx * u * w * 0.5, c.Z + mz * v * deep * 0.5);

            var loop = d.Loop(2.8, Palette.Limestone, PathY, L(-0.62, -0.7), L(0.1, -0.76), L(0.66, -0.52), L(0.72, 0.15),
                L(0.5, 0.68), L(-0.15, 0.74), L(-0.68, 0.45), L(-0.74, -0.2));
            var across = d.Walk(2.4, Palette.Ochre, PathY, L(-0.74, -0.2), L(-0.3, -0.05), L(0.15, 0.3), L(0.5, 0.68));

            // Playground in one corner of the ring, a lawn in the middle.
            var play = L(-0.27, 0.38);
            d.Box(play.X, play.Z, 30, 24, SurfaceY, d.Name == 7 ? Palette.DustyBlue : Palette.Terracotta, Surface.Rubber);
            d.Solid(Playground, play, mz > 0 ? 0 : 180, 29, 23);
            d.Add(Fence, play, 0, 0, 0, 0.7, Palette.Ochre, new[] { play + V(-15.5, -12.5), play + V(15.5, -12.5) });
            var lawn = L(0.16, -0.24);
            d.Flat(Ellipse(lawn.X, lawn.Z, w * 0.2, deep * 0.14, 20, 0.12, d.Seed), MeadowY, Palette.CanopyBright, Surface.Vegetation);
            d.Open.Add((lawn, w * 0.21, deep * 0.16));

            var feature = L(0.34, 0.3);
            if (d.Name == 5)
            {
                // Solné sady: a little salt-market square with a fountain, and an orchard.
                d.Flat(Ellipse(feature.X, feature.Z, 9, 9, 24), PlazaY, Palette.Paving, Surface.Stone);
                d.Solid(Fountain, feature, 0, 7, 7, 2);
                d.Scatter(Flowers, feature, 11, 11, 40, Palette.Butter);
                d.Grove(L(0.4, -0.55), 15, 8, Blossom, true);
            }
            else if (d.Name == 6)
            {
                d.Water(false, feature + V(-11, -3), feature + V(-4, -10), feature + V(7, -7), feature + V(10, 3), feature + V(2, 10), feature + V(-8, 7));
                d.Add(Ducks, feature, 0, 0, 0, 0, 0, new[] { feature, feature + V(2.5, 1.5), feature + V(-3, 3) });
                d.Reedbank(d.Waters[0], 4, 7);
                d.Grove(feature + V(-12, 8), 5, 2, Willow);
                for (int i = 0; i < 2; i++) d.Solid(Table, L(-0.5 + i * 0.22, -0.45), i * 40, 2.4, 2.4);
            }
            else
            {
                // Na Výsluní: a sunny deck with a pergola and flower beds.
                d.Box(feature.X, feature.Z, 20, 14, PlazaY, Palette.Ochre, Surface.Wood);
                d.Add(Pergola, feature, 0, 7, 0, 3, 0, new[] { feature + V(-8, 0), feature + V(8, 0) });
                d.Solids.Add(new OBB(feature, 18, 8, 0));
                foreach (double s in new[] { -9.5, 9.5 })
                {
                    d.Box(feature.X, feature.Z + s, 18, 2.5, InlayY, s < 0 ? Palette.Butter : Palette.Peach, Surface.Vegetation);
                    d.Scatter(Flowers, feature + V(0, s), 8.5, 1.1, 30, Palette.BrickRed, true);
                }
            }
            d.Solid(Sculpture, L(0.82, 0.78), 30, 2.4, 2.4, 3.2, d.Name - 5);

            d.Connect(2.2, Palette.Limestone);
            d.Gateways(false);
            d.Furnish(loop, 22, 24);
            d.Furnish(across, 30, 30);
            d.Woodland(19, 0.68, 2, 5, d.Name == 7 ? new[] { Linden, Blossom, Poplar, Birch } : ParkMix);
            d.Scatter(Shrubs, L(-0.9, -0.85), 9, 8, 12, 0);
            d.Scatter(Shrubs, L(0.9, -0.8), 7, 10, 10, 0);
            d.Scatter(Shrubs, play + V(0, mz * 14), 15, 2.5, 12, 0);
        }
    }
}
