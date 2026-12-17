using System;
using System.IO;
using NUnit.Framework;

namespace TerribleTransit.TestSupport
{
    /// <summary>
    /// J02: loads checked-in golden files. A missing golden is a test failure with the path, never a silent skip
    /// (a golden test that cannot find its file must not pass).
    /// </summary>
    public sealed class GoldenFile
    {
        readonly string _dir;

        public GoldenFile(string directory) { _dir = directory; }

        public string PathOf(string name) { return System.IO.Path.Combine(_dir, name); }

        public byte[] Bytes(string name)
        {
            var path = PathOf(name);
            Assert.IsTrue(File.Exists(path), "golden fixture missing: " + path);
            return File.ReadAllBytes(path);
        }

        public string Text(string name)
        {
            var path = PathOf(name);
            Assert.IsTrue(File.Exists(path), "golden fixture missing: " + path);
            return File.ReadAllText(path);
        }

        /// <summary>Walks up from the test run directory to find a repo file such as Tools/Simulation/x.json; fails if absent.</summary>
        public static string FindUpwards(string relative)
        {
            var dir = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
            while (dir != null)
            {
                var path = System.IO.Path.Combine(dir.FullName, relative);
                if (File.Exists(path)) return path;
                dir = dir.Parent;
            }
            Assert.Fail("repo file not found above the test directory: " + relative);
            return null;
        }
    }
}
