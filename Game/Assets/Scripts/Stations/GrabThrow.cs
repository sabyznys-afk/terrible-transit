using System;
using TerribleTransit.Contracts;

namespace TerribleTransit.Stations
{
    /// <summary>Per-player carry state machine: Empty -> Carrying -> (Throw) -> Empty. Host-validated, pure C#, never throws for expected failures.</summary>
    public sealed class GrabState
    {
        public const float MaxGrabDistance = 2.0f, MaxCarryMassKg = 25f;
        public PlayerId Player { get; }
        public int CarriedBodyId { get; private set; } = -1;
        public bool IsCarrying => CarriedBodyId >= 0;
        public GrabState(PlayerId player) { Player = player; }

        public Result TryGrab(int bodyId, float massKg, float distanceMeters, IBodyBudget budget = null)
        {
            if (Player.IsNone) return Result.Fail(ErrorCode.Denied, "no player");
            if (IsCarrying) return Result.Fail(ErrorCode.InvalidState, "already carrying");
            if (bodyId < 0) return Result.Fail(ErrorCode.InvalidArgument, "body id");
            if (!(distanceMeters <= MaxGrabDistance)) return Result.Fail(ErrorCode.Denied, "too far");        // also rejects NaN
            if (!(massKg > 0f) || massKg > MaxCarryMassKg) return Result.Fail(ErrorCode.Denied, "too heavy");
            if (budget != null && !budget.TryAcquire(BodyKind.CarryProxy, bodyId, 1, out _)) return Result.Fail(ErrorCode.QuotaExceeded, "carry proxy budget full");
            CarriedBodyId = bodyId; return Result.Ok;
        }

        public Result Drop(IBodyBudget budget = null)
        {
            if (!IsCarrying) return Result.Fail(ErrorCode.InvalidState, "nothing carried");
            budget?.Release(CarriedBodyId); CarriedBodyId = -1; return Result.Ok;
        }

        /// <summary>Throw velocity in the bus frame: direction * speed, speed scaled by charge (0..1) and inversely by mass, clamped.</summary>
        public static Float3 ThrowVelocity(Float3 aimDirection, float charge01, float massKg)
        {
            float len = (float)Math.Sqrt(aimDirection.SqrMagnitude);
            if (len < 1e-6f || float.IsNaN(len) || !(massKg > 0f)) return Float3.Zero;
            float c = float.IsNaN(charge01) ? 0f : Math.Min(1f, Math.Max(0f, charge01));
            float speed = Math.Min(MaxThrowSpeed, (4f + 8f * c) * (5f / Math.Max(5f, massKg)) * 1.0f + 0f);
            return aimDirection * (speed / len);
        }
        public const float MaxThrowSpeed = 14f;

        public Result<Float3> Throw(Float3 aim, float charge01, float massKg, IBodyBudget budget = null)
        {
            if (!IsCarrying) return Result<Float3>.Fail(ErrorCode.InvalidState, "nothing carried");
            var v = ThrowVelocity(aim, charge01, massKg);
            if (v.SqrMagnitude <= 0f) return Result<Float3>.Fail(ErrorCode.InvalidArgument, "zero aim");
            budget?.Release(CarriedBodyId); CarriedBodyId = -1; return Result<Float3>.Ok(v);
        }
    }

    /// <summary>Cosmetic ragdoll blend: ragdoll weight decays from 1 to 0 over BlendBackSeconds (acceptance: under 2 s).</summary>
    public sealed class RagdollBlend
    {
        public const float BlendBackSeconds = 1.5f;
        public float Weight { get; private set; }          // 1 = full ragdoll, 0 = animated
        public bool IsRagdoll => Weight > 0f;
        public void Knock() { Weight = 1f; }
        public void Update(float dt) { if (dt > 0f && Weight > 0f) Weight = Math.Max(0f, Weight - dt / BlendBackSeconds); }
    }

    /// <summary>Swept-sphere test so a fast thrown object cannot tunnel through a thin wall (continuous collision for the host sim).</summary>
    public static class SweptHit
    {
        /// <summary>True when the segment from a to b (centre of a sphere of the given radius) crosses an infinite wall plane at z = wallZ with thickness thick.</summary>
        public static bool CrossesWallZ(Float3 a, Float3 b, float radius, float wallZ, float thick)
        {
            float lo = Math.Min(a.Z, b.Z) - radius, hi = Math.Max(a.Z, b.Z) + radius;
            return hi >= wallZ - thick * 0.5f && lo <= wallZ + thick * 0.5f;
        }
    }
}