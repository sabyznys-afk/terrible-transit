using System;
using System.Globalization;

namespace TerribleTransit.Sim
{
    /// <summary>
    /// B03 runtime hook for the lurch coefficient k. Gameplay code reads <see cref="Shared"/>; settings UI or a debug console sets
    /// <see cref="K"/> (or calls <see cref="TryConsole"/> with "lurch.k 2.0" / "lurch.k reset"). Clamped by LurchForce. No player-visible text.
    /// </summary>
    public static class LurchTuning
    {
        public const string ConsoleCommand = "lurch.k";
        public static readonly LurchForce Shared = new LurchForce();
        public static event Action<float> Changed;

        public static float K
        {
            get => Shared.K;
            set { float before = Shared.K; Shared.K = value; if (Shared.K != before) Changed?.Invoke(Shared.K); }
        }

        public static void Reset() => K = LurchForce.DefaultK;

        /// <summary>Debug console entry point. Returns false for anything that is not a well-formed lurch.k command (k is left unchanged).</summary>
        public static bool TryConsole(string line)
        {
            if (string.IsNullOrWhiteSpace(line)) return false;
            var parts = line.Trim().Split(new[] { ' ', '\t', '=' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length != 2 || !string.Equals(parts[0], ConsoleCommand, StringComparison.OrdinalIgnoreCase)) return false;
            if (string.Equals(parts[1], "reset", StringComparison.OrdinalIgnoreCase)) { Reset(); return true; }
            if (!float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float k) || float.IsNaN(k) || float.IsInfinity(k)) return false;
            K = k; return true;
        }
    }
}
