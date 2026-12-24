using System.Collections.Generic;
using TerribleTransit.Cosmetics;
using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>
    /// C07/G09: the worn cosmetics on this player's crew figure and bus, and the emotes. Everything is a code-made candidate nobody has approved.
    /// Other players of a network shift are sent the items and emotes (DR-0015, TickNetLooks).
    /// </summary>
    public sealed partial class DemoGame
    {
        readonly string[] _wornShown = new string[CosmeticCatalog.SlotCount];
        readonly Transform[] _wornOn = new Transform[CosmeticCatalog.SlotCount];
        readonly List<GameObject>[] _wornObjects = new List<GameObject>[CosmeticCatalog.SlotCount];
        Material _cosmeticMaterial;

        /// <summary>Every frame: the items of the loadout are on the player's own figure (hat, face, body, back) and on the bus (decal, ornament).</summary>
        void ApplyWornCosmetics()
        {
            if (Figures == null || Loadout == null && !Replica) return;
            var body = Figures.Of(Me);
            var figure = body != null && body.Root != null && body.Figure != null ? body.Figure.transform : null;
            for (int s = 0; s < CosmeticCatalog.SlotCount; s++)
            {
                var slot = (CosmeticSlot)s;
                bool onBus = slot == CosmeticSlot.BusDecal || slot == CosmeticSlot.BusOrnament;
                var on = onBus ? BusVisual : figure;
                string want = onBus && Replica ? HostBusItem(slot) : Loadout?.Worn(slot)?.Id;      // the bus is the host's
                if (want != _wornShown[s] || !ReferenceEquals(on, _wornOn[s]))
                {
                    if (_wornObjects[s] == null) _wornObjects[s] = new List<GameObject>();
                    foreach (var old in _wornObjects[s]) if (old != null) Destroy(old);
                    _wornObjects[s].Clear(); _wornShown[s] = want; _wornOn[s] = on;
                    if (want != null && on != null) Dress(slot, want, on, body, _wornObjects[s]);
                }
                if (!onBus)                                                       // head and chest are cut away in your own eyes
                    foreach (var o in _wornObjects[s]) if (o != null) o.GetComponent<MeshRenderer>().enabled = body == null || body.Rig == null || !body.Rig.HeadHidden;
                if (slot == CosmeticSlot.BusOrnament && BusArt != null)        // no roof in the cutaway view, so nothing stands on it
                    foreach (var o in _wornObjects[s]) if (o != null && o.activeSelf == BusArt.Cutaway) o.SetActive(!BusArt.Cutaway);
            }
        }

        void Dress(CosmeticSlot slot, string itemId, Transform on, CrewFigures.Body body, List<GameObject> made)
        {
            var model = CosmeticModels.Build(itemId);
            if (model.TriangleCount == 0) return;
            if (_cosmeticMaterial == null) { var shader = Shader.Find("Sprites/Default"); _cosmeticMaterial = shader != null ? new Material(shader) : RoadMaterial; }
            var mesh = ToMesh(model);
            GameObject Make(Vector3 at, float yaw)
            {
                var go = new GameObject(slot + "." + itemId, typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(on, false);
                go.transform.localPosition = at; go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
                go.GetComponent<MeshFilter>().sharedMesh = mesh;
                go.GetComponent<MeshRenderer>().sharedMaterial = _cosmeticMaterial;
                made.Add(go);
                return go;
            }
            switch (slot)
            {
                // the bus art is 3.03 m wide and 3.1 m high; the decal is below the windows, one on each side
                case CosmeticSlot.BusDecal:
                    float side = OwnBody != null ? CrewWorld.Layout.halfWidth + 0.35f : 1.53f;
                    Make(new Vector3(side, 1f + FloorLift, 0f), 0f); Make(new Vector3(-side, 1f + FloorLift, 0f), 180f); break;
                case CosmeticSlot.BusOrnament: Make(new Vector3(0f, 3.1f + FloorLift, OwnBody != null ? CrewWorld.Layout.halfLength - 2.11f : 5f), 0f); break;
                case CosmeticSlot.Hat: Follow(Make, body, HumanBodyBones.Head, new Vector3(0f, 0.1f, 0f), 1.6f); break;
                case CosmeticSlot.Face: Follow(Make, body, HumanBodyBones.Head, new Vector3(0f, 0.04f, 0.13f), 1.54f); break;
                case CosmeticSlot.Body: Follow(Make, body, HumanBodyBones.Spine, new Vector3(0f, 0.12f, 0f), 1.15f); break;
                case CosmeticSlot.Back: Follow(Make, body, HumanBodyBones.Spine, new Vector3(0f, 0.18f, -0.13f), 1.2f); break;
            }
        }

        /// <summary>On the bone when the figure has a humanoid rig; otherwise at a standing figure's height.</summary>
        static void Follow(System.Func<Vector3, float, GameObject> make, CrewFigures.Body body, HumanBodyBones bone, Vector3 offset, float height)
        {
            var animator = body.Figure.Animator;
            var at = animator != null && animator.isHuman ? animator.GetBoneTransform(bone) : null;
            var go = make(new Vector3(0f, height, offset.z), 0f);
            if (at == null) return;
            var follow = go.AddComponent<CosmeticFollow>();
            follow.Figure = body.Figure.transform; follow.Bone = at; follow.Offset = offset;
            follow.Apply();
        }

        // ------------------------------------------------------------ emotes
        EmoteDefinition _emote; int _emoteAt; float _emoteTime;
        CrewFigures.Body _emoteBody; TextMesh _emoteBubble;

        /// <summary>The emote playing now, or null.</summary>
        public EmoteDefinition PlayingEmote => _emote;

        public bool IsUnlocked(EmoteDefinition emote) { RefreshCosmeticUnlocks(); return emote.Unlock.IsMetBy(CosmeticUnlocks); }

        /// <summary>The emotes the key plays, in order: the unlocked ones on the wheel, or with none there the first unlocked ones.</summary>
        public List<EmoteDefinition> ReadyEmotes()
        {
            EnsureProfile(); RefreshCosmeticUnlocks();
            var list = new List<EmoteDefinition>();
            for (int i = 0; i < CosmeticCatalog.WheelSize; i++)
            {
                var e = Loadout.WheelEmote(i);
                if (e != null && e.Unlock.IsMetBy(CosmeticUnlocks)) list.Add(e);
            }
            if (list.Count == 0)
                foreach (var e in CosmeticCatalog.Emotes)
                    if (list.Count < CosmeticCatalog.WheelSize && e.Unlock.IsMetBy(CosmeticUnlocks)) list.Add(e);
            return list;
        }

        /// <summary>
        /// The row of a wheel place: put the next unlocked emote that is on no other place there; after the last one leave it empty.
        /// Returns what is there now. The save is written at once.
        /// </summary>
        public EmoteDefinition CycleEmote(int wheelIndex)
        {
            EnsureProfile(); RefreshCosmeticUnlocks();
            var all = CosmeticCatalog.Emotes;
            var now = Loadout.WheelEmote(wheelIndex);
            int at = -1;
            for (int i = 0; i < all.Count; i++) if (now != null && all[i].Id == now.Id) at = i;
            EmoteDefinition next = null;
            for (int i = at + 1; i < all.Count && next == null; i++)
            {
                bool elsewhere = false;
                for (int w = 0; w < CosmeticCatalog.WheelSize; w++) if (w != wheelIndex && Loadout.RawEmote(w) == all[i].Id) elsewhere = true;
                if (!elsewhere && all[i].Unlock.IsMetBy(CosmeticUnlocks)) next = all[i];
            }
            if (next == null) Loadout.ClearEmote(wheelIndex); else Loadout.SetEmote(wheelIndex, next.Id, CosmeticUnlocks);
            SaveCompany();
            return Loadout.WheelEmote(wheelIndex);
        }

        /// <summary>The emote key: the first ready emote, or, pressed again while one is playing, the one after it.</summary>
        public EmoteDefinition PlayEmote()
        {
            var ready = ReadyEmotes();
            if (ready.Count == 0) return null;
            _emoteAt = _emote == null ? 0 : (_emoteAt + 1) % ready.Count;
            StopEmote();
            _emote = ready[_emoteAt]; _emoteTime = 0f;
            Notice = string.Format(_loc.T("hud.emote"), _loc.T(_emote.NameKey)); _noticeFor = NoticeSeconds;
            return _emote;
        }

        /// <summary>Every frame, after the crew was drawn: moves the own figure and holds the emote's name over its head.</summary>
        void TickEmote(float dt)
        {
            if (_emote == null) return;
            _emoteTime += dt;
            if (_emoteTime >= (float)_emote.Seconds) { StopEmote(); _emote = null; return; }
            var body = Figures != null ? Figures.Of(Me) : null;
            if (body == null || body.Root == null || body.Figure == null) return;
            if (body != _emoteBody)
            {
                StopEmote(); _emoteBody = body;
                if (_emote.Id == "emote.cheer") body.Figure.Play(PassengerPose.react_cheer, (float)_emote.Seconds - _emoteTime);
                _emoteBubble = new GameObject("Emote").AddComponent<TextMesh>(); _emoteBubble.transform.SetParent(body.Root, false);
                _emoteBubble.transform.localPosition = new Vector3(0f, 2.35f, 0f);
                _emoteBubble.anchor = TextAnchor.MiddleCenter; _emoteBubble.alignment = TextAlignment.Center;
                _emoteBubble.fontSize = 64; _emoteBubble.characterSize = 0.035f; _emoteBubble.fontStyle = FontStyle.Bold;
                _emoteBubble.font = UiFonts.Current; _emoteBubble.GetComponent<MeshRenderer>().sharedMaterial = UiFonts.Current.material;
                _emoteBubble.text = _loc.T(_emote.NameKey);
            }
            EmoteMotion.Sample(_emote.Id, _emoteTime, (float)_emote.Seconds, out var offset, out var euler);
            body.Figure.transform.localPosition += offset; body.Figure.transform.localRotation = Quaternion.Euler(euler);      // on top of where the crew figures put it this frame
            body.Rig.LeftGrip = body.Rig.RightGrip = null;      // a driver lets go of the wheel to gesture
            _emoteBubble.gameObject.SetActive(body.Tag.gameObject.activeSelf);
            if (Camera != null) _emoteBubble.transform.rotation = Camera.transform.rotation;
        }

        /// <summary>Puts the figure back at rest and takes the name away.</summary>
        void StopEmote()
        {
            if (_emoteBody != null && _emoteBody.Figure != null) _emoteBody.Figure.transform.localRotation = Quaternion.identity;      // the position is set anew every frame
            if (_emoteBubble != null) Destroy(_emoteBubble.gameObject);
            _emoteBody = null; _emoteBubble = null;
        }
    }
}
