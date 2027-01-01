using System;
using System.Collections.Generic;
using TerribleTransit.CityGen;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;
using Random = System.Random;

namespace TerribleTransit.Game
{
    /// <summary>
    /// Wear and small growth along the route's street: oil and tyre marks at the stops, leaves in the gutter, weeds at the
    /// kerb and the pavement's back edge, tufts and fallen leaves round the trees. Placed from the same numbers that draw the
    /// street (<see cref="StreetGround"/>), the same every time, in pieces of <see cref="PieceM"/> metres. No colliders.
    /// </summary>
    public sealed class FxStreetWear
    {
        const float PieceM = 60f, TreeReachM = 16f;

        sealed class Builder
        {
            public readonly List<Vector3> Points = new List<Vector3>();
            public readonly List<Vector2> Uv = new List<Vector2>(), Shape = new List<Vector2>();
            public readonly List<Color> Colours = new List<Color>();
            public readonly List<int> Triangles = new List<int>();

            public void Add(Vector3 p, Vector2 uv, Color colour, float shape, float cell = 0f)
            {
                Points.Add(p); Uv.Add(uv); Shape.Add(new Vector2(shape, cell));
                Colours.Add(QualitySettings.activeColorSpace == ColorSpace.Linear ? colour.linear : colour);
            }

            public void Tri(Vector3 a, Vector3 b, Vector3 c, Color colour)
            {
                int n = Points.Count;
                Add(a, Vector2.zero, colour, 0f); Add(b, Vector2.zero, colour, 0f); Add(c, Vector2.zero, colour, 0f);
                Triangles.Add(n); Triangles.Add(n + 1); Triangles.Add(n + 2);
            }

            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color colour, float shape, float v0 = -1f, float v1 = 1f)
            {
                int n = Points.Count;
                Add(a, new Vector2(-1f, v0), colour, shape); Add(b, new Vector2(1f, v0), colour, shape);
                Add(c, new Vector2(1f, v1), colour, shape); Add(d, new Vector2(-1f, v1), colour, shape);
                Triangles.Add(n); Triangles.Add(n + 3); Triangles.Add(n + 2);
                Triangles.Add(n); Triangles.Add(n + 2); Triangles.Add(n + 1);
            }
        }

        // a square picture from the decal atlas, lying flat: 0 oil, 1 and 2 leaf piles, 3 mud
        static void Picture(Builder b, Vector3 at, float size, float angle, int cell, float strength)
        {
            var a = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * size;
            var c = new Vector3(-a.z, 0f, a.x);
            var colour = new Color(1f, 1f, 1f, strength);
            int n = b.Points.Count;
            b.Add(at - a - c, new Vector2(-1f, -1f), colour, 3f, cell); b.Add(at + a - c, new Vector2(1f, -1f), colour, 3f, cell);
            b.Add(at + a + c, new Vector2(1f, 1f), colour, 3f, cell); b.Add(at - a + c, new Vector2(-1f, 1f), colour, 3f, cell);
            b.Triangles.Add(n); b.Triangles.Add(n + 3); b.Triangles.Add(n + 2);
            b.Triangles.Add(n); b.Triangles.Add(n + 2); b.Triangles.Add(n + 1);
        }

        CityWorld _built;
        bool _pictures;
        GameObject _root;
        Material _flat, _plants;
        readonly List<Mesh> _meshes = new List<Mesh>();
        readonly Dictionary<int, Builder> _marks = new Dictionary<int, Builder>(), _growth = new Dictionary<int, Builder>();

        public void Ensure(CityWorld city, DemoGame game)
        {
            if (city == _built && _root != null) return;
            if (city.Plan == null || city.Plan.Roads.Count == 0 || game.Route == null || game.Stops == null) return;
            var shader = Resources.Load<Shader>("TTFxGround");
            if (shader == null) return;
            Dispose();
            _built = city;
            _flat = new Material(shader) { renderQueue = 2940 };
            _plants = new Material(shader) { renderQueue = 2450 };
            _plants.SetFloat("_ZWrite", 1f);
            var atlas = Resources.Load<Texture2D>("Krea/tt_decals");
            _pictures = atlas != null;
            if (_pictures) _flat.SetTexture("_DecalAtlas", atlas);
            _root = new GameObject("FxStreetWear");
            _root.transform.SetParent(city.transform, true);            // goes when the city goes

            var ground = city.Ground;
            var random = new Random(4127);
            Stops(ground, game, random);
            Edges(ground, random);
            Trees(ground, city.Plan, random);
            Commit(_marks, _flat);
            Commit(_growth, _plants);
        }

        static float Range(Random r, float a, float b) => a + (float)r.NextDouble() * (b - a);

        static Builder Piece(Dictionary<int, Builder> all, double along)
        {
            int key = (int)(along / PieceM);
            if (!all.TryGetValue(key, out var b)) all[key] = b = new Builder();
            return b;
        }

        // a place on the route's street: metres along it and right of its middle
        static Vector3 At(StreetGround ground, double along, double right, float y)
        {
            var p = ground.Street.At(Math.Max(0, Math.Min(ground.Street.Length, along)), out var direction);
            p = p + direction.Right * right;
            return new Vector3((float)p.X, y, (float)p.Z);
        }

        void Stops(StreetGround ground, DemoGame game, Random random)
        {
            const float Y = CityGround.RoadTopY + 0.006f;
            foreach (float stop in game.Stops)
            {
                var lane = RouteScenery.Point(game.Route, stop, RouteScenery.LaneOffsetM, 0f, out _);
                if (!ground.Project(lane.x, lane.z, out double along, out double right) || Math.Abs(right) > CityGround.RoadHalfM) continue;
                for (int i = 0; i < 9; i++)                              // oil where buses stand
                {
                    double a = along + Range(random, -6f, 2f), r = right + Range(random, -0.7f, 0.7f);
                    float size = Range(random, 0.15f, 0.55f);
                    Piece(_marks, Math.Max(0, a)).Quad(At(ground, a - size, r - size, Y), At(ground, a - size, r + size, Y),
                        At(ground, a + size, r + size, Y), At(ground, a + size, r - size, Y), new Color(0.07f, 0.062f, 0.052f, Range(random, 0.12f, 0.3f)), 1f);   // they overlap: each one faint
                }
                if (_pictures)
                {
                    double a = along + Range(random, -4f, 1f);
                    Picture(Piece(_marks, Math.Max(0, a)), At(ground, a, right + Range(random, -0.4f, 0.4f), Y + 0.001f),
                        Range(random, 0.25f, 0.45f), Range(random, 0f, Mathf.PI * 2f), 0, 0.4f);
                }
                float length = Range(random, 6f, 10f);                   // rubber left by braking
                double start = along - 7 - length, drift = Range(random, -0.25f, 0.25f);
                for (int wheel = -1; wheel <= 1; wheel += 2)
                    for (int i = 0; i < 4; i++)
                    {
                        double a0 = start + length * i / 4.0, a1 = start + length * (i + 1) / 4.0;
                        double r = right + wheel * 0.95 + drift;
                        Piece(_marks, Math.Max(0, start)).Quad(At(ground, a0, r - 0.14, Y), At(ground, a0, r + 0.14, Y), At(ground, a1, r + 0.14, Y),
                            At(ground, a1, r - 0.14, Y), new Color(0.015f, 0.015f, 0.015f, 0.55f), 2f, -1f + i * 0.5f, -0.5f + i * 0.5f);
                    }
            }
        }

        void Edges(StreetGround ground, Random random)
        {
            double length = ground.Street.Length;
            for (int side = -1; side <= 1; side += 2)
                for (double along = 0.5; along < length; along += 1.3)
                {
                    if (ground.InJunction(along, side)) continue;
                    if (_pictures && random.NextDouble() < 0.06)             // a drift of leaves, or mud thrown to the kerb
                    {
                        int cell = 1 + random.Next(3);
                        Picture(Piece(_marks, along), At(ground, along, side * (CityGround.RoadHalfM - 0.35f), CityGround.RoadTopY + 0.009f),
                            Range(random, 0.18f, 0.32f), Range(random, 0f, Mathf.PI * 2f), cell, cell == 3 ? 0.6f : 0.95f);
                    }
                    if (random.NextDouble() < 0.3)
                        for (int i = random.Next(2, 7); i > 0; i--)
                            Leaf(Piece(_marks, along), At(ground, along + Range(random, -0.5f, 0.5f), side * (CityGround.RoadHalfM - Range(random, 0.05f, 0.4f)), CityGround.RoadTopY + 0.012f), random);
                    if (random.NextDouble() < 0.18)
                        Tuft(Piece(_growth, along), At(ground, along + Range(random, -0.6f, 0.6f), side * (CityGround.RoadHalfM - 0.03f), CityGround.RoadTopY), Range(random, 0.05f, 0.11f), random);
                    if (random.NextDouble() < 0.28)
                        Tuft(Piece(_growth, along), At(ground, along + Range(random, -0.6f, 0.6f), side * (StreetGround.PavementEdge - 0.08), CityGround.PavementY), Range(random, 0.09f, 0.24f), random);
                }
        }

        void Trees(StreetGround ground, CityPlan plan, Random random)
        {
            foreach (var prop in plan.Props)
            {
                if (prop.Kind != PropKind.TreeRound && prop.Kind != PropKind.TreeTall && prop.Kind != PropKind.TreeSmall) continue;
                if (!ground.Project(prop.At.X, prop.At.Z, out double along, out double right) || Math.Abs(right) > TreeReachM) continue;
                for (int i = 0; i < 16; i++)
                {
                    float angle = Range(random, 0f, Mathf.PI * 2f), radius = Range(random, 0.3f, i < 7 ? 0.7f : 1.5f);
                    float x = (float)prop.At.X + Mathf.Cos(angle) * radius, z = (float)prop.At.Z + Mathf.Sin(angle) * radius;
                    var at = new Vector3(x, ground.Height(x, z), z);
                    if (i < 7) Tuft(Piece(_growth, along), at, Range(random, 0.08f, 0.2f), random);
                    else Leaf(Piece(_marks, along), at + Vector3.up * 0.012f, random);
                }
            }
        }

        static void Tuft(Builder b, Vector3 at, float height, Random random)
        {
            var colour = Color.Lerp(new Color(0.22f, 0.38f, 0.13f), new Color(0.5f, 0.55f, 0.22f), (float)random.NextDouble());
            for (int i = 0; i < 5; i++)
            {
                var root = at + new Vector3(Range(random, -0.05f, 0.05f), 0f, Range(random, -0.05f, 0.05f));
                float angle = Range(random, 0f, Mathf.PI * 2f);
                var across = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * 0.012f;
                var tip = root + new Vector3(Range(random, -0.5f, 0.5f) * height, height * Range(random, 0.6f, 1f), Range(random, -0.5f, 0.5f) * height);
                b.Tri(root - across, tip, root + across, colour);
            }
        }

        static void Leaf(Builder b, Vector3 at, Random random)
        {
            float angle = Range(random, 0f, Mathf.PI * 2f), size = Range(random, 0.03f, 0.06f);
            var long_ = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * size;
            var side = new Vector3(-long_.z, 0f, long_.x) * 0.6f;
            var colour = Color.Lerp(new Color(0.72f, 0.5f, 0.12f), new Color(0.34f, 0.2f, 0.09f), (float)random.NextDouble());
            b.Tri(at - long_, at + side, at + long_, colour);
            b.Tri(at - long_, at + long_, at - side, colour);
        }

        void Commit(Dictionary<int, Builder> pieces, Material material)
        {
            foreach (var b in pieces.Values)
            {
                if (b.Points.Count == 0) continue;
                var mesh = new Mesh { name = "FxStreetWear", indexFormat = IndexFormat.UInt32, hideFlags = HideFlags.HideAndDontSave };
                mesh.SetVertices(b.Points); mesh.SetUVs(0, b.Uv); mesh.SetUVs(1, b.Shape); mesh.SetColors(b.Colours);
                mesh.SetTriangles(b.Triangles, 0);
                _meshes.Add(mesh);
                var go = new GameObject("Piece", typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(_root.transform, true);         // the points are already world places
                go.GetComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.GetComponent<MeshRenderer>();
                r.sharedMaterial = material;
                r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            }
            pieces.Clear();
        }

        public void Dispose()
        {
            if (_root != null) Object.Destroy(_root);
            foreach (var mesh in _meshes) if (mesh != null) Object.Destroy(mesh);
            _meshes.Clear();
            if (_flat != null) Object.Destroy(_flat);
            if (_plants != null) Object.Destroy(_plants);
            _built = null;
        }
    }
}
