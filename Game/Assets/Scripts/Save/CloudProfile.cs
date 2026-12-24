using System;
using System.IO;

namespace TerribleTransit.Save
{
    /// <summary>E07: there is no cloud. Every access is "unreachable", so a sync changes nothing.</summary>
    public sealed class NoCloudBackend : ICloudBackend
    {
        public byte[] Read(string name) => throw new IOException("no cloud");
        public void Write(string name, byte[] data) => throw new IOException("no cloud");
    }

    /// <summary>E07: a name for this machine in save stamps, made once and kept beside the save. It says nothing about the player.</summary>
    public static class DeviceIdentity
    {
        public const string FileName = "device.id";

        public static string LoadOrCreate(string directory)
        {
            var path = Path.Combine(directory, FileName);
            if (File.Exists(path))
            {
                var kept = File.ReadAllText(path).Trim();
                if (SaveStamp.IsValidDeviceId(kept)) return kept;
            }
            var id = Guid.NewGuid().ToString("N").Substring(0, 16);
            Directory.CreateDirectory(directory);
            File.WriteAllText(path, id);
            return id;
        }
    }
}
