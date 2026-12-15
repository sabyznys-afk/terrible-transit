using System;
using System.Collections.Generic;
using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>Every one-shot sound the game can ask for.</summary>
    public enum GameSound { DoorOpen, DoorClose, Fare, Angry, Missed, Fuse, Bump, StopChime, RouteEnd, Stamp, UiClick, Footstep, BrakeHiss, Warning,
        // appended (never reorder the ones above: GameAudio.Priority and the noise seeds are indexed by value)
        Thud, RoadWarn, RoadHit, BagWhoosh }

    /// <summary>Looping beds.</summary>
    public enum GameLoop { Engine, Ambience, Radio, Karaoke,
        // appended: the quiet bed under the title, the menus and the depot yard
        MenuBed }

    /// <summary>
    /// PLACEHOLDER sounds, synthesized in code from sines, noise and our own note patterns, so no third-party audio is involved.
    /// They exist so that every event has a sound and the mixer can be tuned; none is meant to ship. Real recordings replace
    /// them by registering a clip in <see cref="GameAudio"/> under the same <see cref="GameSound"/> or <see cref="GameLoop"/>.
    /// </summary>
    public static class PlaceholderSounds
    {
        public const int Rate = 44100;
        public const bool IsPlaceholder = true;

        public static AudioClip Clip(GameSound sound) => Build(sound.ToString(), Samples(sound), false);
        public static AudioClip Clip(GameLoop loop) => Build(loop.ToString(), Samples(loop), true);

        static AudioClip Build(string name, float[] data, bool loop)
        {
            var clip = AudioClip.Create("placeholder_" + name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        // ------------------------------------------------------------ the sample data (also used by the tests)
        public static float[] Samples(GameSound sound)
        {
            var rnd = new System.Random(1000 + (int)sound);
            switch (sound)
            {
                case GameSound.DoorOpen:
                    return Make(0.7f, (t, p) => Env(p, 0.05f, 4f) * 0.6f * HighNoise(rnd) * (0.4f + p) + (t < 0.12f ? 0.8f * Sine(70f, t) * (1f - t / 0.12f) : 0f));
                case GameSound.DoorClose:
                    return Make(0.4f, (t, p) => 0.9f * Sine(80f - 30f * p, t) * (float)Math.Exp(-12f * t) + 0.3f * HighNoise(rnd) * (float)Math.Exp(-25f * t));
                case GameSound.Fare:
                    return Make(0.5f, (t, p) => 0.5f * (Sine(1318.5f, t) + 0.6f * Sine(1975.5f, t)) * (float)Math.Exp(-7f * t));
                case GameSound.Angry:
                    return Make(0.35f, (t, p) => 0.45f * Square(150f - 40f * p, t) * (1f - p) * (1f - p));
                case GameSound.Missed:
                    return Make(0.55f, (t, p) => 0.5f * Sine(p < 0.5f ? 440f : 330f, t) * Env(p < 0.5f ? p * 2f : (p - 0.5f) * 2f, 0.05f, 3f));
                case GameSound.Fuse:
                    { var burst = new float[8]; for (int i = 0; i < burst.Length; i++) burst[i] = (float)rnd.NextDouble();
                      return Make(0.5f, (t, p) => (burst[(int)(p * burst.Length) % burst.Length] > 0.4f ? 1f : 0.15f) * (float)(rnd.NextDouble() * 2.0 - 1.0) * 0.6f * (1f - p)); }
                case GameSound.Bump:
                    return Make(0.3f, (t, p) => 0.9f * Sine(90f - 55f * p, t) * (float)Math.Exp(-9f * t) + 0.15f * Noise(rnd) * (float)Math.Exp(-30f * t));
                case GameSound.StopChime:
                    return Make(0.9f, (t, p) => 0.5f * (t < 0.4f ? Sine(784f, t) * (float)Math.Exp(-5f * t) : Sine(988f, t) * (float)Math.Exp(-4f * (t - 0.4f))));
                case GameSound.RouteEnd:
                    return Make(1.2f, (t, p) => { int n = Math.Min(3, (int)(t / 0.2f)); float f = n == 0 ? 523.25f : n == 1 ? 659.25f : n == 2 ? 783.99f : 1046.5f; return 0.5f * Sine(f, t) * (float)Math.Exp(-2.5f * (t - n * 0.2f)); });
                case GameSound.Stamp:
                    return Make(0.15f, (t, p) => 0.7f * Sine(200f, t) * (float)Math.Exp(-40f * t) + 0.4f * Noise(rnd) * (float)Math.Exp(-80f * t));
                case GameSound.UiClick:
                    return Make(0.08f, (t, p) => 0.85f * (Sine(1200f, t) + 0.4f * Sine(1800f, t)) * (1f - p));
                case GameSound.BrakeHiss:
                    { float low = 0f; return Make(0.8f, (t, p) => { low += 0.5f * (Noise(rnd) - low); return 0.55f * (Noise(rnd) - low) * Env(p, 0.04f, 2.5f); }); }
                case GameSound.Warning:
                    return Make(0.5f, (t, p) => (t % 0.25f < 0.14f ? 1f : 0f) * 0.4f * Square(880f, t) * (1f - 0.5f * p));
                case GameSound.Footstep:
                    { float low = 0f; return Make(0.12f, (t, p) => { low += 0.25f * (Noise(rnd) - low); return 0.9f * low * (float)Math.Exp(-35f * t) + 0.4f * Sine(110f, t) * (float)Math.Exp(-45f * t); }); }
                case GameSound.Thud:        // a soft body landing: low thump plus a dull, filtered rustle of clothes
                    { float low = 0f; return Shot(0.35f, (t, p) => { low += 0.15f * (Noise(rnd) - low); return 0.75f * Sine(62f - 20f * p, t) * (float)Math.Exp(-13f * t) + 0.5f * low * (float)Math.Exp(-30f * t); }); }
                case GameSound.RoadWarn:    // two soft rising bell notes, unlike the square-wave Warning
                    return Shot(0.5f, (t, p) => { int n = t < 0.25f ? 0 : 1; float local = t - n * 0.25f, f = n == 0 ? 660f : 880f; return 0.5f * (Sine(f, t) + 0.3f * Sine(2f * f, t)) * (float)Math.Exp(-9f * local); });
                case GameSound.RoadHit:     // a crunch: low knock, noise burst and a metallic clank
                    return Shot(0.45f, (t, p) => 0.7f * Sine(95f - 40f * p, t) * (float)Math.Exp(-8f * t) + 0.5f * Noise(rnd) * (float)Math.Exp(-22f * t) + 0.25f * Sine(310f, t) * Sine(37f, t) * (float)Math.Exp(-14f * t));
                case GameSound.BagWhoosh:   // air: noise through a filter that opens and closes
                    { float low = 0f; return Shot(0.4f, (t, p) => { float s = (float)Math.Sin(Math.PI * p); low += (0.04f + 0.5f * s * s) * (Noise(rnd) - low); return 2f * low * s * s; }); }
            }
            return new float[Rate / 10];
        }

        public static float[] Samples(GameLoop loop)
        {
            switch (loop)
            {
                case GameLoop.Engine:
                    // 60 Hz and whole multiples only, so one second loops without a seam
                    return Make(1f, (t, p) => { float s = 0f; for (int h = 1; h <= 8; h++) s += Sine(60f * h, t) / h; return 0.35f * s * (0.8f + 0.2f * Sine(7f, t)); });
                case GameLoop.Ambience:
                    return Make(4f, (t, p) => { float s = 0f; for (int k = 0; k < 40; k++) { float f = 40f + k * 53f; s += Sine(f, t + k * 0.0137f) / (1f + k * 0.35f); } return 0.22f * s * (0.85f + 0.15f * Sine(0.5f, t)); });
                case GameLoop.MenuBed:
                    // a soft held chord (whole hertz only, eight seconds: the loop has no seam) breathing slowly
                    return Make(8f, (t, p) => 0.3f * (Sine(110f, t) + 0.7f * Sine(165f, t) + 0.5f * Sine(220f, t) + 0.35f * Sine(330f, t) + 0.2f * Sine(495f, t)) / 2.75f * (0.7f + 0.3f * Sine(0.25f, t)) * 2.2f);
                case GameLoop.Radio:
                    return Tune(0.5f, new[] { 0, 2, 4, 7, 9, 7, 4, 2, 0, 4, 7, 12, 9, 7, 4, 2 }, 261.63f, false);
                case GameLoop.Karaoke:
                    return Tune(0.6f, new[] { 7, 7, 9, 7, 12, 11, 7, 7, 9, 7, 14, 12, 7, 7, 19, 16 }, 196f, true);
            }
            return new float[Rate];
        }

        /// <summary>A pentatonic pattern, one note per beat; every note dies inside its beat, so the loop has no seam.</summary>
        static float[] Tune(float beat, int[] steps, float root, bool square)
        {
            int[] penta = { 0, 2, 4, 7, 9 };
            return Make(beat * steps.Length, (t, p) =>
            {
                int n = Math.Min(steps.Length - 1, (int)(t / beat)); float local = t - n * beat;
                int step = steps[n]; float semis = penta[((step % 5) + 5) % 5] + 12 * (step / 5);
                float f = root * (float)Math.Pow(2.0, semis / 12.0);
                float tone = square ? Square(f, local) : 2f * Math.Abs(2f * ((f * local) % 1f) - 1f) - 1f;
                return 0.3f * tone * (float)Math.Exp(-4f * local) * Math.Min(1f, local / 0.01f);
            });
        }

        // ------------------------------------------------------------ small helpers
        static float[] Make(float seconds, Func<float, float, float> f)
        {
            int n = Math.Max(1, (int)(seconds * Rate)); var data = new float[n];
            for (int i = 0; i < n; i++) { float t = i / (float)Rate; data[i] = Mathf.Clamp(f(t, i / (float)n), -1f, 1f); }
            return data;
        }

        /// <summary>A one-shot that is never longer than <see cref="MaxShotSeconds"/>, never clips (soft limit at 0.9) and starts and ends at silence.</summary>
        public const float MaxShotSeconds = 0.6f;
        static float[] Shot(float seconds, Func<float, float, float> f)
        {
            if (seconds > MaxShotSeconds) seconds = MaxShotSeconds;
            return Make(seconds, (t, p) => 0.9f * (float)Math.Tanh(f(t, p)) * Math.Min(1f, t / 0.003f) * Math.Min(1f, (seconds - t) / 0.02f));
        }

        static float Sine(float hz, float t) => (float)Math.Sin(2.0 * Math.PI * hz * t);
        static float Square(float hz, float t) => Sine(hz, t) >= 0f ? 1f : -1f;
        static float Noise(System.Random r) => (float)(r.NextDouble() * 2.0 - 1.0);
        static float HighNoise(System.Random r) => Noise(r) - Noise(r) * 0.5f;
        static float Env(float p, float attack, float decay) => Mathf.Min(1f, p / attack) * (float)Math.Exp(-decay * p);

        public static IEnumerable<GameSound> AllSounds() { foreach (GameSound s in Enum.GetValues(typeof(GameSound))) yield return s; }
        public static IEnumerable<GameLoop> AllLoops() { foreach (GameLoop l in Enum.GetValues(typeof(GameLoop))) yield return l; }
    }
}
