using System;
using TerribleTransit.Sim;

namespace TerribleTransit.Fleet
{
    /// <summary>
    /// Where the rear section of an articulated bus is. The front section is the pose the driving model already computes
    /// (position and heading of its reference point); the rear follows it like a trailer: its axle is pulled towards the joint
    /// and cannot move sideways. Yaw in radians, atan2(x, z), as in <see cref="RoamBox"/>. Pure C#, deterministic.
    /// </summary>
    public sealed class Articulation
    {
        readonly float _hitchBehind, _length, _maxJoint;
        float _x, _z, _axleX, _axleZ;

        public float FrontYaw { get; private set; }
        public float RearYaw { get; private set; }
        /// <summary>Front heading minus rear heading; positive in a right-hand bend driven forwards.</summary>
        public float JointRad => Wrap(FrontYaw - RearYaw);
        /// <summary>The joint is folded as far as it goes.</summary>
        public bool AtStop { get; private set; }
        public float HitchX => _x - (float)Math.Sin(FrontYaw) * _hitchBehind;
        public float HitchZ => _z - (float)Math.Cos(FrontYaw) * _hitchBehind;
        public float AxleX => _axleX;
        public float AxleZ => _axleZ;

        public Articulation(ArticulationSpec spec)
        {
            if (spec == null) throw new ArgumentNullException(nameof(spec));
            if (!(spec.HitchToAxleM > 0f) || !(spec.HitchBehindM >= 0f) || !(spec.MaxJointDeg > 0f)) throw new ArgumentException("bad joint", nameof(spec));
            _hitchBehind = spec.HitchBehindM; _length = spec.HitchToAxleM; _maxJoint = spec.MaxJointDeg * (float)Math.PI / 180f;
        }

        /// <summary>Stand the bus straight at this pose.</summary>
        public void Reset(float x, float z, float yawRad)
        {
            _x = x; _z = z; FrontYaw = RearYaw = Wrap(yawRad); AtStop = false;
            Axle();
        }

        /// <summary>The front section has moved here; call every simulation step (moves well under the joint-to-axle length).</summary>
        public void Step(float x, float z, float yawRad)
        {
            _x = x; _z = z; FrontYaw = Wrap(yawRad);
            float dx = HitchX - _axleX, dz = HitchZ - _axleZ;
            if (dx * dx + dz * dz > 1e-8f) RearYaw = (float)Math.Atan2(dx, dz);
            float joint = JointRad;
            AtStop = Math.Abs(joint) > _maxJoint;
            if (AtStop) RearYaw = Wrap(FrontYaw - Math.Sign(joint) * _maxJoint);
            Axle();
        }

        void Axle()
        {
            _axleX = HitchX - (float)Math.Sin(RearYaw) * _length; _axleZ = HitchZ - (float)Math.Cos(RearYaw) * _length;
        }

        /// <summary>The front section's footprint: from the joint to <paramref name="noseM"/> ahead of the reference point.</summary>
        public RoamBox FrontBox(float halfWidth, float noseM)
        {
            float centre = (noseM - _hitchBehind) / 2f;
            return new RoamBox(_x + (float)Math.Sin(FrontYaw) * centre, _z + (float)Math.Cos(FrontYaw) * centre, halfWidth, (noseM + _hitchBehind) / 2f, FrontYaw);
        }

        /// <summary>The rear section's footprint: <paramref name="lengthM"/> back from the joint.</summary>
        public RoamBox RearBox(float halfWidth, float lengthM) =>
            new RoamBox(HitchX - (float)Math.Sin(RearYaw) * lengthM / 2f, HitchZ - (float)Math.Cos(RearYaw) * lengthM / 2f, halfWidth, lengthM / 2f, RearYaw);

        /// <summary>The radius the rear axle runs on when the reference point circles steadily on <paramref name="radius"/>.</summary>
        public static double SteadyAxleRadius(double radius, double hitchBehind, double hitchToAxle) =>
            Math.Sqrt(Math.Max(0.0, radius * radius + hitchBehind * hitchBehind - hitchToAxle * hitchToAxle));

        static float Wrap(float a)
        {
            while (a > Math.PI) a -= 2f * (float)Math.PI;
            while (a < -Math.PI) a += 2f * (float)Math.PI;
            return a;
        }
    }
}
