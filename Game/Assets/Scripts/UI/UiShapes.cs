using System;

namespace TerribleTransit.UI
{
    /// <summary>
    /// G07: the pure maths behind the Toybox Transit interface sprites (no engine types, so EditMode tests can check it).
    /// Rounded boxes, soft shadows and the eight role glyphs are signed-distance shapes; Game/UiStyle turns them into sprites.
    /// Glyph space is -1..1 with y up; coverage is 0 (empty) to 1 (solid).
    /// </summary>
    public static class UiShapes
    {
        public const int GlyphCount = 8;

        /// <summary>Anti-aliased coverage of a signed distance in pixels (negative = inside).</summary>
        public static float Cover(float distancePx) => Clamp01(0.5f - distancePx);

        /// <summary>Coverage of a rounded rectangle texel. x,y are pixel centres; the box fills the whole w x h texture.</summary>
        public static float RoundedBox(float x, float y, int w, int h, float radius)
        {
            float d = BoxDistance(x - w * 0.5f, y - h * 0.5f, w * 0.5f - radius, h * 0.5f - radius, radius);
            return Cover(d);
        }

        /// <summary>Soft shadow: a rounded box (inset by blur) whose edge fades over blur pixels.</summary>
        public static float SoftBox(float x, float y, int w, int h, float radius, float blur)
        {
            float d = BoxDistance(x - w * 0.5f, y - h * 0.5f, w * 0.5f - blur - radius, h * 0.5f - blur - radius, radius);
            float t = Clamp01(0.5f - d / (2f * blur));
            return t * t * (3f - 2f * t);
        }

        static float BoxDistance(float px, float py, float hx, float hy, float r)
        {
            float qx = Math.Abs(px) - hx, qy = Math.Abs(py) - hy;
            float ox = Math.Max(qx, 0f), oy = Math.Max(qy, 0f);
            return (float)Math.Sqrt(ox * ox + oy * oy) + Math.Min(Math.Max(qx, qy), 0f) - r;
        }

        // ------------------------------------------------------------ glyph primitives (distances in glyph units)
        static float Circle(float x, float y, float cx, float cy, float r) => (float)Math.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) - r;
        static float Box(float x, float y, float cx, float cy, float hx, float hy, float round = 0f)
        {
            float qx = Math.Abs(x - cx) - hx + round, qy = Math.Abs(y - cy) - hy + round;
            return (float)Math.Sqrt(Math.Max(qx, 0f) * Math.Max(qx, 0f) + Math.Max(qy, 0f) * Math.Max(qy, 0f)) + Math.Min(Math.Max(qx, qy), 0f) - round;
        }
        static float Segment(float x, float y, float ax, float ay, float bx, float by, float r)
        {
            float pax = x - ax, pay = y - ay, bax = bx - ax, bay = by - ay;
            float h = Clamp01((pax * bax + pay * bay) / (bax * bax + bay * bay));
            float dx = pax - bax * h, dy = pay - bay * h;
            return (float)Math.Sqrt(dx * dx + dy * dy) - r;
        }
        static float Ring(float x, float y, float cx, float cy, float r, float w) => Math.Abs(Circle(x, y, cx, cy, r)) - w;
        static float Union(float a, float b) => Math.Min(a, b);
        static float Cut(float a, float b) => Math.Max(a, -b);
        static float Rot(float x, float y, float deg, out float oy)
        {
            float c = (float)Math.Cos(deg * Math.PI / 180.0), s = (float)Math.Sin(deg * Math.PI / 180.0);
            oy = -s * x + c * y; return c * x + s * y;
        }

        /// <summary>Signed distance of one role glyph in glyph units (negative inside). Index follows ShiftHud.Order.</summary>
        public static float GlyphDistance(int icon, float x, float y)
        {
            switch (icon)
            {
                case 0:   // Driver: steering wheel, rim, hub and three spokes
                {
                    float d = Ring(x, y, 0f, 0f, 0.74f, 0.13f);
                    d = Union(d, Circle(x, y, 0f, 0f, 0.2f));
                    d = Union(d, Segment(x, y, -0.7f, 0f, 0f, 0f, 0.1f));
                    d = Union(d, Segment(x, y, 0.7f, 0f, 0f, 0f, 0.1f));
                    d = Union(d, Segment(x, y, 0f, 0f, 0f, -0.7f, 0.1f));
                    return d;
                }
                case 1:   // Doors: two door leaves with a gap and window slits
                {
                    float d = Union(Box(x, y, -0.4f, 0f, 0.34f, 0.84f, 0.1f), Box(x, y, 0.4f, 0f, 0.34f, 0.84f, 0.1f));
                    d = Cut(d, Box(x, y, -0.4f, 0.28f, 0.14f, 0.3f, 0.05f));
                    d = Cut(d, Box(x, y, 0.4f, 0.28f, 0.14f, 0.3f, 0.05f));
                    return d;
                }
                case 2:   // Conductor: a ticket with side notches and a punched row
                {
                    float d = Box(x, y, 0f, 0f, 0.9f, 0.55f, 0.12f);
                    d = Cut(d, Circle(x, y, -0.9f, 0f, 0.2f)); d = Cut(d, Circle(x, y, 0.9f, 0f, 0.2f));
                    d = Cut(d, Box(x, y, 0f, 0.18f, 0.5f, 0.07f, 0.03f));
                    d = Cut(d, Box(x, y, 0f, -0.1f, 0.34f, 0.07f, 0.03f));
                    d = Cut(d, Circle(x, y, -0.5f, -0.3f, 0.07f)); d = Cut(d, Circle(x, y, -0.25f, -0.3f, 0.07f)); d = Cut(d, Circle(x, y, 0f, -0.3f, 0.07f));
                    return d;
                }
                case 3:   // Mechanic: a cog, eight teeth round a hollow hub
                {
                    float d = Circle(x, y, 0f, 0f, 0.6f);
                    for (int i = 0; i < 4; i++) { float ty; float tx = Rot(x, y, i * 45f, out ty); d = Union(d, Box(tx, ty, 0f, 0f, 0.84f, 0.17f, 0.05f)); }
                    return Cut(d, Circle(x, y, 0f, 0f, 0.26f));
                }
                case 4:   // Entertainer: a music note
                {
                    float d = Circle(x, y, -0.3f, -0.55f, 0.3f);
                    d = Union(d, Box(x, y, -0.04f, 0.1f, 0.09f, 0.76f));
                    d = Union(d, Segment(x, y, -0.04f, 0.78f, 0.5f, 0.38f, 0.12f));
                    return d;
                }
                case 5:   // Navigator: a map pin
                {
                    float d = Circle(x, y, 0f, 0.28f, 0.56f);
                    float tri = TriangleDistance(x, y, -0.5f, 0.0f, 0.5f, 0.0f, 0f, -0.9f);
                    d = Union(d, tri);
                    return Cut(d, Circle(x, y, 0f, 0.28f, 0.2f));
                }
                case 6:   // Roof: a suitcase with a handle, standing on a roof line
                {
                    float d = Box(x, y, 0f, -0.08f, 0.72f, 0.5f, 0.14f);
                    d = Cut(d, Box(x, y, 0f, 0.02f, 0.72f, 0.04f));                          // seam
                    d = Union(d, Cut(Ring(x, y, 0f, 0.44f, 0.26f, 0.07f), Box(x, y, 0f, 0.1f, 1f, 0.3f)));   // handle arch
                    d = Union(d, Box(x, y, 0f, -0.78f, 0.95f, 0.07f, 0.03f));                // roof line
                    return d;
                }
                default:  // Supervisor: a rubber stamp over a printed line
                {
                    float d = Circle(x, y, 0f, 0.62f, 0.26f);
                    d = Union(d, Box(x, y, 0f, 0.1f, 0.14f, 0.3f));
                    d = Union(d, Box(x, y, 0f, -0.2f, 0.62f, 0.2f, 0.08f));
                    d = Union(d, Box(x, y, 0f, -0.66f, 0.78f, 0.09f, 0.04f));
                    return d;
                }
            }
        }

        static float TriangleDistance(float x, float y, float ax, float ay, float bx, float by, float cx, float cy)
        {
            float d = Math.Min(Segment(x, y, ax, ay, bx, by, 0f), Math.Min(Segment(x, y, bx, by, cx, cy, 0f), Segment(x, y, cx, cy, ax, ay, 0f)));
            float s1 = Side(x, y, ax, ay, bx, by), s2 = Side(x, y, bx, by, cx, cy), s3 = Side(x, y, cx, cy, ax, ay);
            bool inside = (s1 >= 0 && s2 >= 0 && s3 >= 0) || (s1 <= 0 && s2 <= 0 && s3 <= 0);
            return inside ? -d : d;
        }
        static float Side(float x, float y, float ax, float ay, float bx, float by) => (bx - ax) * (y - ay) - (by - ay) * (x - ax);

        /// <summary>Coverage of a role glyph texel on a size x size texture (pixel centres, y up), with a margin around the drawing.</summary>
        public static float GlyphCoverage(int icon, int px, int py, int size)
        {
            float u = ((px + 0.5f) / size * 2f - 1f) * 1.08f, v = ((py + 0.5f) / size * 2f - 1f) * 1.08f;
            float pxSize = 2f * 1.08f / size;
            return Cover(GlyphDistance(icon, u, v) / pxSize);
        }

        static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
    }

    /// <summary>The interface-size choice as a plain function, so a test can pin it down: reference resolution divided by the scale.</summary>
    public static class UiLayout
    {
        /// <summary>Panel width that always fits the canvas whatever the interface size, keeping a margin on each side.</summary>
        public static float FitWidth(float wanted, float canvasWidth, float margin) => Math.Min(wanted, Math.Max(0f, canvasWidth - 2f * margin));
        /// <summary>Row height for a list of items inside a panel of height available, never above max.</summary>
        public static float RowStep(int items, float available, float max) => Math.Min(max, available / Math.Max(1, items));
    }
}
