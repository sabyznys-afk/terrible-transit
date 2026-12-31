using System;
using System.Collections.Generic;

namespace TerribleTransit.Sim
{
    /// <summary>A point of the bus's outline that struck something, as shares of its half width (right positive) and half length (forward positive).</summary>
    public readonly struct BusContact
    {
        public readonly float U, W;
        /// <summary>Speed into the surface at this point, metres per second.</summary>
        public readonly float Closing;
        public BusContact(float u, float w, float closing) { U = u; W = w; Closing = closing; }
    }

    /// <summary>
    /// Watches a free-driving bus and turns what its collision reports into zone damage: where the outline met something and how
    /// fast, from the public state of the follower and its world only. Call once every physics step. Pure C#, deterministic.
    /// </summary>
    public sealed class BusImpact
    {
        /// <summary>Seconds without contact after which the next touch is a new hit; a harder push within a hit adds the difference.</summary>
        public const float EpisodeGapSec = 0.6f;
        /// <summary>
        /// Bus speeds in metres per second, PROVISIONAL (assumed, not played). Up to <see cref="ScuffMps"/> (walking pace) a knock only
        /// scuffs, however often it is repeated; glass stays whole under <see cref="GlassMps"/>; under <see cref="BreakMps"/> nothing
        /// breaks off.
        /// </summary>
        public const float ScuffMps = 2.5f, GlassMps = 4f, BreakMps = 5.5f;

        /// <summary>The bus's own speed at the last new or harder hit.</summary>
        public float HitBusMps { get; private set; }

        /// <summary>The most points a zone can be brought to by a knock at this bus speed.</summary>
        public static float CeilingAt(float busMps) =>
            busMps <= ScuffMps ? BusBodyDamage.MediumAt - 1f : busMps <= BreakMps ? BusBodyDamage.HeavyAt - 1f : BusBodyDamage.Max;

        float _speed, _yawRate, _quiet = EpisodeGapSec, _taken;
        int _returns = -1;
        readonly List<BusContact> _contacts = new List<BusContact>();

        /// <summary>The contacts of the last step that touched.</summary>
        public IReadOnlyList<BusContact> Contacts => _contacts;

        /// <summary>Returns the speed into the surface of a new or harder hit this step, else 0.</summary>
        public float Step(float dt, BusRouteFollower bus, BusBodyDamage body)
        {
            if (bus == null || body == null || !(dt > 0f)) return 0f;
            float before = _speed, yaw = _yawRate;
            _speed = bus.SignedSpeedMps; _yawRate = bus.YawRateRadPerSec;
            bool jumped = bus.Returns != _returns; _returns = bus.Returns;
            if (jumped || !bus.FreeRoaming || !bus.EdgeContact || !Find(bus, before, yaw, out float closing, out float along))
            {
                _quiet += dt;
                if (_quiet >= EpisodeGapSec) _taken = 0f;
                return 0f;
            }
            _quiet = 0f;
            float busMps = Math.Abs(before);
            if (along > 1f) Scrape(body, along * dt, busMps);
            if (closing <= _taken + 0.5f || closing <= BusBodyDamage.HarmlessMps) return 0f;
            Apply(body, _contacts, BusBodyDamage.HitPoints(closing) - BusBodyDamage.HitPoints(_taken), busMps);
            HitBusMps = busMps;
            _taken = closing;
            return closing;
        }

        // push the outline on the way it was going until something is in it
        bool Find(BusRouteFollower bus, float speed, float yawRate, out float closing, out float along)
        {
            closing = along = 0f;
            _contacts.Clear();
            if (Math.Abs(speed) < 0.02f) return false;
            var box = bus.Box; var world = bus.Roam;
            for (int step = 1; step <= 14; step++)
            {
                float d = 0.05f * step * Math.Sign(speed);
                var next = new RoamBox(box.X + box.Sin * d, box.Z + box.Cos * d, box.HalfWidth, box.HalfLength, box.Yaw + yawRate * d / speed);
                int across = 8, lengthwise = 40;
                for (int i = 0; i <= across; i++)
                {
                    float x = next.HalfWidth * (2f * i / across - 1f);
                    Touch(world, next, x, next.HalfLength, speed, yawRate, ref closing, ref along);
                    Touch(world, next, x, -next.HalfLength, speed, yawRate, ref closing, ref along);
                }
                for (int i = 1; i < lengthwise; i++)
                {
                    float z = next.HalfLength * (2f * i / lengthwise - 1f);
                    Touch(world, next, next.HalfWidth, z, speed, yawRate, ref closing, ref along);
                    Touch(world, next, -next.HalfWidth, z, speed, yawRate, ref closing, ref along);
                }
                if (_contacts.Count > 0) return true;
            }
            return false;
        }

        void Touch(RoamWorld world, in RoamBox box, float x, float z, float speed, float yawRate, ref float closing, ref float along)
        {
            box.Point(x, z, out float px, out float pz);
            // the point's own velocity: along the bus, plus what the turn adds (right is (cos, -sin))
            float vx = box.Sin * speed + yawRate * (z * box.Cos + x * box.Sin);
            float vz = box.Cos * speed + yawRate * (-z * box.Sin + x * box.Cos);
            float total = (float)Math.Sqrt(vx * vx + vz * vz), into = -1f;
            if (!world.Ground(px, pz)) into = total;              // the edge of the world, or water
            else
                foreach (var s in world.Solids)
                {
                    float dx = px - s.X, dz = pz - s.Z;
                    float u = dx * s.Cos - dz * s.Sin, w = dx * s.Sin + dz * s.Cos;
                    float inU = s.HalfWidth - Math.Abs(u), inW = s.HalfLength - Math.Abs(w);
                    if (inU <= 0f || inW <= 0f) continue;
                    // the face it came in through: the shallowest one
                    float nx, nz;
                    if (inU < inW) { float k = Math.Sign(u); nx = s.Cos * k; nz = -s.Sin * k; }
                    else { float k = Math.Sign(w); nx = s.Sin * k; nz = s.Cos * k; }
                    into = Math.Max(0f, -(vx * nx + vz * nz));
                    break;
                }
            if (into < 0f) return;
            _contacts.Add(new BusContact(x / box.HalfWidth, z / box.HalfLength, into));
            if (into > closing) closing = into;
            along = Math.Max(along, (float)Math.Sqrt(Math.Max(0f, total * total - into * into)));
        }

        /// <summary>
        /// Spreads a hit of <paramref name="points"/> over the zones under the contacts; each zone takes its largest share, no
        /// further than the bus's speed allows (<see cref="CeilingAt"/>).
        /// </summary>
        public static void Apply(BusBodyDamage body, IReadOnlyList<BusContact> contacts, float points, float busMps = float.MaxValue)
        {
            if (!(points > 0f)) return;
            var share = new float[BusBodyDamage.ZoneCount];
            foreach (var c in contacts) Weigh(c, share);
            for (int i = 0; i < share.Length; i++) Raise(body, (BusZone)i, points * share[i], busMps, BusBodyDamage.Max);
            Strike(body, contacts, points, busMps, BusBodyDamage.Max);
        }

        // the windows under the contacts, one by one
        static void Strike(BusBodyDamage body, IReadOnlyList<BusContact> contacts, float points, float busMps, float most)
        {
            var share = new float[BusGlazing.PaneCount];
            foreach (var c in contacts) body.Glazing.Weigh(c, share);
            for (int i = 0; i < share.Length; i++)
                if (share[i] > 0f) body.StrikePane(i, points * share[i], busMps, most);
        }

        static void Raise(BusBodyDamage body, BusZone zone, float points, float busMps, float most)
        {
            if (busMps < GlassMps && (zone == BusZone.Windscreen || zone == BusZone.WindowsLeft || zone == BusZone.WindowsRight)) return;
            float room = Math.Min(most, CeilingAt(busMps)) - body.Points(zone);
            if (points > 0f && room > 0f) body.Add(zone, Math.Min(room, points));
        }

        // dragging along something marks what drags, short of a heavy dent
        void Scrape(BusBodyDamage body, float metres, float busMps)
        {
            var share = new float[BusBodyDamage.ZoneCount];
            foreach (var c in _contacts) Weigh(c, share);
            for (int i = 0; i < share.Length; i++)
                Raise(body, (BusZone)i, metres * BusBodyDamage.ScrapePerMetre * Math.Min(1f, share[i]), busMps, BusBodyDamage.ScrapeCap);
            Strike(body, _contacts, metres * BusBodyDamage.ScrapePerMetre, busMps, BusBodyDamage.ScrapeCap);
        }

        /// <summary>Which zones lie under one contact, and how much of the hit each takes.</summary>
        public static void Weigh(in BusContact c, float[] share)
        {
            bool right = c.U > 0f;
            void Put(BusZone zone, float weight) { if (weight > share[(int)zone]) share[(int)zone] = weight; }
            BusZone Side(BusZone left, BusZone rightZone) => right ? rightZone : left;
            float corner = Math.Abs(c.U);
            if (c.W > 0.985f)                                     // the nose
            {
                Put(BusZone.FrontBumper, 1.2f); Put(BusZone.FrontPanel, 1f); Put(BusZone.Windscreen, 0.6f);
                Put(Side(BusZone.WheelFrontLeft, BusZone.WheelFrontRight), 0.3f);
                if (corner > 0.45f) Put(Side(BusZone.HeadlampLeft, BusZone.HeadlampRight), 1.1f);
                if (corner > 0.9f) Put(Side(BusZone.MirrorLeft, BusZone.MirrorRight), 0.9f);
            }
            else if (c.W < -0.985f)                               // the tail
            {
                Put(BusZone.RearBumper, 1.2f); Put(BusZone.RearBody, 1f);
                Put(Side(BusZone.WheelRearLeft, BusZone.WheelRearRight), 0.25f);
                if (corner > 0.55f) Put(Side(BusZone.TailLampLeft, BusZone.TailLampRight), 1.1f);
            }
            else if (c.W > 0.93f)                                 // a front corner
            {
                Put(BusZone.FrontBumper, 0.8f); Put(Side(BusZone.HeadlampLeft, BusZone.HeadlampRight), 0.8f);
                Put(Side(BusZone.MirrorLeft, BusZone.MirrorRight), 1.1f); Put(Side(BusZone.SideLeft, BusZone.SideRight), 0.5f);
            }
            else if (c.W < -0.93f)                                // a rear corner
            {
                Put(BusZone.RearBumper, 0.8f); Put(Side(BusZone.TailLampLeft, BusZone.TailLampRight), 0.8f);
                Put(Side(BusZone.SideLeft, BusZone.SideRight), 0.5f);
            }
            else                                                  // a flank: axles near 0.6 and -0.63, doors (right) near 0.85 and 0.18
            {
                Put(Side(BusZone.SideLeft, BusZone.SideRight), 1f); Put(Side(BusZone.WindowsLeft, BusZone.WindowsRight), 0.55f);
                if (right && c.W > 0.76f) Put(BusZone.DoorFront, 1.1f);
                if (right && c.W > 0.08f && c.W < 0.28f) Put(BusZone.DoorMiddle, 1.1f);
                if (c.W > 0.48f && c.W < 0.72f) Put(Side(BusZone.WheelFrontLeft, BusZone.WheelFrontRight), 1f);
                if (c.W < -0.5f && c.W > -0.78f) Put(Side(BusZone.WheelRearLeft, BusZone.WheelRearRight), 1f);
            }
        }
    }
}
