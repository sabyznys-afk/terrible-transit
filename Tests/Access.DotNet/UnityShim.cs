using System;
using System.IO;

// Stand-in for the few UnityEngine types GameKeys.cs needs, so the pure key-binding code and the F05 tests run on a plain .NET runner.
namespace UnityEngine
{
    public enum KeyCode
    {
        None,
        Backspace,
        Tab,
        Return,
        Escape,
        Space,
        UpArrow,
        DownArrow,
        LeftArrow,
        RightArrow,
        LeftShift,
        LeftControl,
        RightControl,
        KeypadEnter,
        Alpha0,
        Alpha1,
        Alpha2,
        Alpha3,
        Alpha4,
        Alpha5,
        Alpha6,
        Alpha7,
        Alpha8,
        Alpha9,
        A,
        B,
        C,
        D,
        E,
        F,
        G,
        H,
        I,
        J,
        K,
        L,
        M,
        N,
        O,
        P,
        Q,
        R,
        S,
        T,
        U,
        V,
        W,
        X,
        Y,
        Z,
        F1,
        F2,
        F3,
        F4,
        F5,
        F6,
        F7,
        F8,
        F9,
        F10,
        F11,
        F12,
        Mouse0,
        Mouse1,
        Mouse2,
        Mouse3,
        Mouse4,
        Mouse5,
        Mouse6,
        JoystickButton0,
        JoystickButton1,
        JoystickButton2,
        JoystickButton3,
        JoystickButton4,
        JoystickButton5,
        JoystickButton6,
        JoystickButton7,
        JoystickButton8,
        JoystickButton9,
        JoystickButton10,
        JoystickButton11,
        JoystickButton12,
        JoystickButton13,
        JoystickButton14,
        JoystickButton15,
        JoystickButton16,
        JoystickButton17,
        JoystickButton18,
        JoystickButton19
    }
    public static class Input
    {
        public static bool GetKey(KeyCode k) => false;
        public static bool GetKeyDown(KeyCode k) => false;
        public static float GetAxisRaw(string axis) => 0f;
    }
    public static class Time { public static int frameCount => 0; }
    public static class Application
    {
        public static string dataPath
        {
            get
            {
                var d = new DirectoryInfo(AppContext.BaseDirectory);
                while (d != null && !Directory.Exists(Path.Combine(d.FullName, "Game", "Assets"))) d = d.Parent;
                if (d == null) throw new InvalidOperationException("repository root not found above " + AppContext.BaseDirectory);
                return Path.Combine(d.FullName, "Game", "Assets");
            }
        }
    }
}

namespace TerribleTransit.Game
{
    /// <summary>Shim: only what KeyBindingsTests.cs touches (the real GameSettings needs PlayerPrefs). Kept equal to the real list by AccessibilityF05Tests reading the tables on disk.</summary>
    public static class GameSettings
    {
        public static readonly string[] Languages = { "en", "cs", "fr", "de", "es", "pt-BR", "zh-Hans", "ru" };
        public static string NextLanguage(string current) { int i = Array.IndexOf(Languages, current); return Languages[(i + 1) % Languages.Length]; }
    }
}
