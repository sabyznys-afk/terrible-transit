using System;
using System.Collections.Generic;

namespace TerribleTransit.CityGen
{
    /// <summary>
    /// What tells one named district of the masterplan from another of the same <see cref="DistrictType"/>: how its
    /// streets are cut, what stands on them, what lines them, how they are lit and how many people want the bus there.
    /// Families and floor limits stay inside the district type's, except where <see cref="Extra"/> says otherwise.
    /// </summary>
    public sealed class DistrictIdentity
    {
        /// <summary>The masterplan district this belongs to.</summary>
        public string District;
        /// <summary>A few words for maps, reports and tools.</summary>
        public string Label;
        public DistrictRule Rule;
        /// <summary>Families allowed here although the district type does not have them.</summary>
        public Family[] Extra = new Family[0];
        /// <summary>Relative demand for the bus, 1 = an ordinary residential street. An assumed figure, not measured.</summary>
        public double PassengerDensity = 1;
        /// <summary>Metres between lamps on the district's own streets; 0 leaves them dark.</summary>
        public double LampSpacing;
        /// <summary>Lighting hint for whoever draws the night: 0 cold white, 1 warm amber.</summary>
        public double LampWarmth = 0.5;
        /// <summary>What lines the district's streets opposite the lamps, and how far apart; 0 is nothing.</summary>
        public PropKind Planting = PropKind.TreeSmall;
        public double PlantSpacing;

        static DistrictRule Vary(DistrictType type, Action<DistrictRule> change)
        {
            var rule = DistrictRule.For(type).Copy();
            change(rule);
            return rule;
        }

        static DistrictIdentity Make(string district, string label, DistrictType type, double people, double lamps, double warmth,
            PropKind planting, double plants, Action<DistrictRule> change = null, params Family[] extra) => new DistrictIdentity
        {
            District = district, Label = label, PassengerDensity = people, LampSpacing = lamps, LampWarmth = warmth,
            Planting = planting, PlantSpacing = plants, Extra = extra,
            Rule = change == null ? DistrictRule.For(type) : Vary(type, change)
        };

        static readonly int[] TerraceBrick = { Palette.BrickRed, Palette.BrickRed, Palette.BrickBrown, Palette.Terracotta, Palette.Ochre };
        static readonly int[] PanelWalls = { Palette.TowerConcrete, Palette.Peach, Palette.Sage, Palette.Cream, Palette.DustyBlue };
        static readonly int[] PaleRender = { Palette.Cream, Palette.Butter, Palette.Limestone, Palette.Peach, Palette.Sage };
        static readonly int[] EstateRender = { Palette.Cream, Palette.DustyBlue, Palette.Sage, Palette.Limestone, Palette.Ochre };
        static readonly int[] StationStone = { Palette.BrickBrown, Palette.Ashlar, Palette.Limestone, Palette.Ochre, Palette.BrickRed };
        static readonly int[] CottageWalls = { Palette.Cream, Palette.Butter, Palette.Limestone, Palette.Peach, Palette.BrickRed, Palette.Sage };

        // Built on first use: the district rules it copies must exist first.
        static Dictionary<string, DistrictIdentity> _all;

        public static IReadOnlyDictionary<string, DistrictIdentity> All => _all ?? (_all = Create());

        static Dictionary<string, DistrictIdentity> Create()
        {
            var list = new[]
            {
                Make("Old Town", "old town: narrow lanes, warm lamps", DistrictType.Historic, 1.2, 34, 0.95, PropKind.Planter, 46),
                Make("High Street", "shopping street and bus terminal", DistrictType.Commercial, 1.5, 30, 0.6, PropKind.Planter, 38),
                Make("Exchange District", "offices and towers", DistrictType.Business, 1.3, 32, 0.2, PropKind.TreeSmall, 36),
                Make("Saltmarket Terraces", "brick terraces on a tight grid", DistrictType.Residential, 1.0, 40, 0.85, PropKind.Bush, 30, r =>
                {
                    r.MaxBlockArea = 3800; r.MinBlockSide = 34; r.StreetWidth = 7.5; r.AngleJitter = 0;
                    r.Weights = new[] { 0.1, 0.05, 0.85 }; r.MinFloors = 4; r.MaxFloors = 4;
                    r.MinWidth = 7; r.MaxWidth = 10; r.MinDepth = 9; r.MaxDepth = 11; r.Setback = 1.6; r.MaxGap = 0.2;
                    r.ParkShare = 0.04; r.Walls = TerraceBrick;
                    r.Roofs = new[] { Palette.ClayRoof, Palette.SlateRoof, Palette.DarkTimber };
                    r.RoofTypes = new[] { RoofType.Gable };
                }),
                Make("Station East", "dense station quarter", DistrictType.Residential, 1.3, 34, 0.4, PropKind.TreeSmall, 60, r =>
                {
                    r.Weights = new[] { 0.75, 0.25, 0.0 }; r.MinFloors = 5; r.ParkShare = 0.03; r.Walls = StationStone;
                }),
                Make("Northern Quarter", "old apartment blocks under mansard roofs", DistrictType.Residential, 1.1, 38, 0.8, PropKind.TreeRound, 26, r =>
                {
                    r.Weights = new[] { 0.65, 0.0, 0.35 }; r.MinFloors = 4; r.MaxFloors = 5; r.MaxGap = 0.3;
                    r.Walls = PaleRender; r.RoofTypes = new[] { RoofType.Mansard, RoofType.Mansard, RoofType.Hip };
                }),
                Make("Lindfield Estate", "panel-block estate in open green", DistrictType.Residential, 1.4, 48, 0.15, PropKind.TreeTall, 24, r =>
                {
                    r.MaxBlockArea = 9000; r.MinBlockSide = 58; r.StreetWidth = 10; r.AngleJitter = 0;
                    r.Families = new[] { Family.PostWarSlab, Family.ModernResidential }; r.Weights = new[] { 0.72, 0.28 };
                    r.Setback = 6; r.MinGap = 7; r.MaxGap = 16; r.ParkShare = 0.2; r.Walls = PanelWalls;
                    r.Roofs = new[] { Palette.Charcoal, Palette.SlateRoof }; r.RoofTypes = new[] { RoofType.Flat };
                }, Family.PostWarSlab),
                Make("Eastgate Estate", "newer flats set back from the road", DistrictType.Residential, 1.0, 36, 0.25, PropKind.TreeSmall, 22, r =>
                {
                    r.Weights = new[] { 0.15, 0.85, 0.0 }; r.Setback = 4.5; r.MinGap = 3; r.MaxGap = 7; r.Walls = EstateRender;
                    r.RoofTypes = new[] { RoofType.Flat, RoofType.Flat, RoofType.Hip };
                }),
                Make("Meadow Hills", "garden suburb", DistrictType.Suburban, 0.5, 70, 0.8, PropKind.TreeRound, 30),
                Make("Depot Quarter", "works and the bus depot", DistrictType.Industrial, 0.4, 55, 0.7, PropKind.TreeSmall, 0),
                Make("Freight Yards", "freight and logistics", DistrictType.Industrial, 0.3, 60, 0.7, PropKind.TreeSmall, 0),
                Make("East Sidings", "sidings and sheds", DistrictType.Industrial, 0.35, 55, 0.7, PropKind.TreeSmall, 0),
                Village("West Fringe South", "Dolní Ves: farms and cottages"),
                Village("West Fringe North", "Horní Ves: farms and cottages"),
            };
            var all = new Dictionary<string, DistrictIdentity>(StringComparer.Ordinal);
            foreach (var id in list) all.Add(id.District, id);
            return all;
        }

        /// <summary>Countryside: single cottages with room between them, poplar-lined lanes and next to no lamps.</summary>
        static DistrictIdentity Village(string district, string label) =>
            Make(district, label, DistrictType.Outskirts, 0.25, 0, 0.9, PropKind.TreeTall, 17, r =>
            {
                r.StreetWidth = 8;
                r.Weights = new[] { 0.0, 0.88, 0.12 };
                r.MinFloors = 2; r.MaxFloors = 2; r.MinWidth = 8; r.MaxWidth = 11; r.MinDepth = 8; r.MaxDepth = 10;
                r.Setback = 4; r.MinGap = 3; r.MaxGap = 10; r.ParkShare = 0.12; r.Walls = CottageWalls;
                r.Roofs = new[] { Palette.ClayRoof, Palette.Terracotta, Palette.DarkTimber, Palette.SlateRoof };
                r.RoofTypes = new[] { RoofType.Gable, RoofType.Gable, RoofType.Hip };
            });

        /// <summary>The identity of the masterplan district at a place, or null where it has none.</summary>
        public static DistrictIdentity At(Masterplan plan, P2 at) =>
            All.TryGetValue(plan.DistrictAt(at).Name, out var id) ? id : null;

        /// <summary>
        /// The rule that builds at a place of the given type: the named district's own, unless something overrides the
        /// district's type there (the river banks do), in which case the type's.
        /// </summary>
        public static DistrictRule RuleFor(Masterplan plan, P2 at, DistrictType type)
        {
            var district = plan.DistrictAt(at);
            return district.Type == type && All.TryGetValue(district.Name, out var id) ? id.Rule : DistrictRule.For(type);
        }

        /// <summary>Whether the named district at a place allows a family its type does not have.</summary>
        public static bool AllowsExtra(Masterplan plan, P2 at, Family family)
        {
            var id = At(plan, at);
            return id != null && Array.IndexOf(id.Extra, family) >= 0;
        }

        /// <summary>Relative demand for the bus at a place, for stop and crowd planning.</summary>
        public static double PassengerDensityAt(Masterplan plan, P2 at) => At(plan, at)?.PassengerDensity ?? 1;
    }
}
