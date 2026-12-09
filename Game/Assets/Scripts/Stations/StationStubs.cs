using TerribleTransit.Contracts;

namespace TerribleTransit.Stations
{
    // Stubs for C10-C17: identity only. Each real station task replaces its stub with behaviour.
    public sealed class DriverStation : StationBase { public override StationId Id => StationId.Driver; }
    public sealed class NavigatorStation : StationBase { public override StationId Id => StationId.Navigator; }
    public sealed class ConductorStation : StationBase { public override StationId Id => StationId.Conductor; }
    public sealed class DoorOperatorStation : StationBase { public override StationId Id => StationId.DoorOperator; }
    public sealed class MechanicStation : StationBase { public override StationId Id => StationId.Mechanic; }
    public sealed class RoofOperatorStation : StationBase { public override StationId Id => StationId.RoofOperator; }
    public sealed class EntertainerStation : StationBase { public override StationId Id => StationId.Entertainer; }
    public sealed class SupervisorStation : StationBase { public override StationId Id => StationId.Supervisor; }
}