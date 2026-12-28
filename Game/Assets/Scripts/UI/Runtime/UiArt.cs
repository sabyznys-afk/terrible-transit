using System;
using System.Collections.Generic;
using UnityEngine;

namespace TerribleTransit.UI.Runtime
{
    /// <summary>White sprites made once at run time and tinted by the Image that shows them. Nothing is loaded from image files.</summary>
    public static class UiArt
    {
        static readonly Dictionary<long, Sprite> Cache = new Dictionary<long, Sprite>();

        static Sprite Cached(int kind, int a, int b, Func<Sprite> make)
        {
            long key = ((long)kind << 40) | ((long)(uint)a << 20) | (uint)b;
            if (Cache.TryGetValue(key, out var s) && s != null) return s;
            return Cache[key] = make();
        }

        /// <summary>9-slice rounded rectangle.</summary>
        public static Sprite Rounded(int radius) => Cached(1, radius, 0, () =>
        {
            int size = radius * 2 + 4;
            return Make(size, size, (x, y) => UiShapes.RoundedBox(x + 0.5f, y + 0.5f, size, size, radius), Border(radius + 1));
        });

        /// <summary>9-slice rounded outline, <paramref name="thick"/> px.</summary>
        public static Sprite Outline(int radius, int thick) => Cached(2, radius, thick, () =>
        {
            int size = Mathf.Max(radius, thick) * 2 + 4;
            return Make(size, size, (x, y) =>
            {
                float outer = UiShapes.RoundedBox(x + 0.5f, y + 0.5f, size, size, radius);
                int inner = size - thick * 2;
                float hole = x < thick || y < thick || x >= size - thick || y >= size - thick ? 0f
                    : UiShapes.RoundedBox(x - thick + 0.5f, y - thick + 0.5f, inner, inner, Mathf.Max(0, radius - thick));
                return outer * (1f - hole);
            }, Border(Mathf.Max(radius, thick) + 1));
        });

        /// <summary>9-slice blurred rectangle for a soft shadow; the image should be <paramref name="blur"/> px larger than its card on each side.</summary>
        public static Sprite Soft(int radius, int blur) => Cached(3, radius, blur, () =>
        {
            int size = (radius + blur) * 2 + 4; float b = blur;
            return Make(size, size, (x, y) => UiShapes.SoftBox(x + 0.5f, y + 0.5f, size, size, radius, b), Border(radius + blur + 1));
        });

        public static Sprite Disc() => Cached(4, 0, 0, () => Make(128, 128, (x, y) => Mathf.Clamp01(64f - Dist(x, y, 63.5f, 63.5f)), Vector4.zero));

        /// <summary>A ring whose hole has <paramref name="innerPercent"/> of the outer radius. Use Image.Type.Filled for arcs.</summary>
        public static Sprite Ring(int innerPercent) => Cached(5, innerPercent, 0, () => Make(256, 256, (x, y) =>
        {
            float d = Dist(x, y, 127.5f, 127.5f);
            return Mathf.Clamp01(128f - d) * Mathf.Clamp01(d - 128f * innerPercent / 100f);
        }, Vector4.zero));

        /// <summary>One half of a printed ticket: rounded on the outer side, bitten by a quarter circle at the two corners of the tear edge.</summary>
        public static Sprite Ticket(bool stub) => Cached(6, stub ? 1 : 0, 0, () =>
        {
            const int w = 48, h = 48, r = 8, bite = 11;
            return Make(w, h, (x, y) =>
            {
                float fx = x + 0.5f, fy = y + 0.5f;
                float a = UiShapes.RoundedBox(fx, fy, w, h, r);
                float tear = stub ? h : 0f;              // y counts from the bottom: the stub's tear edge is its top
                if ((stub && fy > h - r) || (!stub && fy < r)) a = 1f;     // square corners at the tear before the bite
                a *= Mathf.Clamp01(Dist(fx, fy, 0f, tear) - bite + 0.5f) * Mathf.Clamp01(Dist(fx, fy, w, tear) - bite + 0.5f);
                return a;
            }, new Vector4(bite + 2, bite + 2, bite + 2, bite + 2));
        });

        /// <summary>A dash and a gap, for tiled Image lines (perforations, unbuilt route). <paramref name="vertical"/> runs the dashes downwards.</summary>
        public static Sprite Dash(int dash, int gap, bool vertical) => Cached(7, dash * 256 + gap, vertical ? 1 : 0, () =>
        {
            int n = dash + gap;
            var sprite = Make(vertical ? 4 : n, vertical ? n : 4, (x, y) => (vertical ? y : x) < dash ? 1f : 0f, Vector4.zero);
            sprite.texture.wrapMode = TextureWrapMode.Repeat;
            return sprite;
        });

        /// <summary>Alpha ramp from 1 to 0: to the right when <paramref name="horizontal"/>, else upwards. Stretch it as a scrim.</summary>
        public static Sprite Fade(bool horizontal) => Cached(8, horizontal ? 1 : 0, 0, () =>
            Make(horizontal ? 64 : 4, horizontal ? 4 : 64, (x, y) => { float t = (horizontal ? x : y) / 63f; return 1f - t * t * (3f - 2f * t); }, Vector4.zero));

        public static Sprite Icon(UiIcon icon) => Cached(9, (int)icon, 0, () => Make(96, 96, (x, y) => UiIconShapes.Coverage(icon, x, y, 96), Vector4.zero));

        static float Dist(float x, float y, float cx, float cy) => Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
        static Vector4 Border(int b) => new Vector4(b, b, b, b);

        static Sprite Make(int w, int h, Func<int, int, float> alpha, Vector4 border)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) px[y * w + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(alpha(x, y)) * 255f));
            t.SetPixels32(px); t.Apply(false, true);
            return Sprite.Create(t, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
        }
    }
}
