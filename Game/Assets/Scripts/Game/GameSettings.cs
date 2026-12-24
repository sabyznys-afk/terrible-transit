using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>What a player chooses once and keeps (PlayerPrefs).</summary>
    public sealed class GameSettings
    {
        public static readonly float[] UiScales = { 1f, 1.1f, 1.2f };
        /// <summary>Number of <see cref="TerribleTransit.UI.ColorVisionMode"/> values.</summary>
        public const int ColorVisionModes = 4;
        const string Prefix = "tt.";

        public string Language = "";          // "" = English, whatever the system's language is (owner rule, DR-0014)
        public string PlayerName = "";
        public string HostAddress = "127.0.0.1";
        public int UiScale;                   // index into UiScales
        public bool SteadyCamera;             // the camera does not lag behind the bus
        /// <summary>F05: the pad's two sticks trade places. Off by default (PlayerPrefs "tt.swapSticks").</summary>
        public bool SwapSticks;
        /// <summary>Manual gearbox (lever mode, off by default: the bus shifts itself). Only the local driver on a solo or host machine can use it.</summary>
        public bool ManualGearbox;
        /// <summary>F05: looking up and down is turned round (mouse and pad). Off by default (PlayerPrefs "tt.invertLook").</summary>
        public bool InvertLook;
        /// <summary>F05 A15: colour-blind mode (0 Off, 1 Deuteranopia, 2 Protanopia, 3 Tritanopia; <see cref="TerribleTransit.UI.ColorVisionMode"/>). Off by default (PlayerPrefs "tt.colorVision").</summary>
        public int ColorVision;
        /// <summary>F05 A11: no bus tilt or idle shake and no camera lag (visuals only, physics untouched). Off by default (PlayerPrefs "tt.reducedMotion").</summary>
        public bool ReducedMotion;
        /// <summary>F05: held actions (the clutch) switch on and off with one press each instead of being held. Off by default (PlayerPrefs "tt.holdToggle").</summary>
        public bool HoldAsToggle;
        public const string CameraFirst = "first", CameraThird = "third";
        /// <summary>Setting camera.mode: "first" (default, through your own eyes) or "third" (the chase view behind the bus).</summary>
        public string CameraMode = CameraFirst;
        public bool ThirdPerson => CameraMode == CameraThird;
        public bool VSync = true;
        public bool Fullscreen = true;
        /// <summary>Volume of each audio bus (Master, Music, Sfx, Ambience, Ui, VoiceChat) in steps of 0 to <see cref="VolumeSteps"/>.</summary>
        public int[] Volumes = { 10, 10, 10, 10, 10, 10 };
        public const int VolumeSteps = 10;
        public static float Volume01(int step) => Mathf.Clamp(step, 0, VolumeSteps) / (float)VolumeSteps;

        /// <summary>F05: the player's key map (PlayerPrefs "tt.bindings"). Load also makes it <see cref="KeyBindings.Active"/>.</summary>
        public KeyBindings Bindings = KeyBindings.Defaults();
        /// <summary>F05: show captions for sounds and barks (PlayerPrefs "tt.captions"). Off by default.</summary>
        public bool Captions;
        /// <summary>A07: play the generated music stems (candidates, nobody has approved them). Off by default (PlayerPrefs "tt.musicCandidates").</summary>
        public bool MusicCandidates;
        /// <summary>A07: play the generated sound candidates through the action sound bank instead of the placeholders. Off by default (PlayerPrefs "tt.soundCandidates").</summary>
        public bool SoundCandidates;
        /// <summary>F06: every language with a table in UI/Localization/Tables. en and cs are reviewed; the rest are machine translations.</summary>
        public static readonly string[] Languages = { "en", "cs", "fr", "de", "es", "pt-BR", "zh-Hans", "ru" };
        /// <summary>The language after <paramref name="current"/> in <see cref="Languages"/>, wrapping round; unknown goes to the first.</summary>
        public static string NextLanguage(string current)
        {
            int i = System.Array.IndexOf(Languages, current);
            return Languages[(i + 1) % Languages.Length];
        }

        public string Name => string.IsNullOrWhiteSpace(PlayerName) ? "Player" : PlayerName.Trim();
        public string EffectiveLanguage => Language != "" ? Language : "en";

        public static GameSettings Load() => new GameSettings
        {
            Language = PlayerPrefs.GetString(Prefix + "language", ""),
            PlayerName = PlayerPrefs.GetString(Prefix + "name", ""),
            HostAddress = PlayerPrefs.GetString(Prefix + "address", "127.0.0.1"),
            UiScale = Mathf.Clamp(PlayerPrefs.GetInt(Prefix + "uiScale", 0), 0, UiScales.Length - 1),
            SteadyCamera = PlayerPrefs.GetInt(Prefix + "steadyCamera", 0) == 1,
            CameraMode = PlayerPrefs.GetString(Prefix + "camera.mode", CameraFirst) == CameraThird ? CameraThird : CameraFirst,
            VSync = PlayerPrefs.GetInt(Prefix + "vsync", 1) == 1,
            Fullscreen = PlayerPrefs.GetInt(Prefix + "fullscreen", 1) == 1,
            Captions = PlayerPrefs.GetInt(Prefix + "captions", 0) == 1,
            SwapSticks = PlayerPrefs.GetInt(Prefix + "swapSticks", 0) == 1,
            ManualGearbox = PlayerPrefs.GetInt(Prefix + "manualGearbox", 0) == 1,
            InvertLook = PlayerPrefs.GetInt(Prefix + "invertLook", 0) == 1,
            ColorVision = Mathf.Clamp(PlayerPrefs.GetInt(Prefix + "colorVision", 0), 0, ColorVisionModes - 1),
            ReducedMotion = PlayerPrefs.GetInt(Prefix + "reducedMotion", 0) == 1,
            HoldAsToggle = PlayerPrefs.GetInt(Prefix + "holdToggle", 0) == 1,
            MusicCandidates = PlayerPrefs.GetInt(Prefix + "musicCandidates", 0) == 1,
            SoundCandidates = PlayerPrefs.GetInt(Prefix + "soundCandidates", 0) == 1,
            Bindings = KeyBindings.Parse(PlayerPrefs.GetString(Prefix + "bindings", "")),
        }.WithVolumes();

        GameSettings WithVolumes()
        {
            KeyBindings.Active = Bindings;
            ApplyControls();
            for (int i = 0; i < Volumes.Length; i++) Volumes[i] = Mathf.Clamp(PlayerPrefs.GetInt(Prefix + "volume" + i, Volumes[i]), 0, VolumeSteps);
            return this;
        }

        /// <summary>Hands the stick settings to the code that reads the pad.</summary>
        public void ApplyControls()
        {
            PlayerAxes.SwapSticks = SwapSticks; PlayerAxes.InvertLook = InvertLook;
            HoldToggle.Enabled = HoldAsToggle;
            TerribleTransit.UI.ColorVisionPalette.Mode = (TerribleTransit.UI.ColorVisionMode)Mathf.Clamp(ColorVision, 0, ColorVisionModes - 1);
        }

        public void Save()
        {
            PlayerPrefs.SetInt(Prefix + "swapSticks", SwapSticks ? 1 : 0);
            PlayerPrefs.SetInt(Prefix + "manualGearbox", ManualGearbox ? 1 : 0);
            PlayerPrefs.SetInt(Prefix + "invertLook", InvertLook ? 1 : 0);
            PlayerPrefs.SetInt(Prefix + "colorVision", ColorVision);
            PlayerPrefs.SetInt(Prefix + "reducedMotion", ReducedMotion ? 1 : 0);
            PlayerPrefs.SetInt(Prefix + "holdToggle", HoldAsToggle ? 1 : 0);
            PlayerPrefs.SetString(Prefix + "language", Language);
            PlayerPrefs.SetString(Prefix + "name", PlayerName);
            PlayerPrefs.SetString(Prefix + "address", HostAddress);
            PlayerPrefs.SetInt(Prefix + "uiScale", UiScale);
            PlayerPrefs.SetInt(Prefix + "steadyCamera", SteadyCamera ? 1 : 0);
            PlayerPrefs.SetString(Prefix + "camera.mode", ThirdPerson ? CameraThird : CameraFirst);
            PlayerPrefs.SetInt(Prefix + "vsync", VSync ? 1 : 0);
            PlayerPrefs.SetInt(Prefix + "fullscreen", Fullscreen ? 1 : 0);
            for (int i = 0; i < Volumes.Length; i++) PlayerPrefs.SetInt(Prefix + "volume" + i, Volumes[i]);
            PlayerPrefs.SetInt(Prefix + "captions", Captions ? 1 : 0);
            PlayerPrefs.SetInt(Prefix + "musicCandidates", MusicCandidates ? 1 : 0);
            PlayerPrefs.SetInt(Prefix + "soundCandidates", SoundCandidates ? 1 : 0);
            PlayerPrefs.SetString(Prefix + "bindings", (Bindings ?? KeyBindings.Defaults()).Serialize());
            PlayerPrefs.Save();
        }
    }
}
