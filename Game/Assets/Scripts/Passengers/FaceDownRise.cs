namespace TerribleTransit.Passengers
{
    /// <summary>
    /// The shape of getting up from face down, over 0..1 of the get-up: push up, hands and knees, a crouch, standing. Only the numbers;
    /// the figure does the posing. PROVISIONAL.
    /// </summary>
    public static class FaceDownRise
    {
        /// <summary>The share of the get-up spent leaving the pose the body lay in.</summary>
        public const float LyingShare = 0.25f;

        public readonly struct Frame
        {
            /// <summary>The trunk tipped forward from upright (degrees).</summary>
            public readonly float Pitch;
            /// <summary>Hip height, as a share of the height when standing.</summary>
            public readonly float Hips;
            /// <summary>How far the feet are behind the hips, as a share of a leg.</summary>
            public readonly float Back;
            /// <summary>0..1: the hands are on the floor.</summary>
            public readonly float Hands;
            /// <summary>0..1: turned from the way the head pointed to the way the figure is to face.</summary>
            public readonly float Turn;

            public Frame(float pitch, float hips, float back, float hands, float turn) { Pitch = pitch; Hips = hips; Back = back; Hands = hands; Turn = turn; }
        }

        static readonly float[] Times = { 0f, 0.25f, 0.48f, 0.72f, 1f };
        static readonly Frame[] Frames =
        {
            new Frame(88f, 0.35f, 0.9f, 1f, 0f),        // on their front
            new Frame(62f, 0.45f, 0.85f, 1f, 0f),       // pushed up on the hands
            new Frame(75f, 0.55f, 0.5f, 1f, 0f),        // hands and knees
            new Frame(38f, 0.6f, 0f, 0f, 0.35f),        // feet under them
            new Frame(0f, 1f, 0f, 0f, 1f),
        };

        public static Frame At(float u)
        {
            if (!(u > 0f)) return Frames[0];
            for (int i = 1; i < Times.Length; i++)
            {
                if (u >= Times[i]) continue;
                float t = (u - Times[i - 1]) / (Times[i] - Times[i - 1]); t = t * t * (3f - 2f * t);
                Frame a = Frames[i - 1], b = Frames[i];
                return new Frame(a.Pitch + (b.Pitch - a.Pitch) * t, a.Hips + (b.Hips - a.Hips) * t, a.Back + (b.Back - a.Back) * t,
                    a.Hands + (b.Hands - a.Hands) * t, a.Turn + (b.Turn - a.Turn) * t);
            }
            return Frames[Frames.Length - 1];
        }
    }
}
