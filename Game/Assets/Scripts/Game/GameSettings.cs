using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>What a player chooses once and keeps (PlayerPrefs).</summary>
    public sealed class GameSettings
    {
        public static readonly float[] UiScales = { 1f, 1.1f, 1.2f };
        const string Prefix = "tt.";

        public string Language = "";          // "" = follow the system
        public string PlayerName = "";
        public string HostAddress = "127.0.0.1";
        public int UiScale;                   // index into UiScales
        public bool SteadyCamera;             // the camera does not lag behind the bus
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

        public string Name => string.IsNullOrWhiteSpace(PlayerName) ? "Player" : PlayerName.Trim();
        public string EffectiveLanguage => Language != "" ? Language : Application.systemLanguage == SystemLanguage.Czech ? "cs" : "en";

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
        }.WithVolumes();

        GameSettings WithVolumes()
        {
            for (int i = 0; i < Volumes.Length; i++) Volumes[i] = Mathf.Clamp(PlayerPrefs.GetInt(Prefix + "volume" + i, Volumes[i]), 0, VolumeSteps);
            return this;
        }

        public void Save()
        {
            PlayerPrefs.SetString(Prefix + "language", Language);
            PlayerPrefs.SetString(Prefix + "name", PlayerName);
            PlayerPrefs.SetString(Prefix + "address", HostAddress);
            PlayerPrefs.SetInt(Prefix + "uiScale", UiScale);
            PlayerPrefs.SetInt(Prefix + "steadyCamera", SteadyCamera ? 1 : 0);
            PlayerPrefs.SetString(Prefix + "camera.mode", ThirdPerson ? CameraThird : CameraFirst);
            PlayerPrefs.SetInt(Prefix + "vsync", VSync ? 1 : 0);
            PlayerPrefs.SetInt(Prefix + "fullscreen", Fullscreen ? 1 : 0);
            for (int i = 0; i < Volumes.Length; i++) PlayerPrefs.SetInt(Prefix + "volume" + i, Volumes[i]);
            PlayerPrefs.Save();
        }
    }
}
