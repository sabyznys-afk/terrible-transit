using System;
using System.IO;
using System.IO.Compression;
using NUnit.Framework;
using TerribleTransit.CityGen;

/// <summary>Writes the plan maps for the documentation gallery: dotnet test --filter Name=Write_plan_maps</summary>
public class GalleryTests
{
    [Test, Explicit]
    public void Write_plan_maps()
    {
        var dir = Path.Combine(CityFixture.Root, "docs/img/city");
        Directory.CreateDirectory(dir);
        foreach (var seed in CityGenerationTests.Seeds) Save(Path.Combine(dir, $"plan_seed_{seed}.png"), CityFixture.Generate(seed, CatalogFile()));
        Save(Path.Combine(dir, "plan_seed_10001_again.png"), CityFixture.Generate(10001, CatalogFile()));
    }

    static AssetCatalog CatalogFile()
    {
        var path = Path.Combine(CityFixture.Root, "Game/Assets/Art/WN/City/Resources/city_catalog.txt");
        return File.Exists(path) ? AssetCatalog.Parse(File.ReadAllText(path)) : AssetCatalog.Empty;
    }

    static void Save(string path, CityPlan city)
    {
        var rgb = CityMap.Render(city, 1.6, out int w, out int h);
        var raw = new MemoryStream();
        for (int y = 0; y < h; y++) { raw.WriteByte(0); raw.Write(rgb, y * w * 3, w * 3); }
        var packed = new MemoryStream();
        using (var z = new ZLibStream(packed, CompressionLevel.Optimal, true)) z.Write(raw.ToArray(), 0, (int)raw.Length);
        using var f = File.Create(path);
        f.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }, 0, 8);
        var head = new byte[13];
        Big(head, 0, (uint)w); Big(head, 4, (uint)h); head[8] = 8; head[9] = 2;
        Chunk(f, "IHDR", head); Chunk(f, "IDAT", packed.ToArray()); Chunk(f, "IEND", new byte[0]);
    }

    static void Big(byte[] b, int at, uint v) { b[at] = (byte)(v >> 24); b[at + 1] = (byte)(v >> 16); b[at + 2] = (byte)(v >> 8); b[at + 3] = (byte)v; }

    static void Chunk(Stream f, string type, byte[] data)
    {
        var all = new byte[4 + data.Length];
        for (int i = 0; i < 4; i++) all[i] = (byte)type[i];
        Array.Copy(data, 0, all, 4, data.Length);
        var n = new byte[4]; Big(n, 0, (uint)data.Length); f.Write(n, 0, 4); f.Write(all, 0, all.Length);
        uint crc = 0xFFFFFFFF;
        foreach (var b in all) { crc ^= b; for (int k = 0; k < 8; k++) crc = (crc & 1) != 0 ? 0xEDB88320 ^ (crc >> 1) : crc >> 1; }
        Big(n, 0, ~crc); f.Write(n, 0, 4);
    }
}
