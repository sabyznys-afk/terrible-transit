using System.Collections.Generic;
using TerribleTransit.Crew;

namespace TerribleTransit.Game
{
    /// <summary>
    /// Suitcases lying in the aisle that a walking crew member can pick up, carry, put down and throw. They obey the bus: braking
    /// slides them forward, a corner pushes them sideways, and walls stop them. Pure logic over <see cref="CrewWorld"/> (no engine
    /// objects), so the same rules run on a host and in tests.
    /// STOWING: the back end of the aisle is the luggage bay. A case put down or thrown into it is held there (it neither slides
    /// nor knocks anybody) until picked up again, and every case stowed at the end of the shift pays a tip.
    /// MULTIPLAYER: the host owns the bags. A client sends GrabIntent / ThrowIntent (CrewLink) and is sent the whole list twenty times a
    /// second (BagState, <see cref="Encode"/> / <see cref="Decode"/>); it never steps them itself, so a bag shows up to a tenth of a
    /// second late on a client.
    /// </summary>
    public sealed class LooseBags
    {
        public sealed class Bag
        {
            public int Id; public float X, Z, Y, VX, VZ, VY;
            /// <summary>The player carrying it, or 0.</summary>
            public ulong Carrier;
            public bool Airborne;
            /// <summary>Put into the luggage bay by a crew member: held there. Host and solo only (a client goes by the place).</summary>
            public bool Stowed;
        }

        /// <summary>Length of the luggage bay from the back end of the walkable floor, metres, and the tip per stowed case. UNPLAYED.</summary>
        public const float BayLengthM = 1.2f;
        public const int TipPerCase = 10;
        /// <summary>The luggage bay on the cabin floor, bus-local.</summary>
        public float BayBackZ { get; private set; }
        public float BayFrontZ => BayBackZ + BayLengthM;
        public float BayMinX { get; private set; }
        public float BayMaxX { get; private set; }
        public bool InBay(float x, float z) => z >= BayBackZ - 0.05f && z <= BayFrontZ && x >= BayMinX - 0.05f && x <= BayMaxX + 0.05f;
        public int StowedCount { get { int n = 0; foreach (var b in _bags) if (b.Stowed) n++; return n; } }

        // the bay is wherever this bus's floor ends at the back: found by looking, so every layout has one
        void FindBay()
        {
            if (_world == null) { BayMinX = 1f; BayMaxX = -1f; return; }       // state only, no floor: nothing is in the bay
            float hw = _world.Layout.halfWidth, hl = _world.Layout.halfLength;
            BayBackZ = -hl; BayMinX = -hw; BayMaxX = hw;
            bool found = false;
            for (float z = -hl; z <= 0f && !(found && z > BayFrontZ); z += 0.05f)
                for (float x = -hw; x <= hw; x += 0.05f)
                {
                    if (!_world.IsWalkable(CrewLevel.Cabin, x, z, CrewDoors.Moving)) continue;
                    if (!found) { found = true; BayBackZ = z; BayMinX = BayMaxX = x; }
                    BayMinX = System.Math.Min(BayMinX, x); BayMaxX = System.Math.Max(BayMaxX, x);
                }
        }

        public const float GrabRadius = 1.1f, CarryHeight = 1.0f, RestHeight = 0.15f;
        /// <summary>Deceleration of a bag sliding on the floor, m/s2. A bus pushing harder than this makes it slide (about 0.25 g).</summary>
        public const float Friction = 2.5f;
        public const float Gravity = 9.81f, ThrowSpeed = 7f, ThrowLift = 2.6f, DropAhead = 0.6f, MaxSlide = 8f;

        /// <summary>A free bag at least this fast (m/s) knocks into whoever it meets: a throw, or a hard brake that had time to build up speed.</summary>
        public const float KnockSpeed = 3f, KnockReach = 0.45f, KnockHeight = 1.7f;

        /// <summary>Is this bag flying or sliding into somebody standing at (x, z) on the cabin floor? Only on the way towards them, not away.</summary>
        public static bool Strikes(Bag b, float x, float z)
        {
            if (b.Carrier != 0 || b.Y > KnockHeight || b.VX * b.VX + b.VZ * b.VZ < KnockSpeed * KnockSpeed) return false;
            float dx = x - b.X, dz = z - b.Z;
            return dx * dx + dz * dz <= KnockReach * KnockReach && dx * b.VX + dz * b.VZ > 0f;
        }

        /// <summary>The bag bounces off what it hit and loses most of its speed, so one flight cannot hit the same person twice.</summary>
        public static void Rebound(Bag b) { b.VX *= -0.25f; b.VZ *= -0.25f; }

        readonly CrewWorld _world;
        readonly List<Bag> _bags = new List<Bag>();
        int _nextId = 1;

        public LooseBags(CrewWorld world) { _world = world; FindBay(); }
        public IReadOnlyList<Bag> All => _bags;
        /// <summary>Counts every time a thrown bag has come down (the game plays a thud for each).</summary>
        public int Landings { get; private set; }

        public Bag Spawn(float x, float z)
        {
            var b = new Bag { Id = _nextId++, X = x, Z = z, Y = RestHeight };
            _bags.Add(b); return b;
        }

        public void Clear() { _bags.Clear(); }

        /// <summary>A resumed shift: these cases were already put away, so they lie in the bay again. Unknown ids are ignored.</summary>
        public void Restow(IEnumerable<int> ids)
        {
            int put = 0;
            foreach (int id in ids)
                foreach (var b in _bags)
                    if (b.Id == id)
                    {
                        // side by side, three to a row, so that two cases are seen as two
                        b.X = BayMinX + (BayMaxX - BayMinX) * (put % 3 + 0.5f) / 3f; b.Z = BayBackZ + 0.2f + (put / 3 % 3) * 0.4f; b.Y = RestHeight;
                        put++;
                        b.Carrier = 0; b.VX = b.VZ = b.VY = 0f; b.Airborne = false; b.Stowed = true;
                    }
        }

        public const int MaxReplicated = 32;

        /// <summary>The whole list for a client: count, then per bag id, x, y, z, carrier, airborne.</summary>
        public byte[] Encode()
        {
            var w = new TerribleTransit.Net.ByteWriter();
            int n = System.Math.Min(_bags.Count, MaxReplicated); w.U8((byte)n);
            for (int i = 0; i < n; i++) { var b = _bags[i]; w.I32(b.Id); w.F32(b.X); w.F32(b.Y); w.F32(b.Z); w.U64(b.Carrier); w.U8((byte)(b.Airborne ? 1 : 0)); }
            return w.ToArray();
        }

        /// <summary>Client: replace the list with the host's. False (nothing changes) for a damaged message. Bags keep their objects by id.</summary>
        public bool Decode(byte[] data)
        {
            var r = new TerribleTransit.Net.ByteReader(data);
            int n = r.U8(); if (n > MaxReplicated) return false;
            var got = new Bag[n]; var flags = new bool[n];
            for (int i = 0; i < n; i++)
            {
                var b = new Bag { Id = r.I32(), X = r.F32(), Y = r.F32(), Z = r.F32(), Carrier = r.U64() }; flags[i] = r.U8() != 0;
                if (float.IsNaN(b.X + b.Y + b.Z) || float.IsInfinity(b.X + b.Y + b.Z)) return false;
                got[i] = b;
            }
            if (!r.Ok || !r.AtEnd) return false;
            for (int i = 0; i < n; i++)
            {
                Bag mine = null; foreach (var b in _bags) if (b.Id == got[i].Id) { mine = b; break; }
                if (mine == null) { mine = new Bag { Id = got[i].Id }; _bags.Add(mine); }
                mine.X = got[i].X; mine.Y = got[i].Y; mine.Z = got[i].Z; mine.Carrier = got[i].Carrier; mine.Airborne = flags[i]; mine.VX = mine.VZ = mine.VY = 0f;
            }
            _bags.RemoveAll(b => { foreach (var g in got) if (g.Id == b.Id) return false; return true; });
            return true;
        }
        public Bag Carrying(ulong player) { foreach (var b in _bags) if (b.Carrier == player) return b; return null; }

        /// <summary>A case in hand, or one near enough to pick up.</summary>
        public bool AnyFor(ulong player, in CrewState at) => Carrying(player) != null || Nearest(at) != null;

        Bag Nearest(in CrewState at)
        {
            if (at.Level != CrewLevel.Cabin) return null;
            Bag best = null; float bestD = GrabRadius * GrabRadius;
            foreach (var b in _bags)
            {
                if (b.Carrier != 0 || b.Airborne) continue;
                float dx = b.X - at.X, dz = b.Z - at.Z, d = dx * dx + dz * dz;
                if (d <= bestD) { bestD = d; best = b; }
            }
            return best;
        }

        /// <summary>Pick up the nearest bag within reach. False when the hands are full or nothing is near.</summary>
        public bool Grab(ulong player, in CrewState at)
        {
            if (Carrying(player) != null) return false;
            var best = Nearest(at);
            if (best == null) return false;
            best.Carrier = player; best.VX = best.VZ = best.VY = 0f; best.Stowed = false; return true;
        }

        /// <summary>Put the carried bag down just ahead (or where the carrier stands when ahead is a wall).</summary>
        public bool Drop(ulong player, in CrewState at, float yawDegrees, in CrewDoors doors)
        {
            var b = Carrying(player); if (b == null || at.Level != CrewLevel.Cabin) return false;       // no bags up the ladder
            Direction(yawDegrees, out float dx, out float dz);
            float x = at.X + dx * DropAhead, z = at.Z + dz * DropAhead;
            if (!_world.IsWalkable(CrewLevel.Cabin, x, z, doors)) { x = at.X; z = at.Z; }
            b.Carrier = 0; b.X = x; b.Z = z; b.Y = RestHeight; b.VX = b.VZ = b.VY = 0f; b.Airborne = false; b.Stowed = InBay(x, z); return true;
        }

        /// <summary>Throw the carried bag the way the carrier faces. It keeps the carrier's own speed in the bus out of it (the bus is the frame).</summary>
        public bool Throw(ulong player, in CrewState at, float yawDegrees)
        {
            var b = Carrying(player); if (b == null || at.Level != CrewLevel.Cabin) return false;
            Direction(yawDegrees, out float dx, out float dz);
            b.Carrier = 0; b.X = at.X; b.Z = at.Z; b.Y = CarryHeight; b.VX = dx * ThrowSpeed; b.VZ = dz * ThrowSpeed; b.VY = ThrowLift; b.Airborne = true; return true;
        }

        static void Direction(float yawDegrees, out float dx, out float dz)
        {
            float r = yawDegrees * 0.0174532925f; dx = (float)System.Math.Sin(r); dz = (float)System.Math.Cos(r);
        }

        /// <summary>Advance the bags. <paramref name="carrierAt"/> says where a carrying player stands.</summary>
        public void Step(float dt, float busAccelX, float busAccelZ, in CrewDoors doors, System.Func<ulong, (bool found, float x, float z)> carrierAt)
        {
            if (!(dt > 0f)) return;
            if (dt > 0.05f) dt = 0.05f;
            foreach (var b in _bags)
            {
                if (b.Carrier != 0)
                {
                    var p = carrierAt(b.Carrier);
                    if (!p.found) { b.Carrier = 0; b.Y = RestHeight; b.VX = b.VZ = b.VY = 0f; b.Airborne = false; }     // the carrier left: the bag drops where it was
                    else { b.X = p.x; b.Z = p.z; b.Y = CarryHeight; }
                    if (b.Carrier != 0) continue;
                }
                if (b.Airborne)
                {
                    b.VY -= Gravity * dt; b.Y += b.VY * dt;
                    Move(b, b.VX * dt, b.VZ * dt, doors, bounce: true);
                    if (b.Y <= RestHeight)
                    {
                        b.Y = RestHeight; b.Airborne = false; b.VX *= 0.5f; b.VZ *= 0.5f; b.VY = 0f; Landings++;
                        if (InBay(b.X, b.Z)) { b.Stowed = true; b.VX = b.VZ = 0f; }
                    }
                    continue;
                }
                if (b.Stowed) continue;                                  // in the bay: held
                // on the floor: the bus pulls the floor from under it (inertia), sliding friction brings it to rest
                float ax = -busAccelX, az = -busAccelZ, speed = (float)System.Math.Sqrt(b.VX * b.VX + b.VZ * b.VZ);
                float push = (float)System.Math.Sqrt(ax * ax + az * az);
                if (speed < 0.02f && push <= Friction) { b.VX = b.VZ = 0f; continue; }          // stuck by friction
                b.VX += ax * dt; b.VZ += az * dt;
                speed = (float)System.Math.Sqrt(b.VX * b.VX + b.VZ * b.VZ);
                if (speed > 0f)
                {
                    float slow = System.Math.Min(speed, Friction * dt);
                    b.VX -= b.VX / speed * slow; b.VZ -= b.VZ / speed * slow;
                    float cap = MaxSlide / System.Math.Max(MaxSlide, speed); b.VX *= cap; b.VZ *= cap;
                }
                Move(b, b.VX * dt, b.VZ * dt, doors, bounce: false);
            }
        }

        void Move(Bag b, float dx, float dz, in CrewDoors doors, bool bounce)
        {
            if (_world.IsWalkable(CrewLevel.Cabin, b.X + dx, b.Z + dz, doors)) { b.X += dx; b.Z += dz; return; }
            // slide along a wall on whichever axis is free, otherwise stop (or bounce back a little in the air)
            bool freeX = _world.IsWalkable(CrewLevel.Cabin, b.X + dx, b.Z, doors), freeZ = _world.IsWalkable(CrewLevel.Cabin, b.X, b.Z + dz, doors);
            if (freeX) b.X += dx; else b.VX = bounce ? -b.VX * 0.3f : 0f;
            if (freeZ) b.Z += dz; else b.VZ = bounce ? -b.VZ * 0.3f : 0f;
        }
    }
}
