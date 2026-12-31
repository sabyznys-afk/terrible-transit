using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using TerribleTransit.Crew;

/// <summary>A layout file as the walking crew reads it, plus the few keys the crew does not need.</summary>
public sealed class BusData
{
    public readonly string Json;
    public readonly CrewLayout Layout;
    public BusData(string json) { Json = json; Layout = CrewLayoutJson.Parse(json); }

    public static BusData Of(string file) => new BusData(LayoutFiles.Read(file));

    public float Number(string name) => float.Parse(Regex.Match(Json, "\"" + name + "\"\\s*:\\s*(-?[0-9.]+)").Groups[1].Value, CultureInfo.InvariantCulture);

    public (float x, float z)[] Spots(string name)
    {
        var list = Regex.Match(Json, "\"" + name + "\"\\s*:\\s*\\[(.*?)\\]", RegexOptions.Singleline).Groups[1].Value;
        return Regex.Matches(list, "\"x\"\\s*:\\s*(-?[0-9.]+)\\s*,\\s*\"z\"\\s*:\\s*(-?[0-9.]+)").Cast<Match>()
            .Select(m => (float.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture), float.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture))).ToArray();
    }

    public int Count(string name) => Spots(name).Length;
}

public static class LayoutFiles
{
    public static string Read(string name)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Assets/Layout/" + name);
        Assert.IsTrue(File.Exists(path), "layout file not found: " + name);
        return File.ReadAllText(path);
    }
}
