using TerribleTransit.Contracts;

namespace TerribleTransit.Passengers
{
    public enum HeadWear : byte { None, Beanie, Cap, BucketHat, Headphones, Headband }
    public enum FaceWear : byte { None, Glasses, Sunglasses, Beard, Moustache }
    public enum NeckWear : byte { None, Scarf, Lanyard }
    public enum CarryWear : byte { None, Backpack, Satchel, Tote }

    /// <summary>
    /// What makes one person of a type look and carry themselves unlike the next: which clothes, what they have on and with them,
    /// and a little of their own posture. It follows from the passenger id and type alone, so every screen draws the same person.
    /// Engine-free. The shares and ranges are design choices, not measurements, and await the owner's eye.
    /// </summary>
    public readonly struct PassengerLook
    {
        /// <summary>Shades of the type's own top (0 is as painted), trouser colours (0 as painted) and accessory colours.</summary>
        public const int Tops = 4, Trousers = 6, AccessoryColours = 8;
        public readonly byte Top, Legs, Colour;
        public readonly HeadWear Head; public readonly FaceWear Face; public readonly NeckWear Neck; public readonly CarryWear Carry;
        /// <summary>Degrees on top of the type's gait, and a factor of its pace.</summary>
        public readonly float Lean, HeadTilt, ArmsOut, Pace;
        /// <summary>Where in a looping clip this person starts (0..1) and how fast they play it.</summary>
        public readonly float ClipPhase, ClipSpeed;

        PassengerLook(byte top, byte legs, byte colour, HeadWear head, FaceWear face, NeckWear neck, CarryWear carry,
            float lean, float headTilt, float armsOut, float pace, float phase, float speed)
        {
            Top = top; Legs = legs; Colour = colour; Head = head; Face = face; Neck = neck; Carry = carry;
            Lean = lean; HeadTilt = headTilt; ArmsOut = armsOut; Pace = pace; ClipPhase = phase; ClipSpeed = speed;
        }

        // what a type's model or costume already has there, so that nothing is put on top of it
        const int Hat = 1, Spectacles = 2, SmoothChin = 4, Collar = 8, Laden = 16;

        static int Taken(string archetype)
        {
            switch (archetype)
            {
                case "carl": return Spectacles | Laden;                        // earbuds are handled apart: a hat fits over them
                case "gertrude": return Hat | Spectacles | SmoothChin | Collar;
                case "zed": return Hat | Laden | Collar;
                case "brad": return Hat;
                case "stan": return Hat;
                case "sally": return Hat | Spectacles | SmoothChin | Collar;
                case "chad": return Collar;
                case "karen": return Hat | SmoothChin | Laden;
                case "ron_and_rhonda": return Hat | Collar | Laden;
                case "tina": return Hat | SmoothChin | Laden;
                case "ian": return Spectacles | SmoothChin;
                case "sid": return Hat | Spectacles | Collar | Laden;
                case "rita": return Hat | SmoothChin | Laden;
                case "pete": return Laden;
                case "frank": return Hat | SmoothChin;                         // flat cap and a moustache
                case "cathy": return Hat | SmoothChin;
                default: return 0;
            }
        }

        const ulong Draw = 0x50454F504C45UL;       // its own sequence, apart from the shift's and the tints'

        public static PassengerLook For(int id, string archetype)
        {
            ulong seed = Draw;
            if (archetype != null) foreach (var c in archetype) seed = seed * 31UL + c;
            var rng = new DeterministicRng(seed ^ ((ulong)(uint)id * 0x9E3779B97F4A7C15UL));
            int taken = Taken(archetype);

            var head = HeadWear.None;
            if ((taken & Hat) == 0 && rng.NextFloat() < 0.45f)
            {
                head = (HeadWear)(1 + rng.NextInt(5));
                if (archetype == "carl" && head == HeadWear.Headphones) head = HeadWear.Beanie;
            }
            var face = FaceWear.None;
            if (rng.NextFloat() < 0.5f)
            {
                bool eyes = (taken & Spectacles) == 0, chin = (taken & SmoothChin) == 0;
                if (eyes && (!chin || rng.NextFloat() < 0.6f)) face = rng.NextFloat() < 0.65f ? FaceWear.Glasses : FaceWear.Sunglasses;
                else if (chin) face = rng.NextFloat() < 0.6f ? FaceWear.Beard : FaceWear.Moustache;
            }
            var neck = (taken & Collar) == 0 && rng.NextFloat() < 0.35f ? (NeckWear)(1 + rng.NextInt(2)) : NeckWear.None;
            var carry = (taken & Laden) == 0 && rng.NextFloat() < 0.45f ? (CarryWear)(1 + rng.NextInt(3)) : CarryWear.None;
            bool wears = head != HeadWear.None || face != FaceWear.None || neck != NeckWear.None || carry != CarryWear.None;

            return new PassengerLook((byte)rng.NextInt(Tops), (byte)rng.NextInt(Trousers), (byte)(wears ? rng.NextInt(AccessoryColours) : 0),
                head, face, neck, carry,
                Range(rng, -4f, 4f), Range(rng, -5f, 5f), Range(rng, -4f, 4f), Range(rng, 0.92f, 1.08f), rng.NextFloat(), Range(rng, 0.92f, 1.08f));
        }

        static float Range(DeterministicRng rng, float from, float to) => from + (to - from) * rng.NextFloat();
    }
}
