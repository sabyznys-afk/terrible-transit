using System;
using System.Collections.Generic;

namespace TerribleTransit.Passengers
{
    // EX-P: rider segments. A segment says what somebody needs and how they behave on the way (the trip),
    // the 16 archetypes stay who they look like and how they take it (the person). Engine-free.
    // EVERY number here is PROVISIONAL and ASSUMED: plausible design values, not measurements and not playtested.

    public enum RiderSegment : byte { Commuter, Student, Elderly, Tourist, OfficeWorker, ParentWithChild, LuggageCarrier, WheelchairUser, MobilityAid, InAHurry, Cyclist }

    /// <summary>Where a rider tries to put themselves.</summary>
    public enum SeatPreference : byte { SeatIfFree, NeedsSeat, PrioritySeat, AccessibleBay, ByDoor, Rear }

    /// <summary>Room a rider takes besides their own place.</summary>
    public enum SpaceNeed : byte { None, Luggage, Pram, Bicycle, Wheelchair }

    /// <summary>Required: cannot get on without ramp or lift. Assisted: a ramp, a level stop or a helping hand will do.</summary>
    public enum StepFreeNeed : byte { None, Assisted, Required }

    /// <summary>One row of the segment table. Immutable and shared.</summary>
    public sealed class RiderProfile
    {
        public RiderSegment Segment { get; internal set; }
        /// <summary>Walking speed on level ground, for whoever draws and moves the figure.</summary>
        public float WalkSpeedMps { get; internal set; }
        /// <summary>Factors of the standard time through the door.</summary>
        public float BoardFactor { get; internal set; }
        public float AlightFactor { get; internal set; }
        /// <summary>Queue places gained (positive) or given away (negative). See <see cref="BoardingIntent.JumpPositions"/>.</summary>
        public float QueueJump { get; internal set; }
        public SeatPreference Seat { get; internal set; }
        public SpaceNeed Space { get; internal set; }
        public StepFreeNeed StepFree { get; internal set; }
        public bool PriorityEntitled { get; internal set; }
        /// <summary>0..1 chance of giving up a priority seat unasked. Asked by the crew it is twice as likely.</summary>
        public float Courtesy { get; internal set; }
        /// <summary>Mood per second lost for each neighbour.</summary>
        public float CrowdSensitivity { get; internal set; }
        /// <summary>Factor of the character's own reaction to lurches and jams.</summary>
        public float JoltSensitivity { get; internal set; }
        public float NoiseThreshold { get; internal set; }
        public float NoiseSensitivity { get; internal set; }
        /// <summary>Lateness nobody minds, and mood lost per minute of standing lateness beyond it.</summary>
        public float LateGraceSec { get; internal set; }
        public float LateMoodPerMin { get; internal set; }
        /// <summary>Above 1: the character's escalation comes sooner.</summary>
        public float Temper { get; internal set; }
        /// <summary>Seconds agitated after which even a placid character says something.</summary>
        public float ComplainAfterSec { get; internal set; }
        /// <summary>How long they wait at a stop before giving up.</summary>
        public float StopPatienceSec { get; internal set; }
        /// <summary>Fullest bus (0..1 of capacity) they will still squeeze into.</summary>
        public float BoardsUpToOccupancy { get; internal set; }
        /// <summary>People this rider counts as: a parent brings a child.</summary>
        public int Persons { get; internal set; } = 1;
        /// <summary>The archetypes (figures) that can plausibly be this kind of rider.</summary>
        public IReadOnlyList<string> Looks { get; internal set; }
    }

    public static class RiderProfiles
    {
        public const int Count = 11;

        static readonly RiderProfile[] Table =
        {
            new RiderProfile { Segment = RiderSegment.Commuter, WalkSpeedMps = 1.35f, BoardFactor = 0.8f, AlightFactor = 0.8f, QueueJump = 1f, Seat = SeatPreference.SeatIfFree,
                Courtesy = 0.6f, CrowdSensitivity = 0.003f, JoltSensitivity = 0.8f, NoiseThreshold = 65f, NoiseSensitivity = 0.001f, LateGraceSec = 90f, LateMoodPerMin = 0.08f, Temper = 1f, ComplainAfterSec = 18f,
                StopPatienceSec = 600f, BoardsUpToOccupancy = 0.98f, Looks = new[] { "carl", "stan", "sally", "cathy" } },
            new RiderProfile { Segment = RiderSegment.Student, WalkSpeedMps = 1.4f, BoardFactor = 0.9f, AlightFactor = 0.8f, QueueJump = 1f, Seat = SeatPreference.Rear,
                Courtesy = 0.3f, CrowdSensitivity = 0f, JoltSensitivity = 0.5f, NoiseThreshold = 85f, NoiseSensitivity = 0.001f, LateGraceSec = 240f, LateMoodPerMin = 0.02f, Temper = 0.8f, ComplainAfterSec = 30f,
                StopPatienceSec = 900f, BoardsUpToOccupancy = 1f, Looks = new[] { "zed", "brad", "ian", "cathy" } },
            new RiderProfile { Segment = RiderSegment.Elderly, WalkSpeedMps = 0.85f, BoardFactor = 2f, AlightFactor = 2.2f, QueueJump = 2f, Seat = SeatPreference.PrioritySeat, StepFree = StepFreeNeed.Assisted,
                PriorityEntitled = true, Courtesy = 0.5f, CrowdSensitivity = 0.006f, JoltSensitivity = 1.4f, NoiseThreshold = 60f, NoiseSensitivity = 0.002f, LateGraceSec = 300f, LateMoodPerMin = 0.03f, Temper = 1f, ComplainAfterSec = 14f,
                StopPatienceSec = 1200f, BoardsUpToOccupancy = 0.85f, Looks = new[] { "gertrude", "frank" } },
            new RiderProfile { Segment = RiderSegment.Tourist, WalkSpeedMps = 1.05f, BoardFactor = 1.6f, AlightFactor = 1.5f, QueueJump = -2f, Seat = SeatPreference.SeatIfFree,
                Courtesy = 0.7f, CrowdSensitivity = 0.004f, JoltSensitivity = 1f, NoiseThreshold = 75f, NoiseSensitivity = 0.001f, LateGraceSec = 420f, LateMoodPerMin = 0.02f, Temper = 0.9f, ComplainAfterSec = 25f,
                StopPatienceSec = 720f, BoardsUpToOccupancy = 0.9f, Looks = new[] { "tina", "ron_and_rhonda", "cathy" } },
            new RiderProfile { Segment = RiderSegment.OfficeWorker, WalkSpeedMps = 1.45f, BoardFactor = 0.85f, AlightFactor = 0.8f, QueueJump = 1f, Seat = SeatPreference.SeatIfFree,
                Courtesy = 0.4f, CrowdSensitivity = 0.006f, JoltSensitivity = 1f, NoiseThreshold = 55f, NoiseSensitivity = 0.003f, LateGraceSec = 60f, LateMoodPerMin = 0.12f, Temper = 1.2f, ComplainAfterSec = 12f,
                StopPatienceSec = 420f, BoardsUpToOccupancy = 0.95f, Looks = new[] { "stan", "chad", "karen" } },
            new RiderProfile { Segment = RiderSegment.ParentWithChild, WalkSpeedMps = 1f, BoardFactor = 2.4f, AlightFactor = 2.4f, QueueJump = 3f, Seat = SeatPreference.ByDoor, Space = SpaceNeed.Pram, StepFree = StepFreeNeed.Assisted,
                PriorityEntitled = true, Courtesy = 0.3f, CrowdSensitivity = 0.008f, JoltSensitivity = 1.3f, NoiseThreshold = 50f, NoiseSensitivity = 0.004f, LateGraceSec = 180f, LateMoodPerMin = 0.05f, Temper = 1f, ComplainAfterSec = 14f,
                StopPatienceSec = 540f, BoardsUpToOccupancy = 0.8f, Persons = 2, Looks = new[] { "pete" } },
            new RiderProfile { Segment = RiderSegment.LuggageCarrier, WalkSpeedMps = 1.05f, BoardFactor = 2f, AlightFactor = 1.9f, QueueJump = -2f, Seat = SeatPreference.ByDoor, Space = SpaceNeed.Luggage,
                Courtesy = 0.4f, CrowdSensitivity = 0.007f, JoltSensitivity = 1.2f, NoiseThreshold = 75f, NoiseSensitivity = 0.001f, LateGraceSec = 120f, LateMoodPerMin = 0.08f, Temper = 1f, ComplainAfterSec = 18f,
                StopPatienceSec = 480f, BoardsUpToOccupancy = 0.8f, Looks = new[] { "tina", "sid", "ron_and_rhonda", "stan" } },
            new RiderProfile { Segment = RiderSegment.WheelchairUser, WalkSpeedMps = 0.9f, BoardFactor = 3.5f, AlightFactor = 3.5f, QueueJump = 8f, Seat = SeatPreference.AccessibleBay, Space = SpaceNeed.Wheelchair, StepFree = StepFreeNeed.Required,
                PriorityEntitled = true, Courtesy = 0f, CrowdSensitivity = 0.006f, JoltSensitivity = 1.2f, NoiseThreshold = 75f, NoiseSensitivity = 0.001f, LateGraceSec = 180f, LateMoodPerMin = 0.05f, Temper = 1f, ComplainAfterSec = 10f,
                StopPatienceSec = 1500f, BoardsUpToOccupancy = 1f, Looks = new[] { "rita" } },
            new RiderProfile { Segment = RiderSegment.MobilityAid, WalkSpeedMps = 0.7f, BoardFactor = 2.6f, AlightFactor = 2.6f, QueueJump = 3f, Seat = SeatPreference.PrioritySeat, StepFree = StepFreeNeed.Assisted,
                PriorityEntitled = true, Courtesy = 0.1f, CrowdSensitivity = 0.008f, JoltSensitivity = 1.6f, NoiseThreshold = 75f, NoiseSensitivity = 0.001f, LateGraceSec = 300f, LateMoodPerMin = 0.03f, Temper = 1f, ComplainAfterSec = 12f,
                StopPatienceSec = 1200f, BoardsUpToOccupancy = 0.85f, Looks = new[] { "gertrude", "frank" } },
            new RiderProfile { Segment = RiderSegment.InAHurry, WalkSpeedMps = 1.8f, BoardFactor = 0.6f, AlightFactor = 0.6f, QueueJump = 5f, Seat = SeatPreference.ByDoor,
                Courtesy = 0.15f, CrowdSensitivity = 0.002f, JoltSensitivity = 0.7f, NoiseThreshold = 80f, NoiseSensitivity = 0.001f, LateGraceSec = 20f, LateMoodPerMin = 0.2f, Temper = 1.5f, ComplainAfterSec = 6f,
                StopPatienceSec = 180f, BoardsUpToOccupancy = 1f, Looks = new[] { "chad", "karen", "brad", "carl" } },
            new RiderProfile { Segment = RiderSegment.Cyclist, WalkSpeedMps = 1.2f, BoardFactor = 2.8f, AlightFactor = 2.8f, QueueJump = -1f, Seat = SeatPreference.ByDoor, Space = SpaceNeed.Bicycle,
                Courtesy = 0.5f, CrowdSensitivity = 0.005f, JoltSensitivity = 1.1f, NoiseThreshold = 80f, NoiseSensitivity = 0.001f, LateGraceSec = 150f, LateMoodPerMin = 0.06f, Temper = 1f, ComplainAfterSec = 18f,
                StopPatienceSec = 360f, BoardsUpToOccupancy = 0.7f, Looks = new[] { "carl", "zed", "ian" } },
        };

        public static IReadOnlyList<RiderProfile> All => Table;

        public static RiderProfile For(RiderSegment segment) =>
            (int)segment < Table.Length ? Table[(int)segment] : throw new ArgumentOutOfRangeException(nameof(segment));
    }
}
