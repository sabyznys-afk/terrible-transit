using TerribleTransit.Contracts;
using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>
    /// What tells two passengers of one type apart: a little height, an overall shade, the colour of the hair (or cap) and of what they carry.
    /// It follows from the passenger id alone, so host and clients draw the same person and nothing more is sent. The tints are property blocks
    /// over the shared materials: no material or texture per passenger. Presentation only. Every value is PROVISIONAL and not yet checked by eye.
    /// </summary>
    public readonly struct PassengerVariation
    {
        const float MaxScaleChange = 0.03f;
        const ulong LookDraw = 0x4C4F4F4BUL;      // its own sequence, apart from the shift's

        // as painted, a shade darker, warmer, cooler, deeper. Mild: the type's key colour has to stay what it is
        static readonly Color[] Tones = { Color.white, new Color(0.90f, 0.90f, 0.90f), new Color(1f, 0.93f, 0.86f), new Color(0.90f, 0.95f, 1f), new Color(0.86f, 0.80f, 0.76f) };
        static readonly Color[] HairTints = { Color.white, new Color(0.55f, 0.50f, 0.48f), new Color(1.35f, 1.15f, 0.80f), new Color(1.20f, 0.75f, 0.55f), new Color(1.40f, 1.40f, 1.45f), new Color(0.80f, 0.65f, 0.50f) };
        static readonly Color[] CarriedTints = { Color.white, new Color(0.65f, 0.65f, 0.65f), new Color(0.70f, 0.90f, 1.30f), new Color(1.20f, 0.85f, 0.65f), new Color(0.75f, 1.15f, 0.80f), new Color(1.20f, 0.75f, 0.85f) };

        /// <summary>Height as a factor of the type's own size.</summary>
        public readonly float Scale;
        /// <summary>Multiplied over the shared palette: the whole figure, then the hair (or cap), then what they carry.</summary>
        public readonly Color Tone, Hair, Carried;

        public PassengerVariation(float scale, Color tone, Color hair, Color carried) { Scale = scale; Tone = tone; Hair = hair; Carried = carried; }

        public static PassengerVariation For(int id)
        {
            var rng = new DeterministicRng((ulong)(uint)id ^ LookDraw);
            float scale = 1f + MaxScaleChange * (2f * rng.NextFloat() - 1f);
            var tone = Tones[rng.NextInt(Tones.Length)];
            var hair = HairTints[rng.NextInt(HairTints.Length)];
            return new PassengerVariation(scale, tone, hair, CarriedTints[rng.NextInt(CarriedTints.Length)]);
        }

        // told apart by their hair or hat, or the costume adds hair in a set colour that the model's own has to match
        static bool KeepsHairColour(string archetype) =>
            archetype == "karen" || archetype == "cathy" || archetype == "gertrude" || archetype == "ron_and_rhonda" || archetype == "tina" || archetype == "sid";

        /// <summary>Call after the costume is worn, so that it takes the shade too. Calling it again changes nothing.</summary>
        public void Apply(PassengerFigure figure, string archetype)
        {
            var type = PassengerCostume.For(archetype);
            figure.transform.localScale = Vector3.one * ((type != null ? type.Scale : 1f) * Scale);       // uniform, for the ragdoll joints
            var hair = KeepsHairColour(archetype) ? Tone : Tone * Hair;
            var carried = Tone * Carried;
            var block = new MaterialPropertyBlock();
            foreach (var renderer in figure.GetComponentsInChildren<Renderer>(true))
            {
                var part = renderer.name;
                block.SetColor("_BaseColor", part.StartsWith("hair_", System.StringComparison.Ordinal) ? hair : part.StartsWith("prop", System.StringComparison.Ordinal) ? carried : Tone);
                renderer.SetPropertyBlock(block);
            }
        }
    }
}
