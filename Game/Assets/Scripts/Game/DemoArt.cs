using System.Collections.Generic;
using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>The city bus model as the demo shows it: roof taken off so the passengers can be seen, doors that fold open.</summary>
    public sealed class DemoBusArt
    {
        sealed class Leaf { public Transform Part; public Quaternion Rest; public float Swing; }
        readonly List<Leaf> _leaves = new List<Leaf>();
        float _open;

        public Transform Root { get; }
        readonly List<Renderer> _lid = new List<Renderer>();
        /// <summary>Cut away: the roof is taken off so the inside can be seen from outside.</summary>
        public void SetCutaway(bool cutaway) { foreach (var r in _lid) r.enabled = !cutaway; }
        /// <summary>0 closed, 1 fully open.</summary>
        public float Open => _open;

        public DemoBusArt(GameObject prefab, Transform parent)
        {
            Root = RouteScenery.Spawn(prefab, Vector3.zero, Quaternion.identity, parent).transform; Root.name = "BusVisual";
            foreach (var r in Root.GetComponentsInChildren<Renderer>(true))
                if ((r.name.StartsWith("roof_") && !r.name.StartsWith("roof_access_ladder")) || r.name.StartsWith("body_upper") || r.name.StartsWith("interior_lining") || r.name.StartsWith("ceiling_"))
                    { _lid.Add(r); r.enabled = false; }
            foreach (var t in Root.GetComponentsInChildren<Transform>(true))
                if (t.name.StartsWith("door_") && t.name.Contains("_leaf_"))
                    _leaves.Add(new Leaf { Part = t, Rest = Quaternion.Inverse(Root.rotation) * t.rotation, Swing = t.name.Contains("_leaf_a") ? 90f : -90f });
        }

        public void SetDoors(bool open, float dt)
        {
            _open = Mathf.MoveTowards(_open, open ? 1f : 0f, dt * 1.5f);
            foreach (var l in _leaves) l.Part.rotation = Root.rotation * Quaternion.Euler(0f, l.Swing * _open, 0f) * l.Rest;
        }
    }

    /// <summary>One passenger model; the jacket colour tells people apart and turns red when they are upset.</summary>
    public sealed class DemoFigure
    {
        static readonly Color[] Calm = { new Color(0.95f, 0.55f, 0.12f), new Color(0.12f, 0.62f, 0.60f), new Color(0.22f, 0.40f, 0.80f), new Color(0.35f, 0.62f, 0.25f), new Color(0.55f, 0.35f, 0.72f), new Color(0.85f, 0.80f, 0.72f) };
        static readonly Color Upset = new Color(0.90f, 0.06f, 0.06f);

        readonly List<KeyValuePair<Renderer, int>> _jacket = new List<KeyValuePair<Renderer, int>>();
        readonly Color _calm;
        bool? _angry;

        public Transform Root { get; }

        public DemoFigure(GameObject prefab, int id, Transform parent)
        {
            var g = RouteScenery.Spawn(prefab, Vector3.zero, Quaternion.identity, parent); g.name = "Passenger" + id; Root = g.transform;
            _calm = Calm[Mathf.Abs(id) % Calm.Length];
            foreach (var r in g.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) if (mats[i] != null && mats[i].name.StartsWith("jacket")) _jacket.Add(new KeyValuePair<Renderer, int>(r, i));
            }
            var animator = g.GetComponent<Animator>(); if (animator != null) animator.SetBool("Walking", false);   // nobody walks yet: no path to walk on
        }

        public Color Jacket => _angry == true ? Upset : _calm;

        public void SetAngry(bool angry)
        {
            if (_angry == angry) return;
            _angry = angry;
            var block = new MaterialPropertyBlock(); block.SetColor("_BaseColor", Jacket);
            foreach (var j in _jacket) j.Key.SetPropertyBlock(block, j.Value);
        }
    }
}
