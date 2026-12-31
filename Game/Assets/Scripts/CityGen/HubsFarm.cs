using System;

namespace TerribleTransit.CityGen
{
    /// <summary>
    /// The working farms of the countryside quarter (<see cref="ZoneKind.Farmland"/>): a yard with house, barn and silo
    /// at the east end, where the road from town arrives, strip fields behind it, an orchard and hedgerow trees. The
    /// streets round the zone are ordinary drivable streets. Scenery only, like the other hubs; layout and meshes.
    /// </summary>
    public static partial class Hubs
    {
        public const int Farmhouse = 17, Barn = 18, Silo = 19, HayBales = 20;

        static readonly int[] Crops = { Palette.Butter, Palette.Ochre, Palette.CanopyBright, Palette.Bark, Palette.Sage };
        static readonly int[] HouseWalls = { Palette.Cream, Palette.Butter, Palette.Limestone, Palette.Peach };
        static readonly int[] BarnWalls = { Palette.BrickRed, Palette.DarkTimber, Palette.BrickBrown };

        /// <summary>How much of the zone's east end the yard takes.</summary>
        const double YardWidth = 72;

        static void LayFarm(Layout s)
        {
            s.Floor(0.09f, Palette.Meadow, Surface.Vegetation);
            double yard = Math.Max(0, s.W - YardWidth);

            // Strip fields: each a crop of its own, drawn as furrows with grass between the strips.
            const double Strip = 34;
            for (double u = 14; u + Strip <= yard - 4; u += Strip + 4)
            {
                int crop = s.Shape.Pick(Crops);
                for (double a = u + 1; a < u + Strip - 2; a += 6)
                    s.Pad(a, 8, a + 2.8, s.D - 14, 0.11f, crop, Surface.Matte);
            }
            // Poplars along the far side and fruit trees along the north.
            for (double v = 8; v < s.D - 30; v += 33) Clump(s, 6, v + 8, 1.5, 3, TreeSpecies.Poplar);
            for (double u = 14; u < yard - 22; u += 30) Line(s, u, s.D - 7, 7, 4, TreeSpecies.Birch, 6);

            // The yard: the house faces the road to the south, the barn and silo stand behind it.
            s.Pad(yard + 4, 4, s.W - 4, 62, 0.13f, Palette.Ashlar, Surface.Stone);
            s.Put(Farmhouse, yard + 22, 17, 16, 9, 6, s.Finish.Pick(HouseWalls));
            s.Put(Barn, yard + 30, 48, 26, 13, 6.5, s.Finish.Pick(BarnWalls));
            s.Put(Silo, s.W - 12, 46, 6, 6, 12, Palette.Ashlar);
            s.Put(HayBales, s.W - 16, 22, 9, 5, 2.2, Palette.Butter);
            for (double v = 14; v < 62; v += 12) s.Put(Fence, yard + 2, v, 12, 0.3, 1.3, 0, 90);
            s.Put(LampPost, yard + 38, 30, 0.5, 0.5, 6);

            // The orchard fills the rest of the east end.
            for (double v = 76; v < s.D - 8; v += 11) Line(s, yard + 10, v, 10, 6, TreeSpecies.Oak, 4.5);
        }

        /// <summary>Meshes of the farm things, in the item's own frame.</summary>
        static void BuildRural(MeshData m, SiteItem item, int lod, ref CityRandom random)
        {
            float w = (float)item.W, d = (float)item.D, h = (float)item.H;
            switch (item.Kind)
            {
                case Farmhouse:
                {
                    int roof = random.Chance(0.5) ? Palette.ClayRoof : Palette.SlateRoof;
                    m.Box(0f, 0f, 0f, w, h, d, item.Color, Surface.PaintArch, false);
                    m.Gable(0f, h, 0f, w + 0.8f, d + 0.8f, 3.4f, true, roof, item.Color, Surface.PaintArch);
                    if (lod == 2) break;
                    m.Box(w * 0.28f, h, 0f, 0.8f, 4.2f, 0.8f, Palette.BrickRed, Surface.Brick);
                    var front = MeshData.Wall(0, 0f, 0f, w, d);
                    m.Panel(front, w * 0.5f - 0.7f, 0f, w * 0.5f + 0.7f, 2.4f, Palette.DarkTimber, Surface.Wood);
                    if (lod == 1) break;
                    foreach (float v in new[] { 1f, 3.8f })
                        for (float u = 1.4f; u + 1.3f < w; u += 3.1f)
                            if (v > 2f || Math.Abs(u + 0.65f - w * 0.5f) > 2f)
                                m.Panel(front, u, v, u + 1.3f, v + 1.4f, Palette.GlassDeep, Surface.Plastic);
                    break;
                }
                case Barn:
                {
                    m.Box(0f, 0f, 0f, w, h, d, item.Color, Surface.Wood, false);
                    m.Gable(0f, h, 0f, w + 1f, d + 1f, 3.8f, true, Palette.Charcoal, item.Color, Surface.Wood);
                    if (lod == 2) break;
                    var front = MeshData.Wall(0, 0f, 0f, w, d);
                    m.Panel(front, w * 0.5f - 2.4f, 0f, w * 0.5f + 2.4f, 4.4f, Palette.Bark, Surface.Wood);
                    if (lod == 0)
                        for (float u = 2.5f; u + 1f < w * 0.5f - 3f; u += 3.5f)
                        {
                            m.Panel(front, u, 2.6f, u + 1f, 3.6f, Palette.Charcoal, Surface.Matte);
                            m.Panel(front, w - u - 1f, 2.6f, w - u, 3.6f, Palette.Charcoal, Surface.Matte);
                        }
                    break;
                }
                case Silo:
                {
                    int sides = lod == 0 ? 12 : lod == 1 ? 8 : 5;
                    m.Prism(0f, 0f, 0f, w * 0.45f, w * 0.45f, h, sides, item.Color, Surface.Metal, false);
                    m.Prism(0f, h, 0f, w * 0.48f, 0f, 2f, sides, Palette.SlateRoof, Surface.Metal, false);
                    break;
                }
                case HayBales:
                    if (lod == 2) break;
                    for (float x = -w * 0.5f + 0.8f; x < w * 0.5f - 0.5f; x += lod == 0 ? 1.7f : 3.4f)
                        for (float z = -d * 0.5f + 0.8f; z < d * 0.5f - 0.5f; z += 1.7f)
                            m.Box(x, 0f, z, lod == 0 ? 1.4f : 3.1f, random.Chance(0.5) ? h : h * 0.55f, 1.4f, item.Color, Surface.Fabric);
                    break;
            }
        }
    }
}
