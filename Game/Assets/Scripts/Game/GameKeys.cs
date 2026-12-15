using System.Collections.Generic;
using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>
    /// The one place the menu and the depot read the keys they share (Esc, N, pad Start), so a PlayMode test can press a key through
    /// the same path a player's key takes. <see cref="Press"/> makes a key count as pressed for exactly one frame, the next one.
    /// </summary>
    public static class GameKeys
    {
        static readonly Dictionary<KeyCode, int> Injected = new Dictionary<KeyCode, int>();

        /// <summary>Key went down this frame (real keyboard or a test's <see cref="Press"/>).</summary>
        public static bool Down(KeyCode key) => Input.GetKeyDown(key) || IsInjected(key);

        /// <summary>Key is held this frame (real keyboard or a test's <see cref="Press"/>).</summary>
        public static bool Held(KeyCode key) => Input.GetKey(key) || IsInjected(key);

        /// <summary>For tests: the key reads as pressed in the next frame's Update calls, and only in that frame.</summary>
        public static void Press(KeyCode key) => Injected[key] = Time.frameCount + 1;

        /// <summary>For tests: forget every pressed key.</summary>
        public static void Reset() => Injected.Clear();

        static bool IsInjected(KeyCode key) => Injected.Count > 0 && Injected.TryGetValue(key, out int frame) && frame == Time.frameCount;
    }
}
