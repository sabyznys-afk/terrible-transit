using System;

namespace TerribleTransit.CityGen
{
    /// <summary>
    /// Turns a building spec into geometry. Local frame: x across the front, z into the building, y up from the ground;
    /// the front (street side) is -z. Everything stays inside the footprint apart from balconies, cornices and awnings
    /// (at most 0.9 m), and below <see cref="BuildingSpec.Height"/>.
    /// lod 0 is the middle distance (windows, roofs, balconies, silhouette); lod 1 is the skyline (masses, roof shape
    /// and a few bands).
    /// </summary>
    public static partial class Arch
    {
        public const float MaxOverhang = 0.9f;
        /// <summary>Plinth under every building, so none shows a gap on uneven ground.</summary>
        public const float Plinth = 0.6f;

        public static void Build(MeshData mesh, BuildingSpec spec, int lod)
        {
            mesh.SetFrame(spec.Footprint.Center, spec.Footprint.Yaw);
            float w = (float)spec.Footprint.Width, d = (float)spec.Footprint.Depth;
            var random = new CityRandom(unchecked((int)spec.Variant), CityStream.Detail, spec.Id);
            int vertex = mesh.VertexCount, triangle = mesh.TriangleCount;
            if (!(OldTown(mesh, spec, w, d, lod, ref random) || Modern(mesh, spec, w, d, lod, ref random) || Works(mesh, spec, w, d, lod, ref random)))
                Plain(mesh, spec, w, d);
            if (!spec.Landmark && spec.Family != Family.OfficeTower) DressFlanks(mesh, spec, lod, vertex, triangle);
            mesh.ResetFrame();
        }

        /// <summary>
        /// Windows for any side wall the family builder left blank: corners and junctions show their flanks. Works on the
        /// geometry just built, so a window can only sit on a wall that is there, within the ordinary triangle budget.
        /// </summary>
        static void DressFlanks(MeshData m, BuildingSpec spec, int lod, int firstVertex, int firstTriangle)
        {
            var box = spec.Footprint;
            P2 ax = box.AxisX, az = box.AxisZ;
            int budget = lod == 0 ? 900 : 120;
            float X(int v) => (float)P2.Dot(new P2(m.Positions[v * 3], m.Positions[v * 3 + 2]) - box.Center, ax);
            float Z(int v) => (float)P2.Dot(new P2(m.Positions[v * 3], m.Positions[v * 3 + 2]) - box.Center, az);
            float Y(int v) => m.Positions[v * 3 + 1];

            foreach (int side in new[] { -1, 1 })
            {
                // The largest upright rectangle of wall facing this way.
                float best = 0f, px = 0f, z0 = 0f, z1 = 0f, y0 = 0f, y1 = 0f;
                for (int t = firstTriangle; t < m.TriangleCount; t++)
                {
                    int a = m.Triangles[t * 3], b = m.Triangles[t * 3 + 1], c = m.Triangles[t * 3 + 2];
                    double facing = (m.Normals[a * 3] * ax.X + m.Normals[a * 3 + 2] * ax.Z) * side;
                    int surface = m.Attributes[a * 2 + 1];
                    if (facing < 0.99 || surface == Surface.Lamp) continue;
                    float lowZ = Math.Min(Z(a), Math.Min(Z(b), Z(c))), highZ = Math.Max(Z(a), Math.Max(Z(b), Z(c)));
                    float lowY = Math.Min(Y(a), Math.Min(Y(b), Y(c))), highY = Math.Max(Y(a), Math.Max(Y(b), Y(c)));
                    float wide = highZ - lowZ, tall = highY - lowY, area = wide * tall;
                    if (wide < 4f || tall < 5f || area <= best) continue;
                    // Half of a rectangle, not a gable triangle: the triangle covers half of its bounds.
                    float twice = Math.Abs((Z(b) - Z(a)) * (Y(c) - Y(a)) - (Z(c) - Z(a)) * (Y(b) - Y(a)));
                    if (twice < area * 0.98f) continue;
                    best = area; px = X(a); z0 = lowZ; z1 = highZ; y0 = lowY; y1 = highY;
                }
                if (best <= 0f) continue;

                bool dressed = false;
                for (int v = firstVertex; v < m.VertexCount && !dressed; v++)
                    dressed = m.Attributes[v * 2 + 1] == Surface.Lamp && (X(v) - px) * side > -0.01f && (X(v) - px) * side < 0.4f
                        && Z(v) > z0 && Z(v) < z1 && Y(v) > y0 && Y(v) < y1;
                if (dressed) continue;

                float floor = (float)spec.FloorHeight, from = Math.Max(y0, floor * 0.9f);
                int rows = (int)((y1 - from - 0.3f) / floor);
                int columns = lod == 0 ? Math.Max(1, Math.Min(3, (int)((z1 - z0) / 3.2f))) : 1;
                float pitch = (z1 - z0) / columns, width = lod == 0 ? Math.Min(1.2f, pitch * 0.45f) : (z1 - z0) * 0.5f;
                var face = MeshData.Wall(side > 0 ? 1 : 3, px - side * 1f, (z0 + z1) * 0.5f, 2f, z1 - z0);
                for (int r = 0; r < rows; r++)
                    for (int k = 0; k < columns && m.TriangleCount - firstTriangle + 2 <= budget; k++)
                    {
                        float u = pitch * (k + 0.5f), v0 = from + r * floor + floor * 0.25f;
                        m.Panel(face, u - width * 0.5f, v0, u + width * 0.5f, Math.Min(y1 - 0.15f, v0 + floor * 0.5f), Palette.GlassSky, Surface.Lamp);
                    }
            }
        }

        /// <summary>Fallback for a family with no builder. A test fails if any family reaches it.</summary>
        static void Plain(MeshData mesh, BuildingSpec spec, float w, float d) =>
            mesh.Box(0f, 0f, 0f, w, (float)spec.Height, d, spec.Wall, Surface.PaintArch);

        public static bool Handles(Family family)
        {
            var spec = new BuildingSpec
            {
                Family = family, Footprint = new OBB(new P2(0, 0), 20, 14, 0), Floors = 4, FloorHeight = 3.2, Height = 30,
                Roof = RoofType.Gable, Wall = Palette.Cream, RoofColor = Palette.ClayRoof, Trim = Palette.Ashlar, Variant = 1, Id = 1
            };
            var mesh = new MeshData();
            var random = new CityRandom(1, CityStream.Detail, 1);
            return OldTown(mesh, spec, 20f, 14f, 1, ref random) || Modern(mesh, spec, 20f, 14f, 1, ref random) || Works(mesh, spec, 20f, 14f, 1, ref random);
        }
    }
}
