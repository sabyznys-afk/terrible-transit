using System;
using System.Collections.Generic;
using TerribleTransit.CityGen;
using TerribleTransit.Traffic;

namespace TerribleTransit.Game
{
    /// <summary>The city's streets (<see cref="RoadGraph"/>) and signal poles as the network traffic drives. Engine-free.</summary>
    public static class TrafficCity
    {
        /// <summary>Streets narrower than this get no traffic (assumed).</summary>
        const double MinWidthM = 5.5, PoleReachM = 22;

        /// <summary>A signal pole that serves one approach of a signalised junction.</summary>
        public struct Post
        {
            public float X, Y, Z;
            /// <summary>The way the traffic it stops is going, radians from +z towards +x.</summary>
            public float Heading;
            public int Node, Group;
        }

        public static TrafficNet Build(CityPlan city, IReadOnlyList<DetailSpec> details, List<Post> posts = null)
        {
            var graph = RoadGraph.Build(city.Roads);
            var net = new TrafficNet();
            foreach (var n in graph.Nodes) net.AddNode((float)n.At.X, (float)n.At.Z);
            foreach (var e in graph.Edges)
            {
                if (e.Width < MinWidthM || e.A == e.B) continue;
                var points = new List<(float x, float z)>(e.Street.Count);
                foreach (var p in e.Street) points.Add(((float)p.X, (float)p.Z));
                int rank = e.Class == RoadClass.Local ? 0 : e.Class == RoadClass.Secondary ? 1 : 2;
                net.AddStreet(e.A, e.B, (float)e.Width, rank, points);
            }

            var poles = new List<(DetailSpec pole, int node)>();
            if (details != null)
                foreach (var d in details)
                {
                    if (d.Kind != DetailKind.TrafficLight) continue;
                    int best = -1;
                    double reach = PoleReachM;
                    foreach (var n in graph.Nodes)
                    {
                        double far = P2.Distance(n.At, d.At);
                        if (far < reach && net.Nodes[n.Id].Out.Count >= 3) { reach = far; best = n.Id; }
                    }
                    if (best < 0) continue;                 // a crossing in the middle of a street: no signal for traffic
                    net.Nodes[best].Signal = true;
                    poles.Add((d, best));
                }
            net.Finish();

            if (posts == null) return net;
            foreach (var (pole, node) in poles)
            {
                // the lamps face local -z, so the traffic they stop goes the pole's local +z way
                float heading = (float)(pole.Yaw * Math.PI / 180);
                int group = -1;
                double like = 0.7;
                foreach (int outArc in net.Nodes[node].Out)
                {
                    var arc = net.Arcs[TrafficNet.Twin(outArc)];
                    net.Sample(arc.Id, arc.Length, 0f, out _, out _, out float h);
                    double same = Math.Cos(h - heading);
                    if (same > like) { like = same; group = arc.Group; }
                }
                if (group >= 0)
                    posts.Add(new Post { X = (float)pole.At.X, Y = pole.Y, Z = (float)pole.At.Z, Heading = heading, Node = node, Group = group });
            }
            return net;
        }
    }
}
