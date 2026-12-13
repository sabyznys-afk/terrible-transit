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
            if (!(OldTown(mesh, spec, w, d, lod, ref random) || Modern(mesh, spec, w, d, lod, ref random) || Works(mesh, spec, w, d, lod, ref random)))
                Plain(mesh, spec, w, d);
            mesh.ResetFrame();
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
