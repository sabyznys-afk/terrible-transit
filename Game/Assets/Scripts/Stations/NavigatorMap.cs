using System;
using System.Collections.Generic;
using TerribleTransit.Contracts;

namespace TerribleTransit.Stations
{
    /// <summary>One point of the route on the navigator's map: route distance in metres and a flat map position (X, Z).</summary>
    public struct MapNode { public string Key; public float DistanceM, X, Z; }

    /// <summary>Where the bus sits on the map: the segment it is on (node Segment to Segment+1), how far along it (T 0..1), map position, and the next node ahead.</summary>
    public struct MapPosition { public int Segment, NextNode; public float T, X, Z, DistanceToNextM; public bool PastEnd; }

    /// <summary>
    /// C11 Navigator map model: the route as an ordered list of nodes plus the bus projected onto it by route distance.
    /// Pure C#; the HUD only draws it. Invalid nodes (null key, NaN/Infinity) are skipped. Deterministic: same nodes, same answers.
    /// </summary>
    public sealed class NavigatorMap
    {
        readonly List<MapNode> _nodes = new List<MapNode>();
        public IReadOnlyList<MapNode> Nodes => _nodes;
        public float LengthM => _nodes.Count == 0 ? 0f : _nodes[_nodes.Count - 1].DistanceM - _nodes[0].DistanceM;

        static bool Finite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);

        public Result SetNodes(IEnumerable<MapNode> nodes)
        {
            _nodes.Clear();
            if (nodes == null) return Result.Fail(ErrorCode.InvalidArgument, "nodes");
            foreach (var n in nodes) if (n.Key != null && Finite(n.DistanceM) && Finite(n.X) && Finite(n.Z)) _nodes.Add(n);
            // stable sort by distance (ties keep input order)
            var idx = new List<KeyValuePair<int, MapNode>>(); for (int i = 0; i < _nodes.Count; i++) idx.Add(new KeyValuePair<int, MapNode>(i, _nodes[i]));
            idx.Sort((a, b) => { int c = a.Value.DistanceM.CompareTo(b.Value.DistanceM); return c != 0 ? c : a.Key.CompareTo(b.Key); });
            _nodes.Clear(); foreach (var p in idx) _nodes.Add(p.Value);
            return _nodes.Count > 0 ? Result.Ok : Result.Fail(ErrorCode.InvalidArgument, "no valid nodes");
        }

        /// <summary>A straight-line map: one node per route distance, laid out along X. Keys are the indices.</summary>
        public static NavigatorMap FromDistances(IReadOnlyList<float> distances)
        {
            var m = new NavigatorMap(); var list = new List<MapNode>();
            if (distances != null) for (int i = 0; i < distances.Count; i++) list.Add(new MapNode { Key = i.ToString(), DistanceM = distances[i], X = distances[i], Z = 0f });
            m.SetNodes(list); return m;
        }

        /// <summary>Projects the bus (route distance in metres) onto the map. Before the first node it sits on the first node; past the last it sits on the last with PastEnd set. No nodes: Segment and NextNode are -1.</summary>
        public MapPosition Project(float busDistanceM)
        {
            var p = new MapPosition { Segment = -1, NextNode = -1 };
            if (_nodes.Count == 0) return p;
            if (!Finite(busDistanceM)) busDistanceM = _nodes[0].DistanceM;
            var first = _nodes[0]; var last = _nodes[_nodes.Count - 1];
            if (busDistanceM <= first.DistanceM)
            {
                p.Segment = 0; p.T = 0f; p.X = first.X; p.Z = first.Z; p.NextNode = 0; p.DistanceToNextM = first.DistanceM - busDistanceM; return p;
            }
            if (busDistanceM >= last.DistanceM)
            {
                p.Segment = Math.Max(0, _nodes.Count - 2); p.T = 1f; p.X = last.X; p.Z = last.Z; p.PastEnd = busDistanceM > last.DistanceM;
                p.NextNode = p.PastEnd ? -1 : _nodes.Count - 1; p.DistanceToNextM = 0f; return p;
            }
            for (int i = 0; i < _nodes.Count - 1; i++)
            {
                var a = _nodes[i]; var b = _nodes[i + 1];
                if (busDistanceM < b.DistanceM)
                {
                    float span = b.DistanceM - a.DistanceM; float t = span > 0f ? (busDistanceM - a.DistanceM) / span : 1f;
                    p.Segment = i; p.T = Num.Clamp01(t); p.X = a.X + (b.X - a.X) * p.T; p.Z = a.Z + (b.Z - a.Z) * p.T;
                    p.NextNode = i + 1; p.DistanceToNextM = b.DistanceM - busDistanceM; return p;
                }
            }
            return p;
        }
    }
}
