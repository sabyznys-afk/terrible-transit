using TerribleTransit.Contracts;

namespace TerribleTransit.Levels
{
    /// <summary>
    /// How many people a bus carries: what a level's numbers depend on besides the crew. The city bus is the reference the level
    /// table was tuned for (26 aboard, 24 seats); the others are counted from their layout files (Assets/Layout/*_layout.json,
    /// seats plus standing places; a test compares them). Priority seats follow the game: at most 4, at most a quarter of the seats.
    /// </summary>
    public readonly struct BusLoad
    {
        public const int ReferenceCapacity = 26;

        public readonly int Seats, Capacity, PrioritySeats;
        public BusLoad(int seats, int capacity, int prioritySeats) { Seats = seats; Capacity = capacity; PrioritySeats = prioritySeats; }

        public static BusLoad City => new BusLoad(24, ReferenceCapacity, 4);
        public static BusLoad Minibus => new BusLoad(8, 10, 2);
        public static BusLoad RegionalCoach => new BusLoad(16, 19, 4);
        public static BusLoad HighwayCoach => new BusLoad(26, 28, 4);
        public static BusLoad PartyBus => new BusLoad(10, 29, 2);

        public static BusLoad For(BusType type)
        {
            switch (type)
            {
                case BusType.Minibus: return Minibus;
                case BusType.RegionalCoach: return RegionalCoach;
                case BusType.HighwayCoach: return HighwayCoach;
                case BusType.PartyBus: return PartyBus;
                default: return City;
            }
        }

        public static BusLoad Of(int seats, int capacity) => new BusLoad(seats, capacity, System.Math.Min(4, seats / 4));

        /// <summary>
        /// Riders aboard against the city bus (26). The level table was written for 26 aboard; a bus that holds a third of that meets
        /// about a third of the people, and the walk-outs, boarders and boarding time follow. Not capped: a coach with 28 places is
        /// measurably (campaign simulator) a little harder than the city bus with the same limits.
        /// </summary>
        public float Factor => Capacity / (float)ReferenceCapacity;

        public bool IsReference => Seats == City.Seats && Capacity == City.Capacity;
    }
}
