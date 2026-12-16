using System;
using TerribleTransit.Contracts;
using TerribleTransit.Passengers;
using TerribleTransit.Stations;

namespace TerribleTransit.Events
{
    /// <summary>The bus as an event sees it: the existing station, passenger and bus logic and nothing else.</summary>
    public interface IShiftWorld
    {
        float SpeedMps { get; }
        float LurchMps2 { get; }
        float BusDistanceM { get; }
        bool IsManned(StationId station);
        RoofLogic Roof { get; }
        MechanicLogic Mechanic { get; }
        DoorLogic Door { get; }
        ConductorLogic Conductor { get; }
        EntertainerLogic Entertainer { get; }
        PassengerSimulation Passengers { get; }
        /// <summary>A crowd turns up at the next stop. Returns how many came (0 if there is no such stop).</summary>
        int AddCrowd(int count, DeterministicRng rng);
    }

    /// <summary>Plain wrapper around the logic objects of one shift. The host writes speed, lurch and distance before each runner tick.</summary>
    public sealed class StationShiftWorld : IShiftWorld
    {
        readonly Func<StationId, bool> _manned;
        readonly Func<int, DeterministicRng, int> _crowd;
        public float SpeedMps { get; set; }
        public float LurchMps2 { get; set; }
        public float BusDistanceM { get; set; }
        public RoofLogic Roof { get; }
        public MechanicLogic Mechanic { get; }
        public DoorLogic Door { get; }
        public ConductorLogic Conductor { get; }
        public EntertainerLogic Entertainer { get; }
        public PassengerSimulation Passengers { get; }

        public StationShiftWorld(RoofLogic roof, MechanicLogic mechanic, DoorLogic door, ConductorLogic conductor, EntertainerLogic entertainer,
            PassengerSimulation passengers, Func<StationId, bool> manned, Func<int, DeterministicRng, int> addCrowd = null)
        {
            Roof = roof ?? throw new ArgumentNullException(nameof(roof));
            Mechanic = mechanic ?? throw new ArgumentNullException(nameof(mechanic));
            Door = door ?? throw new ArgumentNullException(nameof(door));
            Conductor = conductor ?? throw new ArgumentNullException(nameof(conductor));
            Entertainer = entertainer ?? throw new ArgumentNullException(nameof(entertainer));
            Passengers = passengers ?? throw new ArgumentNullException(nameof(passengers));
            _manned = manned ?? throw new ArgumentNullException(nameof(manned));
            _crowd = addCrowd;
        }

        public bool IsManned(StationId station) => _manned(station);
        public int AddCrowd(int count, DeterministicRng rng) => _crowd == null ? 0 : _crowd(count, rng);
    }
}
