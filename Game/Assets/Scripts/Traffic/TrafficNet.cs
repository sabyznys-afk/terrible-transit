using System;
using System.Collections.Generic;

namespace TerribleTransit.Traffic
{
    /// <summary>
    /// The road network as traffic drives it: junctions, and one arc each way for every piece of street between them. Each arc
    /// carries its street's middle line (cut back to the junction boxes) in the order of travel; the lane lies to its right, and
    /// a curve joins the end of one lane to the start of the next. Headings are radians from +z towards +x. Engine-free and
    /// repeatable; all figures are modelled.
    /// </summary>
    public sealed class TrafficNet
    {
        public const float LaneM = 1.75f;
        const float MinArcM = 2f;
        const int CurveSteps = 8;

        public sealed class Arc
        {
            public int Id, From, To, Rank;
            public float Width, Lane, Length;
            /// <summary>The signal phase of the approach at <see cref="To"/>: 0 or 1.</summary>
            public int Group;
            internal float[] X, Z, At;
            internal List<(float x, float z)> Raw;
        }

        public sealed class Node
        {
            public int Id;
            public float X, Z, Radius;
            public bool Signal;
            public readonly List<int> Out = new List<int>();
        }

        /// <summary>The way through one junction, from the end of one lane to the start of another.</summary>
        public sealed class Curve
        {
            public float[] X, Z, At;
            public float Length;
            /// <summary>-1 left, 0 straight on, +1 right.</summary>
            public int Turn;
        }

        public readonly List<Node> Nodes = new List<Node>();
        public readonly List<Arc> Arcs = new List<Arc>();
        readonly Dictionary<long, Curve> _curves = new Dictionary<long, Curve>();
        readonly Dictionary<(long, long), bool> _conflicts = new Dictionary<(long, long), bool>();

        public static int Twin(int arc) => arc ^ 1;

        public int AddNode(float x, float z, bool signal = false)
        {
            Nodes.Add(new Node { Id = Nodes.Count, X = x, Z = z, Signal = signal });
            return Nodes.Count - 1;
        }

        /// <summary>A street between two junctions, its middle line from a to b. Returns the arc from a to b; its twin runs back.</summary>
        public int AddStreet(int a, int b, float width = 8f, int rank = 1, IReadOnlyList<(float x, float z)> points = null)
        {
            var line = points != null ? new List<(float x, float z)>(points)
                       : new List<(float x, float z)> { (Nodes[a].X, Nodes[a].Z), (Nodes[b].X, Nodes[b].Z) };
            var back = new List<(float x, float z)>(line); back.Reverse();
            int id = Arcs.Count;
            float lane = Math.Min(LaneM, width * 0.25f);
            Arcs.Add(new Arc { Id = id, From = a, To = b, Width = width, Rank = rank, Lane = lane, Raw = line });
            Arcs.Add(new Arc { Id = id + 1, From = b, To = a, Width = width, Rank = rank, Lane = lane, Raw = back });
            Nodes[a].Out.Add(id); Nodes[b].Out.Add(id + 1);
            return id;
        }

        /// <summary>Once, after the last street.</summary>
        public TrafficNet Finish()
        {
            foreach (var node in Nodes)
            {
                float widest = 0f;
                foreach (int arc in node.Out) widest = Math.Max(widest, Arcs[arc].Width);
                node.Radius = node.Out.Count >= 3 ? widest * 0.5f + 1f : node.Out.Count == 2 ? 3f : 0f;
            }
            foreach (var arc in Arcs) Cut(arc);
            foreach (var node in Nodes) Phase(node);
            return this;
        }

        void Cut(Arc arc)
        {
            var raw = arc.Raw;
            var at = new float[raw.Count];
            for (int i = 1; i < raw.Count; i++) at[i] = at[i - 1] + Distance(raw[i - 1].x, raw[i - 1].z, raw[i].x, raw[i].z);
            float total = at[raw.Count - 1], head = Nodes[arc.From].Radius, tail = Nodes[arc.To].Radius;
            if (head + tail > total - MinArcM)
            {
                float share = Math.Max(0f, total - Math.Max(MinArcM, total * 0.3f)) / Math.Max(0.01f, head + tail);
                head *= share; tail *= share;
            }
            var points = new List<(float x, float z)>();
            points.Add(On(raw, at, head));
            for (int i = 1; i < raw.Count - 1; i++) if (at[i] > head + 0.5f && at[i] < total - tail - 0.5f) points.Add(raw[i]);
            points.Add(On(raw, at, total - tail));
            Fill(points, out arc.X, out arc.Z, out arc.At);
            arc.Length = arc.At[arc.At.Length - 1];
        }

        static (float x, float z) On(List<(float x, float z)> line, float[] at, float s)
        {
            int i = 0;
            while (i < line.Count - 2 && at[i + 1] < s) i++;
            float t = (s - at[i]) / Math.Max(0.001f, at[i + 1] - at[i]);
            return (line[i].x + (line[i + 1].x - line[i].x) * t, line[i].z + (line[i + 1].z - line[i].z) * t);
        }

        static void Fill(List<(float x, float z)> points, out float[] x, out float[] z, out float[] at)
        {
            x = new float[points.Count]; z = new float[points.Count]; at = new float[points.Count];
            for (int i = 0; i < points.Count; i++)
            {
                x[i] = points[i].x; z[i] = points[i].z;
                if (i > 0) at[i] = at[i - 1] + Distance(x[i - 1], z[i - 1], x[i], z[i]);
            }
        }

        // the approaches that run along the first one's street share its phase; the others cross it
        void Phase(Node node)
        {
            float? main = null;
            int best = -1;
            foreach (int outArc in node.Out)
            {
                var arc = Arcs[Twin(outArc)];
                if (arc.Rank <= best) continue;
                best = arc.Rank;
                Sample(arc.Id, arc.Length, 0f, out _, out _, out float h);
                main = h;
            }
            foreach (int outArc in node.Out)
            {
                var arc = Arcs[Twin(outArc)];
                Sample(arc.Id, arc.Length, 0f, out _, out _, out float h);
                arc.Group = Math.Abs(Math.Cos(h - (main ?? h))) >= 0.7 ? 0 : 1;
            }
        }

        public static float Distance(float ax, float az, float bx, float bz)
        {
            float dx = bx - ax, dz = bz - az;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }

        static void Along(float[] x, float[] z, float[] at, float s, float right, out float px, out float pz, out float heading)
        {
            int i = 0;
            while (i < at.Length - 2 && at[i + 1] < s) i++;
            float dx = x[i + 1] - x[i], dz = z[i + 1] - z[i];
            float length = Math.Max(0.001f, at[i + 1] - at[i]);
            dx /= length; dz /= length;
            px = x[i] + dx * (s - at[i]) + dz * right;
            pz = z[i] + dz * (s - at[i]) - dx * right;
            heading = (float)Math.Atan2(dx, dz);
        }

        /// <summary>The place <paramref name="s"/> metres along an arc, <paramref name="right"/> metres right of the street's middle.</summary>
        public void Sample(int arc, float s, float right, out float x, out float z, out float heading)
        {
            var a = Arcs[arc];
            Along(a.X, a.Z, a.At, s, right, out x, out z, out heading);
        }

        /// <summary>The same through a junction; <paramref name="right"/> is metres right of the lane's own curve.</summary>
        public static void Sample(Curve curve, float s, float right, out float x, out float z, out float heading) =>
            Along(curve.X, curve.Z, curve.At, s, right, out x, out z, out heading);

        public Curve Way(int from, int into)
        {
            long key = (long)from << 32 | (uint)into;
            if (_curves.TryGetValue(key, out var curve)) return curve;
            var a = Arcs[from]; var b = Arcs[into];
            Sample(from, a.Length, a.Lane, out float x0, out float z0, out float h0);
            Sample(into, 0f, b.Lane, out float x1, out float z1, out float h1);
            float reach = Math.Max(Distance(x0, z0, x1, z1) * 0.4f, into == Twin(from) ? 4f : 0.1f);
            float cx0 = x0 + (float)Math.Sin(h0) * reach, cz0 = z0 + (float)Math.Cos(h0) * reach;
            float cx1 = x1 - (float)Math.Sin(h1) * reach, cz1 = z1 - (float)Math.Cos(h1) * reach;
            var points = new List<(float x, float z)>();
            for (int i = 0; i <= CurveSteps; i++)
            {
                float t = i / (float)CurveSteps, u = 1f - t;
                float k0 = u * u * u, k1 = 3f * u * u * t, k2 = 3f * u * t * t, k3 = t * t * t;
                var p = (x0 * k0 + cx0 * k1 + cx1 * k2 + x1 * k3, z0 * k0 + cz0 * k1 + cz1 * k2 + z1 * k3);
                if (points.Count == 0 || Distance(points[points.Count - 1].x, points[points.Count - 1].z, p.Item1, p.Item2) > 0.05f) points.Add(p);
            }
            if (points.Count < 2) points.Add((x0 + (float)Math.Sin(h0) * 0.1f, z0 + (float)Math.Cos(h0) * 0.1f));
            curve = new Curve();
            Fill(points, out curve.X, out curve.Z, out curve.At);
            curve.Length = curve.At[curve.At.Length - 1];
            double turn = Math.Atan2(Math.Sin(h1 - h0), Math.Cos(h1 - h0));
            curve.Turn = Math.Abs(turn) < 0.6 ? 0 : turn > 0 ? 1 : -1;
            _curves[key] = curve;
            return curve;
        }

        /// <summary>
        /// Whether two movements through one junction meet. Vehicles from the same approach never do here (they follow one
        /// another); two into the same street always do.
        /// </summary>
        public bool Conflict(int from, int into, int otherFrom, int otherInto)
        {
            if (from == otherFrom) return false;
            if (into == otherInto) return true;
            var key = ((long)from << 32 | (uint)into, (long)otherFrom << 32 | (uint)otherInto);
            if (_conflicts.TryGetValue(key, out bool known)) return known;
            var a = Way(from, into); var b = Way(otherFrom, otherInto);
            bool meet = false;
            for (float s = 0f; s <= a.Length + 0.5f && !meet; s += 1f)
            {
                Sample(a, Math.Min(s, a.Length), 0f, out float x, out float z, out _);
                for (float t = 0f; t <= b.Length + 0.5f && !meet; t += 1f)
                {
                    Sample(b, Math.Min(t, b.Length), 0f, out float ox, out float oz, out _);
                    meet = Distance(x, z, ox, oz) < 2.6f;
                }
            }
            _conflicts[key] = meet;
            return meet;
        }
    }
}
