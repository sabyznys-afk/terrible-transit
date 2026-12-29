namespace TerribleTransit.CityGen
{
    /// <summary>
    /// Street furniture and parked cars as a few boxes, for the ring beyond the one where the authored models stand:
    /// without them a street ahead is bare and fills in as it is reached. All of a tile's go into one mesh, so they cost
    /// one draw call. Sizes follow the manifests of the models they stand in for.
    /// </summary>
    public static class PropProxies
    {
        public static readonly string[] CarModels = { "Car_Classic", "Car_Hatch", "Car_Saloon", "Van_Delivery" };

        /// <summary>Which of <see cref="CarModels"/> stands at this place (the near model and the far one must agree).</summary>
        public static int CarModel(in Prop p) => (int)(CityRandom.Id(p.At) % 4);

        /// <summary>Trees have their own far mesh; these are the other kinds that are drawn from a distance.</summary>
        public static bool Has(PropKind kind) =>
            kind == PropKind.Lamp || kind == PropKind.Bench || kind == PropKind.Planter || kind == PropKind.Bush || kind == PropKind.Car;

        // width, height, length of the four cars, and their paint
        static readonly float[] Width = { 1.75f, 1.99f, 2.03f, 2.23f }, Height = { 1.67f, 1.65f, 1.5f, 2.28f }, Length = { 3.93f, 3.75f, 4.55f, 4.85f };
        static readonly int[] Paint = { Palette.DustyBlue, Palette.Terracotta, Palette.SlateRoof, Palette.Cream };

        /// <summary>Appends one prop; trees and unknown kinds draw nothing.</summary>
        public static void Build(MeshData m, in Prop p)
        {
            if (!Has(p.Kind)) return;
            float s = (float)p.Scale;
            // the heights CityWorld spawns the models at
            m.SetFrame(p.At, p.Yaw, p.Kind == PropKind.Car ? 0.02 : 0.14);
            switch (p.Kind)
            {
                case PropKind.Lamp:
                    m.Box(0f, 0f, 0f, 0.16f * s, 4.2f * s, 0.16f * s, Palette.Charcoal, Surface.Metal, false);
                    m.Box(0f, 4.2f * s, 0f, 0.46f * s, 0.55f * s, 0.46f * s, Palette.WarmGlow, Surface.Lamp);
                    break;
                case PropKind.Bench:
                    m.Box(0f, 0f, 0f, 1.82f * s, 0.48f * s, 0.55f * s, Palette.DarkTimber, Surface.Wood);
                    m.Box(0f, 0.48f * s, 0.24f * s, 1.82f * s, 0.47f * s, 0.1f * s, Palette.ForestDark, Surface.Wood);
                    break;
                case PropKind.Planter:
                    m.Box(0f, 0f, 0f, 1.32f * s, 0.55f * s, 0.53f * s, Palette.ClayRoof, Surface.Stone, false);
                    m.Box(0f, 0.55f * s, 0f, 1.2f * s, 0.34f * s, 0.45f * s, Palette.CanopyBright, Surface.Vegetation);
                    break;
                case PropKind.Bush:
                    m.Prism(0f, 0f, 0f, 0.75f * s, 0.45f * s, 1f * s, 5, Palette.HedgeGreen, Surface.Vegetation);
                    break;
                case PropKind.Car:
                {
                    int car = CarModel(p);
                    float w = Width[car] * s, h = Height[car] * s, l = Length[car] * s;
                    m.Box(0f, 0f, 0f, w * 0.96f, 0.34f * s, l * 0.74f, Palette.Charcoal, Surface.Rubber, false);      // wheels
                    m.Box(0f, 0.34f * s, 0f, w * 0.94f, h * 0.45f, l, Paint[car], Surface.PaintVehicle);
                    float belt = 0.34f * s + h * 0.45f;
                    m.Box(0f, belt, l * 0.04f, w * 0.82f, h - belt - 0.08f * s, l * 0.52f, Palette.GlassDeep, Surface.Plastic, false);
                    m.Box(0f, h - 0.08f * s, l * 0.04f, w * 0.84f, 0.08f * s, l * 0.5f, Paint[car], Surface.PaintVehicle);
                    break;
                }
            }
            m.ResetFrame();
        }
    }
}
