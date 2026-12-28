using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>What tells two passengers of one type apart. Presentation only.</summary>
    public readonly struct PassengerVariation
    {
        /// <summary>Height as a factor of the type's own size.</summary>
        public readonly float Scale;
        /// <summary>Multiplied over the shared palette: the whole figure, then the hair (or cap), then what they carry.</summary>
        public readonly Color Tone, Hair, Carried;

        public PassengerVariation(float scale, Color tone, Color hair, Color carried) { Scale = scale; Tone = tone; Hair = hair; Carried = carried; }

        public static PassengerVariation For(int id) => new PassengerVariation(1f, Color.white, Color.white, Color.white);

        public void Apply(PassengerFigure figure, string archetype) { }
    }
}
