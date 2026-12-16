using System;
using System.Collections.Generic;

namespace TerribleTransit.Routes
{
    /// <summary>One placed thing in a chunk. T = fraction along the chunk centerline [0,1]; Lateral = metres right (+) of the centerline.</summary>
    public sealed class Spawn
    {
        public string Kind;             // stop | pedestrian | obstacle | prop | hazard (anything else is reported by SpawnValidator)
        public float T, Lateral, Radius;
        public string Asset;            // optional asset id, checked against ISpawnAssetRegistry
        public string Class;            // optional exclusion class; spawns of the same class may not overlap. Default: Kind
        public bool HasBlocking, BlockingFlag;
        public bool Bypass;             // author promise that the bus can drive around this blocking spawn (verified by the navigation sweep)

        public string ExclusionClass => string.IsNullOrEmpty(Class) ? Kind : Class;
        /// <summary>Blocks movement. Default: obstacles block, everything else does not. Override with blocking: true/false.</summary>
        public bool IsBlocking => HasBlocking ? BlockingFlag : Kind == SpawnKinds.Obstacle;
    }

    public static class SpawnKinds
    {
        public const string Stop = "stop", Pedestrian = "pedestrian", Obstacle = "obstacle", Prop = "prop", Hazard = "hazard";
        public static readonly string[] All = { Stop, Pedestrian, Obstacle, Prop, Hazard };
        public static bool IsKnown(string k) => Array.IndexOf(All, k) >= 0;
    }

    /// <summary>K02 dressing hook: a named slot where the environment-dressing pass may place set dressing (no gameplay effect).</summary>
    public struct DressingHook { public float T, Lateral; public string Hook; public DressingHook(float t, float lateral, string hook) { T = t; Lateral = lateral; Hook = hook; } }

    public static class DressingHooks
    {
        public const string Shopfront = "shopfront", StreetLights = "street_lights", Billboard = "billboard", Greenery = "greenery", Fence = "fence", Harbour = "harbour", Cliff = "cliff";
        public static readonly string[] All = { Shopfront, StreetLights, Billboard, Greenery, Fence, Harbour, Cliff };
        public static bool IsKnown(string h) => Array.IndexOf(All, h) >= 0;
    }

    public struct CollisionSpan { public float Start, End; public CollisionSpan(float s, float e) { Start = s; End = e; } }

    /// <summary>Spawn table + layout metadata of one chunk (file: *.spawns.yml, see CHUNK_FORMAT.md). No UnityEngine.</summary>
    public sealed class SpawnTable
    {
        public const float DefaultHalfWidth = 8f, DefaultRoadHalfWidth = 4f, DefaultLaneHalfWidth = 1.75f;
        public string ChunkId;
        public float HalfWidth = DefaultHalfWidth;          // playable half-width: spawns beyond this lateral offset are out of bounds
        public float RoadHalfWidth = DefaultRoadHalfWidth;  // drivable surface; [RoadHalfWidth, HalfWidth] on both sides is sidewalk
        public float LaneCenter, LaneHalfWidth = DefaultLaneHalfWidth;   // the lane the bus must pass through
        public List<CollisionSpan> Collision = new List<CollisionSpan>();   // declared collision coverage, metres along the chunk
        public List<Spawn> Spawns = new List<Spawn>();
        public List<DressingHook> Dressing = new List<DressingHook>();   // K02: optional dressing slots (key "dressing: [t, lateral, hook]")
    }

    /// <summary>Known asset ids per spawn kind. The real registry (asset pipeline) is not built yet; implement this interface when it exists.</summary>
    public interface ISpawnAssetRegistry { bool IsKnown(string kind, string assetId); }

    public sealed class SpawnAssetRegistry : ISpawnAssetRegistry
    {
        readonly HashSet<string> _ids = new HashSet<string>();
        public SpawnAssetRegistry Add(string kind, string assetId) { _ids.Add(kind + "/" + assetId); return this; }
        public bool IsKnown(string kind, string assetId) => kind != null && assetId != null && _ids.Contains(kind + "/" + assetId);

        /// <summary>Placeholder ids used by the authored K04 tables until the real asset registry exists.</summary>
        public static SpawnAssetRegistry Placeholder()
        {
            var r = new SpawnAssetRegistry();
            r.Add("stop", "stop_shelter").Add("stop", "stop_pole").Add("stop", "stop_dock");
            r.Add("pedestrian", "ped_commuter").Add("pedestrian", "ped_tourist").Add("pedestrian", "ped_dockworker");
            r.Add("obstacle", "car_parked").Add("obstacle", "van_parked").Add("obstacle", "crate_stack").Add("obstacle", "rock_slide");
            r.Add("prop", "lamp_post").Add("prop", "bin").Add("prop", "bollard").Add("prop", "tree_roadside");
            r.Add("hazard", "pothole").Add("hazard", "puddle").Add("hazard", "oil_slick");
            return r;
        }
    }
}
