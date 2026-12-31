using System;

namespace TerribleTransit.Glass
{
    /// <summary>The engine-free half of the glass: whether a vehicle reaches a pane, and how a fragment falls. Modelled.</summary>
    public static class GlassMath
    {
        /// <summary>A rectangle on the ground: centre, direction of its length, half length and half width, metres.</summary>
        public readonly struct Rect
        {
            public readonly float X, Z, Fx, Fz, HalfLength, HalfWidth;

            public Rect(float x, float z, float fx, float fz, float halfLength, float halfWidth)
            {
                float n = (float)Math.Sqrt(fx * fx + fz * fz);
                X = x; Z = z; Fx = n > 1e-5f ? fx / n : 0f; Fz = n > 1e-5f ? fz / n : 1f;
                HalfLength = halfLength; HalfWidth = halfWidth;
            }
        }

        /// <summary>Whether two rectangles come within <paramref name="margin"/> of each other (separating axes).</summary>
        public static bool Overlap(in Rect a, in Rect b, float margin)
        {
            return !Apart(a, b, a.Fx, a.Fz, margin) && !Apart(a, b, -a.Fz, a.Fx, margin)
                && !Apart(a, b, b.Fx, b.Fz, margin) && !Apart(a, b, -b.Fz, b.Fx, margin);
        }

        static bool Apart(in Rect a, in Rect b, float ax, float az, float margin) =>
            Math.Abs((b.X - a.X) * ax + (b.Z - a.Z) * az) > Reach(a, ax, az) + Reach(b, ax, az) + margin;

        static float Reach(in Rect r, float ax, float az) =>
            r.HalfLength * Math.Abs(r.Fx * ax + r.Fz * az) + r.HalfWidth * Math.Abs(r.Fx * az - r.Fz * ax);
    }

    /// <summary>One piece of broken glass falling, bouncing and coming to rest on flat ground.</summary>
    public struct Fragment
    {
        public const float Gravity = 9.81f, Bounce = 0.25f, Friction = 0.55f, RestSpeed = 0.4f;
        public float X, Y, Z, Vx, Vy, Vz;
        public bool Resting;

        /// <summary>Keeps a fragment between walls about the origin (a bus's cabin, in its own frame).</summary>
        public void KeepIn(float halfX, float halfZ)
        {
            if (Math.Abs(X) > halfX) { X = Math.Sign(X) * halfX; Vx = -Vx * Bounce; }
            if (Math.Abs(Z) > halfZ) { Z = Math.Sign(Z) * halfZ; Vz = -Vz * Bounce; }
        }

        public void Step(float dt, float groundY)
        {
            if (Resting) return;
            Vy -= Gravity * dt;
            X += Vx * dt; Y += Vy * dt; Z += Vz * dt;
            if (Y > groundY) return;
            Y = groundY;
            if (Vy < 0f) Vy = -Vy * Bounce;
            Vx *= Friction; Vz *= Friction;
            if (Vy < RestSpeed && Vx * Vx + Vz * Vz < RestSpeed * RestSpeed) { Resting = true; Vx = Vy = Vz = 0f; }
        }
    }

    /// <summary>How big a fragment of this age is drawn: full, shrinking away over its last second, then gone. A lifetime of 0 has no end.</summary>
    public static class Fade
    {
        public static float At(float age, float lifetime) =>
            !(lifetime > 0f) || age <= lifetime - 1f ? 1f : age >= lifetime ? 0f : lifetime - age;
    }

    /// <summary>Which slot of a fixed pool the next fragment takes: a free one first, then the oldest.</summary>
    public sealed class Ring
    {
        int _next;
        public readonly int Size;
        public int Used { get; private set; }
        public Ring(int size) { Size = Math.Max(1, size); }

        public int Take()
        {
            int slot = _next;
            _next = (_next + 1) % Size;
            if (Used < Size) Used++;
            return slot;
        }

        public void Reset() { _next = 0; Used = 0; }
    }
}
