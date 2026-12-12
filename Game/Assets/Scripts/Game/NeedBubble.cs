using TerribleTransit.Passengers;
using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>
    /// The sign above a passenger's head: a round coloured disc with a mark in it, so that colour is never the only cue.
    /// PLACEHOLDER art made in code. Marks: a note = wants karaoke, "shh" = wants quiet, "~!" = smoother ride, "?" = wants a word, a heart = thank you.
    /// </summary>
    public sealed class NeedBubble : MonoBehaviour
    {
        public const float Size = 0.46f, FocusScale = 1.45f, SeatedHeight = 1.6f, StandingHeight = 2.05f;
        SpriteRenderer _disc; TextMesh _mark;
        static Sprite _round;

        public NeedKind Kind { get; private set; }
        public string Mark => _mark.text;

        public static string MarkFor(NeedKind k) =>
            k == NeedKind.Music ? "♪" : k == NeedKind.Quiet ? "shh" : k == NeedKind.SmoothRide ? "~!" : k == NeedKind.Chat ? "?" : k == NeedKind.Thanks ? "♥" : "";

        public static Color ColourFor(NeedKind k) =>
            k == NeedKind.Music ? new Color(0.64f, 0.36f, 0.84f) : k == NeedKind.Quiet ? new Color(0.30f, 0.49f, 0.94f) : k == NeedKind.SmoothRide ? new Color(0.95f, 0.53f, 0.17f)
            : k == NeedKind.Chat ? new Color(0.96f, 0.77f, 0.09f) : new Color(0.27f, 0.70f, 0.35f);

        public static NeedBubble Create(Transform rider)
        {
            var go = new GameObject("NeedBubble"); go.transform.SetParent(rider, false);
            var b = go.AddComponent<NeedBubble>();
            b._disc = go.AddComponent<SpriteRenderer>(); b._disc.sprite = Disc(); b._disc.sortingOrder = 10;
            var text = new GameObject("mark"); text.transform.SetParent(go.transform, false); text.transform.localPosition = new Vector3(0f, 0f, -0.01f);
            b._mark = text.AddComponent<TextMesh>();
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            b._mark.font = font; text.GetComponent<MeshRenderer>().sharedMaterial = font.material; text.GetComponent<MeshRenderer>().sortingOrder = 11;
            b._mark.anchor = TextAnchor.MiddleCenter; b._mark.alignment = TextAlignment.Center; b._mark.fontSize = 64; b._mark.fontStyle = FontStyle.Bold;
            b._mark.color = new Color(0.08f, 0.13f, 0.17f);
            go.SetActive(false);
            return b;
        }

        public void Show(NeedKind kind)
        {
            if (kind == Kind) return;
            Kind = kind;
            gameObject.SetActive(kind != NeedKind.None);
            if (kind == NeedKind.None) return;
            _disc.color = ColourFor(kind); _mark.text = MarkFor(kind);
            _mark.characterSize = Size * (_mark.text.Length > 1 ? 0.09f : 0.13f);
        }

        /// <summary>Above the head, facing the camera. The one the player could help is larger.</summary>
        public void Place(Transform rider, bool seated, Camera camera, bool focus)
        {
            if (Kind == NeedKind.None) return;
            var t = transform;
            t.position = rider.position + rider.up * (seated ? SeatedHeight : StandingHeight);
            if (camera != null) t.rotation = camera.transform.rotation;
            float want = Size * (focus ? FocusScale : 1f), parent = Mathf.Max(0.01f, rider.lossyScale.x);
            t.localScale = Vector3.one * (want / Size / parent);
        }

        // a filled circle with a soft edge, Size metres across
        static Sprite Disc()
        {
            if (_round != null) return _round;
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++) { float d = Mathf.Sqrt((x - 31.5f) * (x - 31.5f) + (y - 31.5f) * (y - 31.5f)); tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(31.5f - d))); }
            tex.Apply();
            return _round = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n / Size);
        }
    }
}
