namespace TerribleTransit.Levels.Simulation
{
    public enum Cohort { Unskilled = 0, Average = 1, Skilled = 2 }

    /// <summary>
    /// What a crew of a given skill does in the campaign simulator. Written down, with reasons, BEFORE the levels were first run
    /// (DR-0009, "Skill model"); the balance table was tuned afterwards, this file was not tuned to meet the pass aims.
    /// Every number is PROVISIONAL: nobody has been watched playing. Seconds are reaction times including reading the HUD,
    /// finding the button and, for the unskilled, talking about it.
    /// </summary>
    public sealed class SkillModel
    {
        // ---- driving (the driver station is always manned: Clunky Auto does not stop at stops)
        /// <summary>Cruise speed, m/s. The limit is 13.9 (50 km/h). Newcomers are wary of the curves; practised drivers sit at the limit.</summary>
        public float CruiseMps;
        /// <summary>Accelerating and braking, m/s2. A keyboard driver who just lets go brakes with the bus's full 5.0; a practised one feathers
        /// the throttle and stays under the 2 to 3.5 at which riders and the brakes start to suffer.</summary>
        public float AccelMps2, BrakeMps2;
        /// <summary>Chance per stop of braking far too late and running past it, and of stopping short and having to creep up.</summary>
        public float OvershootChance, StopShortChance;
        /// <summary>Seconds between the doors closing and pulling away.</summary>
        public float DepartSec;
        /// <summary>Seconds at the start of each route before the crew is at its stations and the bus moves.</summary>
        public float StartSec;
        /// <summary>Scrapes along the road edge per kilometre (the game wears door, lights, tyres and engine for each).</summary>
        public float ScrapesPerKm;
        /// <summary>Chance of slowing for a warned pothole, and the speed slowed to (the jolt starts above 4 m/s).</summary>
        public float PotholeSlowChance, PotholeMps;

        // ---- the other stations
        /// <summary>Door operator: seconds to press open or close; chance per stop of closing on people still boarding (a jam).</summary>
        public float DoorSec, DoorJamChance;
        /// <summary>Conductor: seconds per fare (Clunky Auto needs 1.33) and to notice a dispute (it escalates after 20 s when manned).</summary>
        public float FareSec, DisputeSec;
        /// <summary>Mechanic: seconds from a fault (or from being able to fix it) to the fix. Clunky Auto needs 10 s, 20 s for damage.</summary>
        public float RepairSec;
        /// <summary>Entertainer: seconds between button presses (cycles off, radio, karaoke) and between PA announcements; 0 = never.
        /// Radio noise (45) suits every rule card; karaoke and the PA annoy the quiet ones, which a skilled crew has learnt.</summary>
        public float FiddleSec, PaEverySec;
        /// <summary>Supervisor: seconds per ruling and the chance of ruling correctly.</summary>
        public float RuleSec, RuleCorrect;
        /// <summary>Roof operator: seconds to strap one piece.</summary>
        public float StrapSec;
        /// <summary>Incidents: seconds from the alert until the crew member sent is standing next to the person (noticing it,
        /// leaving the station, walking the cabin). The work itself is in IncidentRules.</summary>
        public float IncidentSec;
        /// <summary>Unskilled crews pick stations at random; others fill them in the order of <see cref="StationOrder"/>.</summary>
        public bool RandomStations;

        /// <summary>
        /// Crews of one cohort are not all alike: each attempt draws one form factor in 1 +- this, which stretches every delay and
        /// mistake chance and shrinks cruise speed (by half as much).
        /// </summary>
        public const float FormSpread = 0.35f;

        /// <summary>Who stations fill after the driver, most useful first: fares and disputes, door, repairs, mood, complaints, luggage, map.</summary>
        public static readonly TerribleTransit.Contracts.StationId[] StationOrder =
        {
            TerribleTransit.Contracts.StationId.Conductor, TerribleTransit.Contracts.StationId.DoorOperator, TerribleTransit.Contracts.StationId.Mechanic,
            TerribleTransit.Contracts.StationId.Entertainer, TerribleTransit.Contracts.StationId.Supervisor, TerribleTransit.Contracts.StationId.RoofOperator,
            TerribleTransit.Contracts.StationId.Navigator,
        };

        /// <summary>First evening with the game: nobody has read the cards, communication is poor.</summary>
        public static SkillModel Unskilled => new SkillModel
        {
            CruiseMps = 10f, AccelMps2 = 2.6f, BrakeMps2 = 5.0f, OvershootChance = 0.05f, StopShortChance = 0.30f, DepartSec = 4f, StartSec = 25f,
            ScrapesPerKm = 1.2f, PotholeSlowChance = 0.2f, PotholeMps = 9f, DoorSec = 3f, DoorJamChance = 0.08f, FareSec = 2.2f, DisputeSec = 10f,
            RepairSec = 20f, FiddleSec = 60f, PaEverySec = 60f, RuleSec = 10f, RuleCorrect = 0.5f, StrapSec = 10f, IncidentSec = 15f, RandomStations = true,
        };

        /// <summary>A few evenings in: knows the stations, reacts in a couple of seconds, still makes mistakes. The pass aims are for this crew.</summary>
        public static SkillModel Average => new SkillModel
        {
            CruiseMps = 12.5f, AccelMps2 = 2.0f, BrakeMps2 = 3.0f, OvershootChance = 0.01f, StopShortChance = 0.15f, DepartSec = 2f, StartSec = 10f,
            ScrapesPerKm = 0.4f, PotholeSlowChance = 0.6f, PotholeMps = 8f, DoorSec = 1.2f, DoorJamChance = 0.02f, FareSec = 1.1f, DisputeSec = 4f,
            RepairSec = 8f, FiddleSec = 0f, PaEverySec = 90f, RuleSec = 5f, RuleCorrect = 0.8f, StrapSec = 4f, IncidentSec = 8f, RandomStations = false,
        };

        /// <summary>Knows the rules and talks to each other. Still human: no instant reactions.</summary>
        public static SkillModel Skilled => new SkillModel
        {
            CruiseMps = 13.9f, AccelMps2 = 1.9f, BrakeMps2 = 2.0f, OvershootChance = 0.001f, StopShortChance = 0.04f, DepartSec = 0.8f, StartSec = 3f,
            ScrapesPerKm = 0.05f, PotholeSlowChance = 0.9f, PotholeMps = 5f, DoorSec = 0.5f, DoorJamChance = 0.003f, FareSec = 0.6f, DisputeSec = 1.5f,
            RepairSec = 3f, FiddleSec = 0f, PaEverySec = 0f, RuleSec = 2f, RuleCorrect = 0.95f, StrapSec = 1.5f, IncidentSec = 4f, RandomStations = false,
        };

        public static SkillModel For(Cohort c) => c == Cohort.Unskilled ? Unskilled : c == Cohort.Average ? Average : Skilled;
    }
}
