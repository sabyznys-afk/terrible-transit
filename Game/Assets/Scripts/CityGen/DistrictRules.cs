using System;

namespace TerribleTransit.CityGen
{
    /// <summary>How a district type builds (Documentation/MEGACITY_ARCHITECTURAL_GUIDELINES.md).</summary>
    public sealed class DistrictRule
    {
        public double MaxBlockArea, MinBlockSide, StreetWidth, AngleJitter;
        public Family[] Families; public double[] Weights;
        public int MinFloors, MaxFloors; public double FloorHeight;
        public double MinWidth, MaxWidth, MinDepth, MaxDepth, Setback, MinGap, MaxGap;
        public double ParkShare;
        public int[] Walls, Roofs; public RoofType[] RoofTypes;

        public static DistrictRule For(DistrictType type) => Rules[(int)type];

        /// <summary>A copy a named district may change (<see cref="DistrictIdentity"/>); replace its arrays, never edit them.</summary>
        public DistrictRule Copy() => (DistrictRule)MemberwiseClone();

        public Family PickFamily(ref CityRandom random)
        {
            double total = 0; foreach (var w in Weights) total += w;
            double at = random.Value() * total;
            for (int i = 0; i < Families.Length; i++) { at -= Weights[i]; if (at <= 0) return Families[i]; }
            return Families[Families.Length - 1];
        }

        /// <summary>Floor limits of a family where they differ from its district's.</summary>
        public void Floors(Family family, out int min, out int max)
        {
            switch (family)
            {
                case Family.OfficeTower: min = 18; max = 34; return;
                case Family.PostWarSlab: min = 8; max = 13; return;
                case Family.DetachedHouse: case Family.SemiDetached: min = 2; max = 2; return;
                case Family.Warehouse: min = 1; max = 2; return;
                case Family.Factory: min = 2; max = 3; return;
                case Family.FreightShed: min = 1; max = 1; return;
                default: min = MinFloors; max = MaxFloors; return;
            }
        }

        public double FloorHeightOf(Family family)
        {
            switch (family)
            {
                case Family.Warehouse: return 5.0;
                case Family.Factory: return 4.4;
                case Family.FreightShed: return 6.0;
                case Family.OfficeTower: case Family.OfficeBlock: return 3.6;
                default: return FloorHeight;
            }
        }

        static readonly int[] Warm = { Palette.Cream, Palette.Butter, Palette.Terracotta, Palette.Ochre, Palette.Sage, Palette.Peach, Palette.Limestone, Palette.BrickRed, Palette.DustyBlue };
        static readonly int[] OldRoofs = { Palette.ClayRoof, Palette.ClayRoof, Palette.SlateRoof, Palette.DarkTimber, Palette.Terracotta };
        static readonly int[] CityRoofs = { Palette.SlateRoof, Palette.Charcoal, Palette.CopperPatina };
        static readonly RoofType[] OldRoofTypes = { RoofType.Gable, RoofType.Gable, RoofType.Hip, RoofType.Mansard };

        static readonly DistrictRule[] Rules =
        {
            // Historic
            new DistrictRule
            {
                MaxBlockArea = 3600, MinBlockSide = 34, StreetWidth = 7, AngleJitter = 16,
                Families = new[] { Family.HistoricHouse, Family.Townhouse, Family.ArtNouveau }, Weights = new[] { 0.55, 0.3, 0.15 },
                MinFloors = 3, MaxFloors = 5, FloorHeight = 3.2,
                MinWidth = 7, MaxWidth = 13, MinDepth = 9, MaxDepth = 13, Setback = 1.6, MinGap = 0, MaxGap = 0.4,
                ParkShare = 0.05, Walls = Warm, Roofs = OldRoofs, RoofTypes = OldRoofTypes
            },
            // Commercial
            new DistrictRule
            {
                MaxBlockArea = 6500, MinBlockSide = 46, StreetWidth = 9, AngleJitter = 4,
                Families = new[] { Family.Commercial, Family.ArtNouveau, Family.PerimeterBlock }, Weights = new[] { 0.5, 0.2, 0.3 },
                MinFloors = 4, MaxFloors = 7, FloorHeight = 3.4,
                MinWidth = 11, MaxWidth = 22, MinDepth = 11, MaxDepth = 15, Setback = 1.8, MinGap = 0, MaxGap = 0.3,
                ParkShare = 0.06,
                Walls = new[] { Palette.Limestone, Palette.Cream, Palette.Butter, Palette.TowerStone, Palette.Ashlar },
                Roofs = CityRoofs, RoofTypes = new[] { RoofType.Mansard, RoofType.Flat, RoofType.Hip }
            },
            // Business
            new DistrictRule
            {
                MaxBlockArea = 9000, MinBlockSide = 56, StreetWidth = 12, AngleJitter = 0,
                Families = new[] { Family.OfficeBlock, Family.Commercial }, Weights = new[] { 0.7, 0.3 },
                MinFloors = 6, MaxFloors = 11, FloorHeight = 3.5,
                MinWidth = 16, MaxWidth = 30, MinDepth = 13, MaxDepth = 18, Setback = 3, MinGap = 1, MaxGap = 6,
                ParkShare = 0.08,
                Walls = new[] { Palette.TowerStone, Palette.Limestone, Palette.DustyBlue, Palette.GlassSky, Palette.GlassDeep, Palette.GlassDeep, Palette.BrickRed, Palette.BrickBrown },
                Roofs = CityRoofs, RoofTypes = new[] { RoofType.Flat }
            },
            // Residential
            new DistrictRule
            {
                MaxBlockArea = 6200, MinBlockSide = 48, StreetWidth = 9, AngleJitter = 5,
                Families = new[] { Family.PerimeterBlock, Family.ModernResidential, Family.Townhouse }, Weights = new[] { 0.55, 0.3, 0.15 },
                MinFloors = 4, MaxFloors = 7, FloorHeight = 3.0,
                MinWidth = 12, MaxWidth = 24, MinDepth = 10, MaxDepth = 13, Setback = 2.5, MinGap = 0, MaxGap = 1,
                ParkShare = 0.1,
                Walls = new[] { Palette.BrickRed, Palette.Peach, Palette.Sage, Palette.Terracotta, Palette.Ochre, Palette.DustyBlue, Palette.Cream },
                Roofs = new[] { Palette.ClayRoof, Palette.ClayRoof, Palette.SlateRoof, Palette.DarkTimber },
                RoofTypes = new[] { RoofType.Mansard, RoofType.Hip, RoofType.Gable, RoofType.Hip }
            },
            // Suburban
            new DistrictRule
            {
                MaxBlockArea = 6800, MinBlockSide = 46, StreetWidth = 8, AngleJitter = 9,
                Families = new[] { Family.DetachedHouse, Family.SemiDetached, Family.ModernResidential }, Weights = new[] { 0.62, 0.34, 0.04 },
                MinFloors = 2, MaxFloors = 3, FloorHeight = 2.9,
                MinWidth = 8, MaxWidth = 13, MinDepth = 7.5, MaxDepth = 10, Setback = 5, MinGap = 3.5, MaxGap = 8,
                ParkShare = 0.1,
                Walls = new[] { Palette.Cream, Palette.Butter, Palette.Sage, Palette.Peach, Palette.DustyBlue, Palette.BrickRed, Palette.Limestone },
                Roofs = new[] { Palette.ClayRoof, Palette.Terracotta, Palette.SlateRoof, Palette.DarkTimber, Palette.Charcoal, Palette.BrickBrown }, RoofTypes = new[] { RoofType.Gable, RoofType.Hip }
            },
            // Industrial
            new DistrictRule
            {
                MaxBlockArea = 12000, MinBlockSide = 62, StreetWidth = 12, AngleJitter = 0,
                Families = new[] { Family.Warehouse, Family.Factory, Family.FreightShed }, Weights = new[] { 0.5, 0.3, 0.2 },
                MinFloors = 1, MaxFloors = 3, FloorHeight = 4.6,
                MinWidth = 20, MaxWidth = 40, MinDepth = 16, MaxDepth = 28, Setback = 5, MinGap = 6, MaxGap = 14,
                ParkShare = 0.02,
                Walls = new[] { Palette.BrickRed, Palette.BrickBrown, Palette.TowerConcrete, Palette.Ashlar, Palette.Ochre, Palette.DustyBlue },
                Roofs = new[] { Palette.Charcoal, Palette.SlateRoof, Palette.Bronze },
                RoofTypes = new[] { RoofType.Sawtooth, RoofType.Shed, RoofType.Flat, RoofType.Vault }
            },
            // Waterfront
            new DistrictRule
            {
                MaxBlockArea = 4200, MinBlockSide = 36, StreetWidth = 8, AngleJitter = 4,
                Families = new[] { Family.Townhouse, Family.ArtNouveau, Family.ModernResidential }, Weights = new[] { 0.45, 0.3, 0.25 },
                MinFloors = 4, MaxFloors = 6, FloorHeight = 3.2,
                MinWidth = 9, MaxWidth = 17, MinDepth = 10, MaxDepth = 13, Setback = 2, MinGap = 0, MaxGap = 0.5,
                ParkShare = 0.12, Walls = Warm, Roofs = OldRoofs, RoofTypes = OldRoofTypes
            },
            // Outskirts
            new DistrictRule
            {
                MaxBlockArea = 11000, MinBlockSide = 58, StreetWidth = 9, AngleJitter = 8,
                Families = new[] { Family.PostWarSlab, Family.DetachedHouse, Family.Warehouse }, Weights = new[] { 0.34, 0.46, 0.2 },
                MinFloors = 2, MaxFloors = 6, FloorHeight = 3.0,
                MinWidth = 10, MaxWidth = 30, MinDepth = 9, MaxDepth = 14, Setback = 6, MinGap = 8, MaxGap = 20,
                ParkShare = 0.18,
                Walls = new[] { Palette.Cream, Palette.TowerConcrete, Palette.Peach, Palette.Sage, Palette.Limestone },
                Roofs = new[] { Palette.SlateRoof, Palette.Charcoal, Palette.ClayRoof }, RoofTypes = new[] { RoofType.Hip, RoofType.Flat, RoofType.Gable }
            },
        };
    }
}
