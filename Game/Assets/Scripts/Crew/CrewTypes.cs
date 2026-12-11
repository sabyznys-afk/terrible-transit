using System;

namespace TerribleTransit.Crew
{
    public enum CrewLevel { Cabin, Roof }

    /// <summary>What happened to one crew member during the last step.</summary>
    [Flags]
    public enum CrewEvents { None = 0, Recovered = 1, ClimbedUp = 2, ClimbedDown = 4, ClimbBlocked = 8 }

    /// <summary>Complete simulation state of one crew member. Replicate this; nothing else is remembered between steps.</summary>
    public struct CrewState
    {
        public bool Active;
        public CrewLevel Level;
        public float X, Z;
        /// <summary>Stumble velocity caused by the bus, m/s.</summary>
        public float PushX, PushZ;
        /// <summary>Set by the host while the player is seated or holding on (for example at the wheel): the bus does not push them.</summary>
        public bool Braced;
        /// <summary>Set by the host to get somebody out of a jam: this body and the others pass each other. Walls and furniture still stop it.</summary>
        public bool Squeezing;
        /// <summary>The climb button was down in the last step (climbing happens on the press, not while held).</summary>
        public bool ClimbHeld;
        public CrewEvents Events;
    }

    /// <summary>One player's wish for one step. Move is in bus-local axes (the caller turns camera-relative input into these), length 0..1.</summary>
    public struct CrewInput
    {
        public float MoveX, MoveZ;
        public bool Climb;
    }

    /// <summary>Door and motion state of the bus. Bit i of OpenMask is layout.doors[i] (0 front, 1 middle).</summary>
    public struct CrewDoors
    {
        public bool BusStopped;
        public int OpenMask;

        public static CrewDoors Moving => default;
        public static CrewDoors Stopped(bool frontOpen = false, bool middleOpen = false) =>
            new CrewDoors { BusStopped = true, OpenMask = (frontOpen ? 1 : 0) | (middleOpen ? 2 : 0) };

        /// <summary>A door lets crew through only while it is open AND the bus is stopped.</summary>
        public bool Passable(int door) => BusStopped && (OpenMask & (1 << door)) != 0;
    }

    /// <summary>All values are PROVISIONAL: chosen by reasoning, not measured and not playtested.</summary>
    public sealed class CrewTuning
    {
        public float WalkSpeed = 1.8f;            // m/s
        public float StumbleThreshold = 2.5f;     // m/s^2 of bus acceleration that a standing person absorbs
        public float StumbleGain = 0.8f;          // share of the excess acceleration that becomes push
        public float StumbleDamping = 4f;         // 1/s, how fast the push dies away
        public float MaxPushSpeed = 2f;           // m/s
        public float StumblingSpeed = 0.5f;       // m/s of push above which walking is slowed
        public float StumblingControl = 0.5f;     // walking speed factor while stumbling
        public float MaxBusAcceleration = 15f;    // m/s^2 per axis, larger values are clipped
        public float MaxDt = 1f;                  // s, longer steps are cut to this
        public float WallThickness = 0.08f;       // as in the greybox; the layout file has no value
        public float KerbDepth = 1.2f;            // walkable strip outside a door, from the outer wall face
        public float KerbMargin = 0.5f;           // extra kerb length on each side of a door gap
    }
}
