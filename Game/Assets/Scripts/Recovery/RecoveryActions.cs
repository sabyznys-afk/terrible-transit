using TerribleTransit.Contracts;
using TerribleTransit.Sim;
using TerribleTransit.Stations;

namespace TerribleTransit.Recovery
{
    /// <summary>What an order does to the station and bus logic. Seats, the parking brake, the fine and the depot tow belong to the caller.</summary>
    public static class RecoveryActions
    {
        /// <summary>Heat a towed engine is cooled to. PROVISIONAL.</summary>
        public const float TowedHeat = 60f;

        /// <summary>These stations can hold the bus up, so a stalled rest stop or a tow hands them to Clunky Auto.</summary>
        public static bool ReleasesStation(in RecoveryOrder order, StationId station) =>
            (order.Step == RecoveryStep.TowAndFine || (order.Step == RecoveryStep.RestStop && order.Reason == RecoveryReason.Stalled))
            && (station == StationId.Driver || station == StationId.DoorOperator || station == StationId.Mechanic);

        public static void Apply(in RecoveryOrder order, MechanicLogic mechanic, BusDamage damage, DoorLogic door, EntertainerLogic entertainer)
        {
            if (order.Step == RecoveryStep.TowAndFine)
            {
                damage.RepairAll(0f);
                if (mechanic.FuseBlown) mechanic.ReplaceFuse();
                mechanic.ReplaceTyre(0f);
                // a tow fills a free tank; bought fuel (DR-0033) gets only a splash, enough to move (a negative amount is refused)
                mechanic.Refuel(mechanic.MeteredFuel ? mechanic.LowFuelAt - mechanic.Fuel : MechanicLogic.FuelTank, 0f);
                if (mechanic.Heat > TowedHeat) mechanic.Cool(mechanic.Heat - TowedHeat);
                door.Stuck = false;
                door.SetRamp(false, 0f);        // a ramp left out keeps the door from ever closing
                door.Close();
            }
            else if (order.Step == RecoveryStep.NightQuiet && entertainer.Mode == EntertainerMode.Karaoke)
                entertainer.SetMode(EntertainerMode.Radio, entertainer.Genre);
        }
    }
}
