using System;
using System.IO;

namespace UnityEngine
{
    /// <summary>Stand-in for UnityEngine.Application so the EditMode test file compiles and runs on a plain .NET runner: dataPath is Game/Assets of this repository.</summary>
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
