using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace TerribleTransit.Game
{
    /// <summary>
    /// Static boxes of the depot hall gathered into one mesh per colour, so the whole building is a handful of draw calls instead of
    /// hundreds of cubes. Every mesh uses the same shared material; the colour goes in a property block (and in the vertex colours,
    /// for a shader that reads them). Built once when the depot opens; nothing here runs per frame.
    /// </summary>
    public sealed class DepotHallMesh
    {
        sealed class Part
        {
            public readonly List<Vector3> V = new List<Vector3>();
            public readonly List<Vector3> N = new List<Vector3>();
            public readonly List<Color32> C = new List<Color32>();
            public readonly List<int> I = new List<int>();
        }

        readonly Dictionary<Color32, Part> _parts = new Dictionary<Color32, Part>();
        readonly List<Color32> _order = new List<Color32>();
        public int BoxCount { get; private set; }

        static readonly Vector3[] Normals = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
        // u x v = n for each face, so the triangles below face outwards
        static readonly Vector3[] Us = { Vector3.up, Vector3.forward, Vector3.forward, Vector3.right, Vector3.right, Vector3.up };
        static readonly Vector3[] Vs = { Vector3.forward, Vector3.up, Vector3.right, Vector3.forward, Vector3.up, Vector3.right };

        public void Box(Vector3 centre, Vector3 size, Color colour) => Box(centre, size, Quaternion.identity, colour);

        /// <summary>A box from its centre, full size and rotation.</summary>
        public void Box(Vector3 centre, Vector3 size, Quaternion rotation, Color colour)
        {
            Color32 key = colour;
            if (!_parts.TryGetValue(key, out var p)) { p = new Part(); _parts[key] = p; _order.Add(key); }
            var h = size * 0.5f;
            for (int f = 0; f < 6; f++)
            {
                Vector3 n = Normals[f], u = Us[f], v = Vs[f];
                Vector3 hn = Vector3.Scale(n, h), hu = Vector3.Scale(u, h), hv = Vector3.Scale(v, h);
                int b = p.V.Count;
                p.V.Add(centre + rotation * (hn - hu - hv));
                p.V.Add(centre + rotation * (hn - hu + hv));
                p.V.Add(centre + rotation * (hn + hu + hv));
                p.V.Add(centre + rotation * (hn + hu - hv));
                var wn = rotation * n;
                for (int k = 0; k < 4; k++) { p.N.Add(wn); p.C.Add(key); }
                p.I.Add(b); p.I.Add(b + 2); p.I.Add(b + 1);
                p.I.Add(b); p.I.Add(b + 3); p.I.Add(b + 2);
            }
            BoxCount++;
        }

        /// <summary>An eight-sided prism (a barrel, a reel flange, a tyre) as two boxes, the second turned 45 degrees about the axis.</summary>
        public void Octagon(Vector3 centre, float diameter, float length, Quaternion axisToY, Color colour)
        {
            float side = diameter * 0.9238f;          // across flats of the octagon from its corner diameter
            Box(centre, new Vector3(side, length, side), axisToY, colour);
            Box(centre, new Vector3(side, length, side), axisToY * Quaternion.Euler(0f, 45f, 0f), colour);
        }

        /// <summary>Makes the meshes under the parent; returns how many renderers (draw groups) it made.</summary>
        public int Build(Transform parent, Material material, MaterialPropertyBlock block)
        {
            int made = 0;
            foreach (var key in _order)
            {
                var p = _parts[key];
                var mesh = new Mesh { name = "DepotHall" + made };
                if (p.V.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
                mesh.SetVertices(p.V); mesh.SetNormals(p.N); mesh.SetColors(p.C); mesh.SetTriangles(p.I, 0);
                mesh.RecalculateBounds();
                var go = new GameObject("HallPart" + made);
                go.transform.SetParent(parent, false);
                go.isStatic = true;
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = material; r.shadowCastingMode = ShadowCastingMode.Off;
                Color c = key;
                block.Clear(); block.SetColor("_BaseColor", c); block.SetColor("_Color", c); r.SetPropertyBlock(block);
                made++;
            }
            _parts.Clear(); _order.Clear();
            return made;
        }
    }
}
