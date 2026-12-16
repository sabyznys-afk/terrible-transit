using TerribleTransit.Contracts;
using TerribleTransit.Sim;

namespace TerribleTransit.Stations
{
    /// <summary>B06 additive hooks: the Mechanic station repairs BusDamage systems and feeds engine stress into it.</summary>
    public static class MechanicLogicBusDamage
    {
        /// <summary>Feed heat (this mechanic) and DriveTrain over-rev/stalls into the damage model.</summary>
        public static void FeedDamage(this MechanicLogic m, BusDamage damage, float dt, DriveTrain drive)
        {
            if (m == null || damage == null) return;
            if (drive != null) damage.Observe(dt, drive, m.Overheating); else damage.EngineStress(dt, m.Overheating, false);
        }

        /// <summary>Mechanic power factor combined with the damage engine power cap.</summary>
        public static float CombinedPowerFactor(this MechanicLogic m, BusDamage damage)
            => m.PowerFactor * (damage == null ? 1f : damage.Modifiers.EnginePowerCap);

        public static Result RepairSystem(this MechanicLogic m, BusDamage damage, BusSystem system, float busSpeedMps)
        {
            if (damage == null) return Result.Fail(ErrorCode.InvalidArgument, "damage");
            if (!(System.Math.Abs(busSpeedMps) <= BusDamage.RepairMaxSpeedMps)) return Result.Fail(ErrorCode.Denied, "bus moving");
            return damage.Repair(system, busSpeedMps) ? Result.Ok : Result.Fail(ErrorCode.InvalidState, "nothing to repair");
        }
    }
}
