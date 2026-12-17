using System;
using System.IO;

namespace TerribleTransit.TestSupport
{
    /// <summary>
    /// J02: a unique temp directory that is removed on Dispose. Use from [SetUp] / [TearDown] or a using block.
    /// Removal is best effort (a file still locked by the OS must not fail the test), matching the old hand-rolled code.
    /// </summary>
    public sealed class TempDirFixture : IDisposable
    {
        public string Path { get; }

        TempDirFixture(string path) { Path = path; }

        public static TempDirFixture Create(string prefix)
        {
            var path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), prefix + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(path);
            return new TempDirFixture(path);
        }

        /// <summary>Full path of a not yet created sub folder; pass create to make it.</summary>
        public string Sub(string name, bool create = false)
        {
            var p = System.IO.Path.Combine(Path, name);
            if (create) Directory.CreateDirectory(p);
            return p;
        }

        public void Dispose()
        {
            try { Directory.Delete(Path, true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
