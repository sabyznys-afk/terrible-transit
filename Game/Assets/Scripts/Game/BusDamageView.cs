using System.Collections.Generic;
using TerribleTransit.Sim;
using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>
    /// Shows the damage models of a bus (generated with the bus, hidden by default) for the state of <see cref="BusWreck"/>.
    /// Each state adds to the one before: light = damage_light; heavy = + damage_heavy and the sagging rear bumper in place of bumper_rear;
    /// wrecked = + damage_wrecked and the hanging front bumper in place of bumper_front. A bus art without them (an old prefab) shows nothing.
    /// Changes the picture only: nothing is sent over the network and no gameplay reads it.
    /// What a crash did to each part is drawn by the other half of this class (BusDamageViewBody.cs).
    /// </summary>
    public sealed partial class BusDamageView
    {
        public const string Prefix = "damage_";
        static readonly string[] StateNames = { "light", "heavy", "wrecked" };

        sealed class Piece { public GameObject Object; public int Needs; public string Hides; }
        readonly List<Piece> _pieces = new List<Piece>();
        readonly Dictionary<string, List<GameObject>> _originals = new Dictionary<string, List<GameObject>>();
        readonly HashSet<string> _replaced = new HashSet<string>();      // the parts a replacement exists for
        readonly BusWreck _wreck = new BusWreck();
        bool _applied, _located;

        /// <summary>The state being shown.</summary>
        public BusWreckState State => _wreck.State;
        /// <summary>How many damage objects the bus art has (every state, every level of detail).</summary>
        public int PieceCount => _pieces.Count;

        /// <summary>The bus art as spawned: every object named damage_* is taken over and starts hidden.</summary>
        public BusDamageView(Transform root)
        {
            if (root == null) return;
            Remember(root);
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                int needs = StateOf(t.name);
                if (needs > 0)
                {
                    var hides = ReplacedPart(t.name);
                    if (hides != null) _replaced.Add(hides);
                    _pieces.Add(new Piece { Object = t.gameObject, Needs = needs, Hides = hides });
                }
                else
                {
                    string key = BaseName(t.name);
                    if (key == "bumper_rear" || key == "bumper_front")
                    {
                        if (!_originals.TryGetValue(key, out var list)) _originals[key] = list = new List<GameObject>();
                        list.Add(t.gameObject);
                    }
                }
            }
            Apply(BusWreckState.Clean);
        }

        /// <summary>The model name without its level-of-detail suffix.</summary>
        public static string BaseName(string name)
        {
            int at = name.LastIndexOf("_LOD", System.StringComparison.Ordinal);
            return at > 0 ? name.Substring(0, at) : name;
        }

        /// <summary>1 for a light-damage object, 2 heavy, 3 wrecked (the state that first shows it); 0 for anything else.</summary>
        public static int StateOf(string name)
        {
            if (name == null || !name.StartsWith(Prefix, System.StringComparison.Ordinal)) return 0;
            for (int i = 0; i < StateNames.Length; i++)
            {
                string head = Prefix + StateNames[i];
                if (name.StartsWith(head, System.StringComparison.Ordinal) && (name.Length == head.Length || name[head.Length] == '_')) return i + 1;
            }
            return 0;
        }

        /// <summary>The bumper a replacement bumper stands in for, or null.</summary>
        public static string ReplacedPart(string name)
        {
            string b = BaseName(name);
            return b == "damage_heavy_bumper_rear" ? "bumper_rear" : b == "damage_wrecked_bumper_front" ? "bumper_front" : null;
        }

        /// <summary>Is the damage object shown in this state?</summary>
        public static bool Shows(string name, BusWreckState state) { int need = StateOf(name); return need > 0 && (int)state >= need; }

        /// <summary>Is the undamaged part (bumper_front, bumper_rear and their levels of detail) hidden in this state?</summary>
        public static bool Hides(string part, BusWreckState state)
        {
            string b = BaseName(part);
            return (b == "bumper_rear" && state >= BusWreckState.Heavy) || (b == "bumper_front" && state >= BusWreckState.Wrecked);
        }

        /// <summary>Feeds the bus's health (1 new .. 0 wrecked) and shows the state it gives; call every frame, it only touches objects on a change.</summary>
        public void Set(float health01)
        {
            var before = _wreck.State;
            _wreck.Update(health01);
            if (_wreck.State != before || !_applied) Apply(_wreck.State);
        }

        /// <summary>A new shift: a clean bus again.</summary>
        public void Reset() { _wreck.Reset(); Apply(BusWreckState.Clean); }

        void Apply(BusWreckState state)
        {
            _applied = true;
            // a bumper the crash has moved stays the model's own: no replacement over it
            foreach (var p in _pieces) if (p.Object != null) p.Object.SetActive(!_located && (int)state >= p.Needs && !(p.Hides != null && BodyOwns(p.Hides)));
            foreach (var kv in _originals)
                foreach (var go in kv.Value)
                    if (go != null) go.SetActive(_located || BodyOwns(kv.Key) || !(_replaced.Contains(kv.Key) && Hides(kv.Key, state)));
        }
    }
}
