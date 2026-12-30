// The solid inside of a bus as a list of simple shapes, built from its layout file: what RagdollWorld turns into colliders and what a
// rider can take hold of. Pure data: no scene objects, so it can be tested in EditMode.
using System;
using System.Collections.Generic;
using TerribleTransit.Crew;
using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>One box or capsule, bus-local, axis aligned.</summary>
    public readonly struct BusShapePart
    {
        public readonly string Name;
        public readonly bool Capsule;
        /// <summary>Centre and full size of the box, or of the box round the capsule.</summary>
        public readonly Vector3 Centre, Size;
        /// <summary>Capsules only: radius, length from end to end of its axis, and which axis (0 x, 1 y, 2 z).</summary>
        public readonly float Radius, Height;
        public readonly int Axis;

        BusShapePart(string name, bool capsule, Vector3 centre, Vector3 size, float radius, float height, int axis)
        { Name = name; Capsule = capsule; Centre = centre; Size = size; Radius = radius; Height = height; Axis = axis; }

        public static BusShapePart Box(string name, float x0, float x1, float y0, float y1, float z0, float z1) =>
            new BusShapePart(name, false, new Vector3((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, (z0 + z1) * 0.5f), new Vector3(x1 - x0, y1 - y0, z1 - z0), 0f, 0f, 1);

        public static BusShapePart Rod(string name, Vector3 centre, float radius, float length, int axis)
        {
            var size = new Vector3(2f * radius, 2f * radius, 2f * radius); size[axis] = Mathf.Max(length, 2f * radius);
            return new BusShapePart(name, true, centre, size, radius, Mathf.Max(length, 2f * radius), axis);
        }

        public Vector3 Min => Centre - Size * 0.5f;
        public Vector3 Max => Centre + Size * 0.5f;
        /// <summary>Whether a bus-local point is inside the shape's box.</summary>
        public bool Contains(Vector3 p)
        {
            var lo = Min; var hi = Max;
            return p.x >= lo.x && p.x <= hi.x && p.y >= lo.y && p.y <= hi.y && p.z >= lo.z && p.z <= hi.z;
        }
    }

    public static class BusInterior
    {
        /// <summary>Thickness of the floor, walls and ceiling slabs: thick, so nothing tunnels through them.</summary>
        public const float Slab = 0.3f;
        /// <summary>Seat cushion top and back thickness (the recipe's passenger seat); back height when the layout gives none.</summary>
        public const float SeatTop = 0.46f, BackThickness = 0.12f, SeatBackHeight = 1.1f;
        /// <summary>How far the door jambs and headers stand proud of the wall into the cabin.</summary>
        public const float JambDepth = 0.06f, JambWidth = 0.08f;
        /// <summary>Cabin height used when the layout names neither a ceiling nor a roof.</summary>
        public const float FallbackHeight = 2.31f;

        public static float CeilingOf(CrewLayout layout) =>
            layout.ceilingY > layout.floorY ? layout.ceilingY : layout.roofY > layout.floorY ? layout.roofY : layout.floorY + FallbackHeight;

        /// <summary>Every shape of this bus. Names: floor, step_*, left, right_*, front, back, ceiling, door_*, jamb_*, header_*, seat_*, back_*, solid_*, pole_*, rail_*.</summary>
        public static List<BusShapePart> Build(CrewLayout layout)
        {
            if (layout == null) throw new ArgumentNullException(nameof(layout));
            var list = new List<BusShapePart>(128);
            float w = layout.halfWidth, l = layout.halfLength, floor = layout.floorY, ceiling = CeilingOf(layout), under = floor - Slab;
            var doors = layout.doors == null ? new CrewLayout.Door[0] : (CrewLayout.Door[])layout.doors.Clone();
            Array.Sort(doors, (a, b) => a.z.CompareTo(b.z));

            // ---- floor: one slab, or (a coach with stairs) a slab that stops short of the step wells and the steps themselves
            var well = layout.stepWell;
            if (well == null) list.Add(BusShapePart.Box("floor", -w - Slab, w + Slab, under, floor, -l - Slab, l + Slab));
            else
            {
                // the same stairs as CrewWorld.CabinFeetY: from the ground at the outer wall face, well.run metres inward
                float outer = w + new CrewTuning().WallThickness * 0.5f, inner = outer - well.run, ground = -Slab;
                list.Add(BusShapePart.Box("floor", -w - Slab, inner, under, floor, -l - Slab, l + Slab));
                float from = -l - Slab;
                foreach (var d in doors)
                {
                    float a = d.z - d.width * 0.5f, b = d.z + d.width * 0.5f;
                    if (a > from) list.Add(BusShapePart.Box("floor_side", inner, w + Slab, under, floor, from, a));
                    float run = well.run / well.risers;
                    for (int k = 0; k < well.risers; k++)
                    {
                        float x1 = outer - run * k, x0 = outer - run * (k + 1), top = floor * k / well.risers;
                        list.Add(BusShapePart.Box("step_" + d.id + "_" + k, x0, k == 0 ? w + Slab : x1, ground, top, a, b));
                    }
                    from = b;
                }
                if (l + Slab > from) list.Add(BusShapePart.Box("floor_side", inner, w + Slab, under, floor, from, l + Slab));
            }

            // ---- shell
            float bottom = well == null ? under : -Slab;
            list.Add(BusShapePart.Box("left", -w - Slab, -w, bottom, ceiling, -l, l));
            float wall = -l;
            foreach (var d in doors)
            {
                float a = d.z - d.width * 0.5f, b = d.z + d.width * 0.5f;
                if (a > wall) list.Add(BusShapePart.Box("right_" + d.id, w, w + Slab, bottom, ceiling, wall, a));
                // the doorway is closed by a slab nobody sees: nobody falls out, open door or not
                list.Add(BusShapePart.Box("door_" + d.id, w, w + Slab, bottom, ceiling, a, b));
                list.Add(BusShapePart.Box("jamb_" + d.id + "_rear", w - JambDepth, w, floor, ceiling, a - JambWidth, a));
                list.Add(BusShapePart.Box("jamb_" + d.id + "_front", w - JambDepth, w, floor, ceiling, b, b + JambWidth));
                float head = floor + (layout.doorHeight > 0f ? layout.doorHeight : 2.1f);
                if (head < ceiling) list.Add(BusShapePart.Box("header_" + d.id, w - JambDepth, w, head, ceiling, a, b));
                wall = b;
            }
            if (l > wall) list.Add(BusShapePart.Box("right_end", w, w + Slab, bottom, ceiling, wall, l));
            list.Add(BusShapePart.Box("front", -w - Slab, w + Slab, bottom, ceiling, l, l + Slab));
            list.Add(BusShapePart.Box("back", -w - Slab, w + Slab, bottom, ceiling, -l - Slab, -l));
            list.Add(BusShapePart.Box("ceiling", -w - Slab, w + Slab, ceiling, ceiling + Slab, -l - Slab, l + Slab));

            // ---- seats: a base and a back each; the driver's too
            float backTop = floor + (layout.seatHeight > SeatTop ? layout.seatHeight : SeatBackHeight);
            float sw = layout.seatWidth > 0f ? layout.seatWidth : 0.44f, sl = layout.seatLength > 0f ? layout.seatLength : 0.5f;
            void Seat(string id, float x, float z)
            {
                list.Add(BusShapePart.Box("seat_" + id, x - sw * 0.5f, x + sw * 0.5f, floor, floor + SeatTop, z - sl * 0.5f, z + sl * 0.5f));
                list.Add(BusShapePart.Box("back_" + id, x - sw * 0.5f, x + sw * 0.5f, floor + SeatTop, backTop, z - sl * 0.5f, z - sl * 0.5f + BackThickness));
            }
            if (layout.seats != null) for (int i = 0; i < layout.seats.Length; i++) Seat(i.ToString(), layout.seats[i].x, layout.seats[i].z);
            if (layout.stations != null) foreach (var s in layout.stations) if (s.id == "Driver") Seat("driver", s.x, s.z);

            // ---- furniture, partitions, consoles: the layout's solids that stand inside the cabin
            if (layout.solids != null)
                foreach (var s in layout.solids)
                    if (s.y - s.h * 0.5f < ceiling && s.y + s.h * 0.5f > floor)
                        list.Add(BusShapePart.Box("solid_" + s.id, s.x - s.w * 0.5f, s.x + s.w * 0.5f, s.y - s.h * 0.5f, s.y + s.h * 0.5f, s.z - s.l * 0.5f, s.z + s.l * 0.5f));

            // ---- poles and rails
            if (layout.poles != null)
                for (int i = 0; i < layout.poles.Length; i++)
                {
                    var p = layout.poles[i];
                    list.Add(BusShapePart.Rod("pole_" + i, new Vector3(p.x, (p.y0 + p.y1) * 0.5f, p.z), p.r, p.y1 - p.y0, 1));
                }
            if (layout.rails != null)
                for (int i = 0; i < layout.rails.Length; i++)
                {
                    var r = layout.rails[i];
                    list.Add(BusShapePart.Rod("rail_" + i, new Vector3(r.x, r.y, (r.z0 + r.z1) * 0.5f), r.r, r.z1 - r.z0, 2));
                }
            return list;
        }

        // ---- what a standing rider can take hold of

        /// <summary>Shoulder height above the floor, and how far to the side a pole or a rail can be and still be held (assumed, toy figures).</summary>
        public const float ShoulderHeight = 1.35f, PoleReach = 0.5f, RailReach = 0.3f, RailAbove = 0.6f, PoleGripHeight = 1.25f;

        /// <summary>
        /// The pole or rail somebody standing at (x, z) can hold, and where the hand goes (bus-local). A pole is preferred to a rail.
        /// <see cref="RiderSupport.None"/> when nothing is in reach.
        /// </summary>
        public static RiderSupport Handhold(CrewLayout layout, float x, float z, out Vector3 grip)
        {
            grip = default;
            if (layout == null) return RiderSupport.None;
            float shoulder = layout.floorY + ShoulderHeight, best = PoleReach * PoleReach;
            var found = RiderSupport.None;
            if (layout.poles != null)
                foreach (var p in layout.poles)
                {
                    if (p.y0 > shoulder || p.y1 < shoulder) continue;
                    float d = (p.x - x) * (p.x - x) + (p.z - z) * (p.z - z);
                    if (d > best) continue;
                    best = d; found = RiderSupport.Pole; grip = new Vector3(p.x, layout.floorY + PoleGripHeight, p.z);
                }
            if (found != RiderSupport.None || layout.rails == null) return found;
            float near = RailReach;
            foreach (var r in layout.rails)
            {
                if (r.y < shoulder - RailAbove || r.y > shoulder + RailAbove || z < r.z0 || z > r.z1) continue;
                float d = Mathf.Abs(r.x - x);
                if (d > near) continue;
                near = d; found = RiderSupport.Rail; grip = new Vector3(r.x, r.y, z);
            }
            return found;
        }
    }
}
