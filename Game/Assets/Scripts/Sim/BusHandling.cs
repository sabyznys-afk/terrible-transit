namespace TerribleTransit.Sim
{
    /// <summary>How damage changes the way the bus drives. The damage system writes it, the driving model reads it.</summary>
    public struct BusHandling
    {
        /// <summary>Share of the engine's pull left, 0 to 1.</summary>
        public float Power;
        /// <summary>Share of the braking left, 0 to 1.</summary>
        public float Brakes;
        /// <summary>Front-wheel angle the bus drifts to with the wheel straight, degrees, positive to the right.</summary>
        public float SteerPullDeg;
        /// <summary>Share of the tyre grip left, 0 to 1.</summary>
        public float Grip;
        /// <summary>How well the springs still damp, 0 to 1.</summary>
        public float Damping;

        public static BusHandling Sound => new BusHandling { Power = 1f, Brakes = 1f, SteerPullDeg = 0f, Grip = 1f, Damping = 1f };
    }
}
