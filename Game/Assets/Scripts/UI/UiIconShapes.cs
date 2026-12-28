using System;

namespace TerribleTransit.UI
{
    /// <summary>The interface icons. Drawn from shapes at run time (no image files), flat and one colour, on a 24-unit grid.</summary>
    public enum UiIcon
    {
        Bus, Pin, Clock, People, Person, Health, Wrench, Coin, Star, StarOutline, Check, Lock, Play, Gear, Speaker, Gamepad,
        Access, Warning, Info, Signal, Door, Left, Right, Up, Down, Cross, Ticket, Flag, Moon, Route, Power, Home
    }

    /// <summary>Signed distance shapes of <see cref="UiIcon"/>; engine-free so that EditMode tests can check them.</summary>
    public static class UiIconShapes
    {
        /// <summary>Coverage 0..1 of pixel (x, y) of an icon drawn <paramref name="size"/> px square; y counts from the bottom.</summary>
        public static float Coverage(UiIcon icon, int x, int y, int size)
        {
            float unit = 24f / size;
            float px = (x + 0.5f) * unit, py = (size - y - 0.5f) * unit;          // the shapes below count y downwards
            float d = Distance(icon, px, py);
            return Clamp01(0.5f - d / unit);
        }

        static float Distance(UiIcon icon, float x, float y)
        {
            switch (icon)
            {
                case UiIcon.Bus:
                {
                    float body = Box(x, y, 12, 11.5f, 8.5f, 8.5f, 2.5f);
                    float glass = Min(Box(x, y, 8.6f, 9, 2.6f, 2.8f, 0.6f), Box(x, y, 15.4f, 9, 2.6f, 2.8f, 0.6f));
                    float lamps = Min(Circle(x, y, 7.4f, 16, 1.3f), Circle(x, y, 16.6f, 16, 1.3f));
                    float wheels = Min(Box(x, y, 7, 20.5f, 1.6f, 1.6f, 0.8f), Box(x, y, 17, 20.5f, 1.6f, 1.6f, 0.8f));
                    return Min(Cut(Cut(body, glass), lamps), wheels);
                }
                case UiIcon.Pin:
                {
                    float head = Circle(x, y, 12, 9.5f, 7f);
                    float tail = Polygon(x, y, 5.9f, 13f, 18.1f, 13f, 12f, 22.5f);
                    return Cut(Min(head, tail), Circle(x, y, 12, 9.5f, 2.8f));
                }
                case UiIcon.Clock:
                    return Min(Ring(x, y, 12, 12, 9, 2.2f), Min(Line(x, y, 12, 12, 12, 7, 2.2f), Line(x, y, 12, 12, 15.5f, 14, 2.2f)));
                case UiIcon.Person:
                    return Min(Circle(x, y, 12, 7, 4.2f), Cut(Box(x, y, 12, 19.5f, 7.5f, 6.5f, 6f), Box(x, y, 12, 26, 12, 4.5f, 0)));
                case UiIcon.People:
                {
                    float one = Min(Circle(x, y, 8.5f, 8, 3.6f), Cut(Box(x, y, 8.5f, 19, 6, 6, 5.5f), Box(x, y, 8.5f, 24.5f, 9, 4, 0)));
                    float two = Min(Circle(x, y, 17, 9, 2.8f), Cut(Box(x, y, 17.5f, 19, 4.8f, 4.8f, 4.4f), Box(x, y, 17.5f, 23.5f, 9, 3, 0)));
                    return Min(one, Cut(two, one - 1.4f));
                }
                case UiIcon.Health:
                {
                    float cross = Min(Box(x, y, 12, 12, 2.2f, 6, 0.5f), Box(x, y, 12, 12, 6, 2.2f, 0.5f));
                    return Cut(Box(x, y, 12, 12, 9.5f, 9.5f, 4), cross);
                }
                case UiIcon.Wrench:
                {
                    float head = Cut(Circle(x, y, 16, 8, 6f), Polygon(x, y, 15f, 9.5f, 17.5f, 0f, 24f, 6.5f, 14.5f, 9f));
                    head = Cut(Circle(x, y, 16, 8, 6f), Line(x, y, 16, 8, 23, 1, 5f));
                    return Min(head, Line(x, y, 5, 19, 14, 10, 4.2f));
                }
                case UiIcon.Coin:
                    return Min(Ring(x, y, 12, 12, 9, 2.2f), Box(x, y, 12, 12, 1.6f, 4.5f, 1.2f));
                case UiIcon.Star: return Star(x, y);
                case UiIcon.StarOutline: return Math.Abs(Star(x, y) + 0.8f) - 0.9f;
                case UiIcon.Check:
                    return Min(Line(x, y, 5, 12.5f, 10, 17.5f, 3f), Line(x, y, 10, 17.5f, 19.5f, 7, 3f));
                case UiIcon.Lock:
                {
                    float shackle = Cut(Ring(x, y, 12, 9.5f, 4.5f, 2.4f), Box(x, y, 12, 17, 9, 6, 0));
                    float legs = Min(Box(x, y, 7.5f, 10.5f, 1.2f, 1.5f, 0), Box(x, y, 16.5f, 10.5f, 1.2f, 1.5f, 0));
                    float body = Cut(Box(x, y, 12, 16, 7.5f, 5.5f, 1.6f), Circle(x, y, 12, 16, 1.7f));
                    return Min(body, Min(shackle, legs));
                }
                case UiIcon.Play: return Polygon(x, y, 7f, 4.5f, 20f, 12f, 7f, 19.5f);
                case UiIcon.Gear:
                {
                    float d = Circle(x, y, 12, 12, 7.2f);
                    for (int i = 0; i < 8; i++)
                    {
                        float a = i * (float)Math.PI / 4f, cos = (float)Math.Cos(a), sin = (float)Math.Sin(a);
                        d = Min(d, Line(x, y, 12 + cos * 6f, 12 + sin * 6f, 12 + cos * 9f, 12 + sin * 9f, 3.4f));
                    }
                    return Cut(d, Circle(x, y, 12, 12, 3.2f));
                }
                case UiIcon.Speaker:
                {
                    float horn = Min(Box(x, y, 6, 12, 2.5f, 3.5f, 0.6f), Polygon(x, y, 6f, 8.5f, 13f, 3.5f, 13f, 20.5f, 6f, 15.5f));
                    float wave = Math.Max(Ring(x, y, 12, 12, 7.5f, 2f), 15.5f - x);
                    return Min(horn, wave);
                }
                case UiIcon.Gamepad:
                {
                    float body = Box(x, y, 12, 12.5f, 10, 6, 5.5f);
                    float cross = Min(Box(x, y, 7.5f, 12, 0.9f, 2.7f, 0.2f), Box(x, y, 7.5f, 12, 2.7f, 0.9f, 0.2f));
                    float keys = Min(Circle(x, y, 16, 10.8f, 1.3f), Circle(x, y, 17.8f, 13.6f, 1.3f));
                    return Cut(Cut(body, cross), keys);
                }
                case UiIcon.Access:
                {
                    float head = Circle(x, y, 12, 5, 2.4f);
                    float arms = Line(x, y, 4.5f, 9, 19.5f, 9, 2.4f), body = Line(x, y, 12, 9, 12, 14, 2.8f);
                    float legs = Min(Line(x, y, 12, 14, 8, 21, 2.4f), Line(x, y, 12, 14, 16, 21, 2.4f));
                    return Min(head, Min(arms, Min(body, legs)));
                }
                case UiIcon.Warning:
                {
                    float tri = Polygon(x, y, 12f, 2.5f, 22.5f, 20.5f, 1.5f, 20.5f) - 0.8f;
                    float mark = Min(Line(x, y, 12, 9, 12, 14, 2.4f), Circle(x, y, 12, 17.6f, 1.4f));
                    return Cut(tri, mark);
                }
                case UiIcon.Info:
                    return Min(Ring(x, y, 12, 12, 9, 2.2f), Min(Line(x, y, 12, 11.5f, 12, 16.5f, 2.6f), Circle(x, y, 12, 7.6f, 1.5f)));
                case UiIcon.Signal:
                    return Min(Box(x, y, 6, 17.5f, 1.8f, 3, 0.6f), Min(Box(x, y, 12, 14.5f, 1.8f, 6, 0.6f), Box(x, y, 18, 11.5f, 1.8f, 9, 0.6f)));
                case UiIcon.Door:
                {
                    float frame = Box(x, y, 12, 12, 8, 10, 1.5f);
                    float panes = Min(Box(x, y, 8.6f, 9.5f, 2.2f, 4.5f, 0.4f), Box(x, y, 15.4f, 9.5f, 2.2f, 4.5f, 0.4f));
                    return Cut(Cut(frame, panes), Box(x, y, 12, 14, 0.5f, 9, 0));
                }
                case UiIcon.Left: return Min(Line(x, y, 15, 5, 8, 12, 3f), Line(x, y, 8, 12, 15, 19, 3f));
                case UiIcon.Right: return Min(Line(x, y, 9, 5, 16, 12, 3f), Line(x, y, 16, 12, 9, 19, 3f));
                case UiIcon.Up: return Min(Line(x, y, 5, 15, 12, 8, 3f), Line(x, y, 12, 8, 19, 15, 3f));
                case UiIcon.Down: return Min(Line(x, y, 5, 9, 12, 16, 3f), Line(x, y, 12, 16, 19, 9, 3f));
                case UiIcon.Cross: return Min(Line(x, y, 6, 6, 18, 18, 3f), Line(x, y, 18, 6, 6, 18, 3f));
                case UiIcon.Ticket:
                {
                    float card = Box(x, y, 12, 12, 10, 6.5f, 1.5f);
                    float bites = Min(Circle(x, y, 2, 12, 2.2f), Circle(x, y, 22, 12, 2.2f));
                    float tear = Min(Box(x, y, 15, 8.5f, 0.6f, 1, 0), Min(Box(x, y, 15, 12, 0.6f, 1, 0), Box(x, y, 15, 15.5f, 0.6f, 1, 0)));
                    return Cut(Cut(card, bites), tear);
                }
                case UiIcon.Flag:
                    return Min(Line(x, y, 5.5f, 3, 5.5f, 21.5f, 2.2f), Polygon(x, y, 6.5f, 3.5f, 20f, 3.5f, 16.5f, 8f, 20f, 12.5f, 6.5f, 12.5f));
                case UiIcon.Moon: return Cut(Circle(x, y, 11.5f, 12, 9f), Circle(x, y, 16.5f, 8.5f, 8f));
                case UiIcon.Route:
                {
                    float ends = Min(Ring(x, y, 6, 18, 3, 2f), Ring(x, y, 18, 6, 3, 2f));
                    float line = Min(Line(x, y, 9, 18, 13, 18, 2.4f), Min(Line(x, y, 13, 18, 13, 6, 2.4f), Line(x, y, 13, 6, 15, 6, 2.4f)));
                    return Min(ends, line);
                }
                case UiIcon.Power:
                {
                    float ring = Cut(Ring(x, y, 12, 13, 8, 2.6f), Box(x, y, 12, 4, 3.6f, 5, 0));
                    return Min(ring, Line(x, y, 12, 3, 12, 11.5f, 2.6f));
                }
                case UiIcon.Home:
                {
                    float roof = Polygon(x, y, 12f, 2.5f, 22.5f, 12f, 1.5f, 12f);
                    float walls = Box(x, y, 12, 16, 7, 5.5f, 0.8f);
                    return Cut(Min(roof, walls), Box(x, y, 12, 18.5f, 2.2f, 3.5f, 0.3f));
                }
            }
            return 100f;
        }

        static float Star(float x, float y)
        {
            Span<float> p = stackalloc float[20];
            for (int i = 0; i < 10; i++)
            {
                float a = -(float)Math.PI / 2f + i * (float)Math.PI / 5f, r = (i & 1) == 0 ? 10.5f : 4.7f;
                p[i * 2] = 12f + (float)Math.Cos(a) * r; p[i * 2 + 1] = 12.8f + (float)Math.Sin(a) * r;
            }
            return Polygon(x, y, p);
        }

        // ------------------------------------------------------------ primitives (signed distance, negative inside)
        static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
        static float Min(float a, float b) => a < b ? a : b;
        static float Cut(float shape, float hole) => Math.Max(shape, -hole);
        static float Length(float x, float y) => (float)Math.Sqrt(x * x + y * y);
        static float Circle(float x, float y, float cx, float cy, float r) => Length(x - cx, y - cy) - r;
        static float Ring(float x, float y, float cx, float cy, float r, float thick) => Math.Abs(Length(x - cx, y - cy) - r) - thick * 0.5f;

        static float Box(float x, float y, float cx, float cy, float hw, float hh, float r)
        {
            float dx = Math.Abs(x - cx) - (hw - r), dy = Math.Abs(y - cy) - (hh - r);
            return Length(Math.Max(dx, 0f), Math.Max(dy, 0f)) + Math.Min(Math.Max(dx, dy), 0f) - r;
        }

        static float Line(float x, float y, float ax, float ay, float bx, float by, float thick)
        {
            float px = x - ax, py = y - ay, vx = bx - ax, vy = by - ay;
            float h = Clamp01((px * vx + py * vy) / (vx * vx + vy * vy));
            return Length(px - vx * h, py - vy * h) - thick * 0.5f;
        }

        static float Polygon(float x, float y, params float[] p) => Polygon(x, y, (ReadOnlySpan<float>)p);

        static float Polygon(float x, float y, ReadOnlySpan<float> p)
        {
            int n = p.Length / 2;
            float best = float.MaxValue; bool inside = false;
            for (int i = 0, j = n - 1; i < n; j = i++)
            {
                float ix = p[i * 2], iy = p[i * 2 + 1], jx = p[j * 2], jy = p[j * 2 + 1];
                float ex = jx - ix, ey = jy - iy, wx = x - ix, wy = y - iy;
                float h = Clamp01((wx * ex + wy * ey) / (ex * ex + ey * ey));
                float bx = wx - ex * h, by = wy - ey * h;
                best = Math.Min(best, bx * bx + by * by);
                if ((iy > y) != (jy > y) && x < ex * (y - iy) / ey + ix) inside = !inside;
            }
            float d = (float)Math.Sqrt(best);
            return inside ? -d : d;
        }
    }
}
