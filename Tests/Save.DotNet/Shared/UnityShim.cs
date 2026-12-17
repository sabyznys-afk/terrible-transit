// Stand-in for the only UnityEngine members the engine-free save sources and tests touch. Test projects only, never the game.
using System;
using System.IO;
using System.Linq;
using System.Reflection;

namespace UnityEngine
{
    internal static class Application
    {
        static string Meta(string key) =>
            typeof(Application).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().FirstOrDefault(a => a.Key == key)?.Value;

        /// <summary>Stand-in for the game's Assets folder (golden fixtures are read from here).</summary>
        public static string dataPath => Meta("GameAssetsPath");
        public static string persistentDataPath => Path.Combine(Path.GetTempPath(), "tt_save_shim");
    }
}
