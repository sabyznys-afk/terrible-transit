using System.Collections.Generic;

namespace TerribleTransit.CityGen
{
    public enum DistrictType
    {
        Historic, Commercial, Business, Residential, Suburban, Industrial, Waterfront, Outskirts
    }

    /// <summary>Architectural families. The mesh for each is built by <see cref="Arch"/>.</summary>
    public enum Family
    {
        // historic and civic core
        HistoricHouse, Townhouse, ArtNouveau, PerimeterBlock,
        // modern housing and commerce
        PostWarSlab, ModernResidential, Commercial, OfficeBlock, OfficeTower,
        // working city
        Warehouse, Factory, FreightShed,
        // outer city
        DetachedHouse, SemiDetached,
        // landmarks
        Cathedral, TownHall, ClockTower, RailwayStation, OperaHouse, DepartmentStore, ParishChurch,
        TowerNeedle, TowerCrown, TowerTwin, GrainSilo, PortCrane, ChimneyStack,
        // monuments (ArchMonuments.cs)
        MarketHall, Museum, Library, Stadium, University, Conservatory, WaterTower, Fountain, ExhibitionCentre,
    }

    public enum RoofType { Gable, Hip, Mansard, Flat, Sawtooth, Shed, Dome, Vault }

    /// <summary>One building: everything its mesh or its prefab placement needs.</summary>
    public sealed class BuildingSpec
    {
        public ulong Id;
        public Family Family;
        public DistrictType District;
        public OBB Footprint;
        public int Floors;
        public double FloorHeight;
        public RoofType Roof;
        /// <summary>Palette indices, see <see cref="Palette"/>.</summary>
        public int Wall, RoofColor, Trim;
        /// <summary>Drives small choices inside the mesh builder (balcony rhythm, bay layout, chimneys).</summary>
        public ulong Variant;
        /// <summary>Set for street-front buildings that use an authored prefab; null for generated architecture.</summary>
        public string Prefab;
        /// <summary>Total height in metres including the roof.</summary>
        public double Height;
        public bool Landmark;
        public double WallHeight => Floors * FloorHeight;
    }

    public enum RoadClass { Route, Arterial, Secondary, Local, Path }

    public sealed class Road
    {
        public RoadClass Class;
        public List<P2> Points;
        public double Width;
        public string Name;
    }

    public enum BlockUse { Buildings, Park, Square, Yard }

    public sealed class Block
    {
        public DistrictType District;
        public BlockUse Use;
        public List<P2> Outline;
    }

    public sealed class District
    {
        public string Name;
        public DistrictType Type;
        public double X0, Z0, X1, Z1;
        public bool Contains(P2 p) => p.X >= X0 && p.X < X1 && p.Z >= Z0 && p.Z < Z1;
    }

    public enum PropKind { TreeRound, TreeTall, TreeSmall, Lamp, Bench, Planter, Car, Bush, ForestTree }

    public readonly struct Prop
    {
        public readonly PropKind Kind; public readonly P2 At; public readonly double Yaw, Scale;
        public Prop(PropKind kind, P2 at, double yaw, double scale) { Kind = kind; At = at; Yaw = yaw; Scale = scale; }
    }

    /// <summary>The finished city: data only. Unity turns it into meshes and prefabs, tests read it directly.</summary>
    public sealed class CityPlan
    {
        public CityManifest Manifest;
        public Masterplan Masterplan;
        public Path2 Route;
        public readonly List<Road> Roads = new List<Road>();
        public readonly List<Block> Blocks = new List<Block>();
        public readonly List<BuildingSpec> Buildings = new List<BuildingSpec>();
        public readonly List<Prop> Props = new List<Prop>();
        /// <summary>The masterplan's zones, trimmed clear of the route.</summary>
        public readonly List<LandUseZone> Zones = new List<LandUseZone>();
        public readonly List<LandmarkInfo> Landmarks = new List<LandmarkInfo>();
    }

    /// <summary>
    /// Indices into the shared 32-swatch city palette (muted European tones; the bus's teal and amber are not in it).
    /// The order matches MegacityGeography's palette texture.
    /// </summary>
    public static class Palette
    {
        public const int Cream = 0, Butter = 1, Terracotta = 2, Ochre = 3, Sage = 4, DustyBlue = 5, Limestone = 6, Peach = 7,
            BrickRed = 8, BrickBrown = 9, Ashlar = 10, DarkStone = 11, SlateRoof = 12, Charcoal = 13, CopperPatina = 14,
            Asphalt = 15, Paving = 16, Meadow = 17, HillGrass = 18, ForestDark = 19, CanopyBright = 20, HedgeGreen = 21,
            Bark = 22, Steel = 23, GlassSky = 24, GlassDeep = 25, TowerStone = 26, TowerConcrete = 27, ClayRoof = 28,
            Bronze = 29, WarmGlow = 30, DarkTimber = 31;
    }

    /// <summary>Surface families read by the TerribleTransit/Toybox shader from the second UV.</summary>
    public static class Surface
    {
        public const int Matte = 0, PaintVehicle = 1, PaintArch = 2, Plastic = 3, Rubber = 4, Metal = 5, Fabric = 6,
            Wood = 7, Brick = 8, Stone = 9, Concrete = 10, Asphalt = 11, Vegetation = 12, Skin = 13, Hair = 14, Lamp = 15;
    }
}
