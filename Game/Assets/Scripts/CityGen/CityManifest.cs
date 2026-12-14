using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace TerribleTransit.CityGen
{
    /// <summary>What a designer may change without touching code.</summary>
    public sealed class CityGenerationConfig
    {
        public int Seed = 10001;
        /// <summary>When non-zero, varies building finishes/props/trees without altering roads, blocks, or footprints.</summary>
        public int DetailSeed = 0;
        /// <summary>Share of hinterland parcels filled; below 1 leaves more gaps.</summary>
        public double Density = 1.0;
        /// <summary>Scales tower and slab heights; does not affect the old town.</summary>
        public double HeightScale = 1.0;
        public int MaxStreetTrees = 2600;
        public int MaxParkedCars = 260;

        public CityGenerationConfig Clone() => (CityGenerationConfig)MemberwiseClone();
    }

    /// <summary>
    /// Everything needed to rebuild a city exactly, plus what it came out as. Written as flat JSON so it can be read
    /// without Unity.
    /// </summary>
    public sealed class CityManifest
    {
        public const string GeneratorVersion = "2.0.0";

        public CityGenerationConfig Config = new CityGenerationConfig();
        public string Generator = GeneratorVersion;
        public string MasterplanVersion = Masterplan.Version;
        public string CatalogHash = "";
        public string PlanHash = "";
        public int Roads, Blocks, Buildings, PrefabBuildings, Landmarks, Props;
        /// <summary>Written for readers of the file; a regeneration derives them again from the masterplan.</summary>
        public readonly List<LandUseZone> Zones = new List<LandUseZone>();
        public readonly List<LandmarkInfo> Monuments = new List<LandmarkInfo>();

        public string ToJson()
        {
            var c = CultureInfo.InvariantCulture;
            var b = new StringBuilder("{\n");
            void S(string k, string v) => b.Append("  \"").Append(k).Append("\": \"").Append(v).Append("\",\n");
            void N(string k, double v) => b.Append("  \"").Append(k).Append("\": ").Append(v.ToString("0.###", c)).Append(",\n");
            N("seed", Config.Seed); if (Config.DetailSeed != 0) N("detailSeed", Config.DetailSeed); S("generatorVersion", Generator); S("masterplanVersion", MasterplanVersion);
            S("assetCatalogHash", CatalogHash); S("planHash", PlanHash);
            N("density", Config.Density); N("heightScale", Config.HeightScale);
            N("maxStreetTrees", Config.MaxStreetTrees); N("maxParkedCars", Config.MaxParkedCars);
            N("roads", Roads); N("blocks", Blocks); N("buildings", Buildings); N("prefabBuildings", PrefabBuildings);
            N("landmarks", Landmarks); N("props", Props);
            b.Append("  \"landUseZones\": [");
            for (int i = 0; i < Zones.Count; i++)
                b.Append(i == 0 ? "\n" : ",\n").Append("    { \"zone\": \"").Append(Zones[i].Name).Append("\", \"use\": \"").Append(Zones[i].Kind)
                 .Append("\", \"squareMetres\": ").Append(Math.Round(Poly.Area(Zones[i].Outline)).ToString(c)).Append(" }");
            b.Append("\n  ],\n  \"monuments\": [");
            for (int i = 0; i < Monuments.Count; i++)
                b.Append(i == 0 ? "\n" : ",\n").Append("    { \"landmark\": \"").Append(Monuments[i].Name).Append("\", \"family\": \"").Append(Monuments[i].Family)
                 .Append("\", \"x\": ").Append(Math.Round(Monuments[i].At.X).ToString(c)).Append(", \"z\": ").Append(Math.Round(Monuments[i].At.Z).ToString(c))
                 .Append(", \"major\": ").Append(Monuments[i].Major ? "true" : "false").Append(", \"busStop\": ").Append(Monuments[i].Stop.ToString(c)).Append(" }");
            return b.Append("\n  ]\n}\n").ToString();
        }

        /// <summary>Reads the configuration back. Counts and hashes come back too, for comparison after regenerating.</summary>
        public static CityManifest FromJson(string json)
        {
            var values = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (Match match in Regex.Matches(json, "\"(\\w+)\"\\s*:\\s*(\"([^\"]*)\"|-?[0-9.]+)"))
                values[match.Groups[1].Value] = match.Groups[3].Success ? match.Groups[3].Value : match.Groups[2].Value;
            if (!values.ContainsKey("seed")) throw new FormatException("not a city manifest: no seed");
            double N(string k, double fallback) => values.TryGetValue(k, out var v) ? double.Parse(v, CultureInfo.InvariantCulture) : fallback;
            string S(string k) => values.TryGetValue(k, out var v) ? v : "";
            var d = new CityGenerationConfig();
            return new CityManifest
            {
                Config = new CityGenerationConfig
                {
                    Seed = (int)N("seed", d.Seed), DetailSeed = (int)N("detailSeed", d.DetailSeed), Density = N("density", d.Density), HeightScale = N("heightScale", d.HeightScale),
                    MaxStreetTrees = (int)N("maxStreetTrees", d.MaxStreetTrees), MaxParkedCars = (int)N("maxParkedCars", d.MaxParkedCars)
                },
                Generator = S("generatorVersion"), MasterplanVersion = S("masterplanVersion"),
                CatalogHash = S("assetCatalogHash"), PlanHash = S("planHash"),
                Roads = (int)N("roads", 0), Blocks = (int)N("blocks", 0), Buildings = (int)N("buildings", 0),
                PrefabBuildings = (int)N("prefabBuildings", 0), Landmarks = (int)N("landmarks", 0), Props = (int)N("props", 0)
            };
        }
    }

    /// <summary>One authored street-front prefab: its footprint and where it belongs.</summary>
    public sealed class CatalogEntry
    {
        public string Name;
        public double Width, Depth, Height;
        public DistrictType[] Districts;
        /// <summary>The generated architecture that stands in for it at a distance.</summary>
        public Family Stand;
        public int Wall, RoofColor;
        /// <summary>Where the prefab's pivot sits relative to its footprint centre, in its own local axes.</summary>
        public double PivotX, PivotZ;
    }

    /// <summary>The asset registry version the manifest records: the prefabs the street front may use, in a fixed order.</summary>
    public sealed class AssetCatalog
    {
        public readonly List<CatalogEntry> Entries;

        public AssetCatalog(IEnumerable<CatalogEntry> entries)
        {
            Entries = new List<CatalogEntry>(entries);
            Entries.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));
        }

        public static AssetCatalog Empty => new AssetCatalog(new CatalogEntry[0]);

        /// <summary>One prefab per line: name, width, depth, height, pivot x, pivot z. Lines that are not buildings are skipped.</summary>
        public static AssetCatalog Parse(string text)
        {
            var c = CultureInfo.InvariantCulture;
            var entries = new List<CatalogEntry>();
            foreach (var line in text.Split('\n'))
            {
                var f = line.Trim().Split(' ');
                if (f.Length < 6 || f[0].StartsWith("#")) continue;
                var e = Describe(f[0], double.Parse(f[1], c), double.Parse(f[2], c), double.Parse(f[3], c));
                if (e == null) continue;
                e.PivotX = double.Parse(f[4], c); e.PivotZ = double.Parse(f[5], c);
                entries.Add(e);
            }
            return new AssetCatalog(entries);
        }

        public string Hash
        {
            get
            {
                var text = new StringBuilder();
                foreach (var e in Entries)
                    text.Append(e.Name).Append('|').Append(Math.Round(e.Width, 1).ToString(CultureInfo.InvariantCulture)).Append('|')
                        .Append(Math.Round(e.Depth, 1).ToString(CultureInfo.InvariantCulture)).Append(';');
                return CityRandom.Id(text.ToString()).ToString("x16");
            }
        }

        /// <summary>Which districts an authored prefab belongs to, from its name; null when it is not a building.</summary>
        public static CatalogEntry Describe(string name, double width, double depth, double height)
        {
            DistrictType[] D(params DistrictType[] t) => t;
            const DistrictType H = DistrictType.Historic, C = DistrictType.Commercial, B = DistrictType.Business, R = DistrictType.Residential,
                S = DistrictType.Suburban, I = DistrictType.Industrial, W = DistrictType.Waterfront, O = DistrictType.Outskirts;
            var e = new CatalogEntry { Name = name, Width = width, Depth = depth, Height = height };
            if (name.StartsWith("Ind_")) { e.Districts = D(I); e.Stand = Family.Warehouse; e.Wall = Palette.BrickRed; e.RoofColor = Palette.Charcoal; }
            else if (name.StartsWith("Civic_")) { e.Districts = D(H, C, R); e.Stand = Family.PerimeterBlock; e.Wall = Palette.Limestone; e.RoofColor = Palette.SlateRoof; }
            else if (name.StartsWith("Shop_")) { e.Districts = D(H, C, W); e.Stand = Family.Commercial; e.Wall = Palette.Butter; e.RoofColor = Palette.SlateRoof; }
            else if (name.StartsWith("Town_Commercial")) { e.Districts = D(C, B); e.Stand = Family.Commercial; e.Wall = Palette.Cream; e.RoofColor = Palette.Charcoal; }
            else if (name.StartsWith("Town_Grocery") || name.StartsWith("Town_Cafe") && !name.StartsWith("Town_CafeSet")) { e.Districts = D(H, C, R, S); e.Stand = Family.HistoricHouse; e.Wall = Palette.Peach; e.RoofColor = Palette.ClayRoof; }
            else if (name.StartsWith("Town_House") || name == "Town_Corner") { e.Districts = D(H, R, S, W); e.Stand = Family.HistoricHouse; e.Wall = Palette.Cream; e.RoofColor = Palette.ClayRoof; }
            else if (name == "BM_ShopHouse") { e.Districts = D(H, C); e.Stand = Family.Townhouse; e.Wall = Palette.Butter; e.RoofColor = Palette.ClayRoof; }
            else if (name.StartsWith("Res_Cottage") || name.StartsWith("Res_Bungalow") || name.StartsWith("Res_Villa") || name.StartsWith("Res_SemiDetached") || name.StartsWith("Res_OldTimber"))
            { e.Districts = D(S, O); e.Stand = Family.DetachedHouse; e.Wall = Palette.Cream; e.RoofColor = Palette.ClayRoof; }
            else if (name.StartsWith("Res_AptBlockModern") || name.StartsWith("Res_CornerModern")) { e.Districts = D(R, B); e.Stand = Family.ModernResidential; e.Wall = Palette.Limestone; e.RoofColor = Palette.Charcoal; }
            else if (name.StartsWith("Res_")) { e.Districts = D(H, R, W); e.Stand = Family.Townhouse; e.Wall = Palette.Terracotta; e.RoofColor = Palette.SlateRoof; }
            else return null;
            return e;
        }
    }
}
