using System;
using System.Collections.Generic;
using TerribleTransit.Routes;

// Usage: RouteBake <inputDir> <outputDir>. Exit 0 = baked and validated, 1 = rejected (nothing written), 2 = usage.
static class Program
{
    static int Main(string[] args)
    {
        if (args.Length != 2) { Console.Error.WriteLine("usage: RouteBake <inputDir> <outputDir>"); return 2; }
        var issues = new List<string>();
        var result = RouteBaker.BakeDirectory(args[0], args[1], issues);
        foreach (var issue in issues) Console.WriteLine("issue: " + issue);
        if (!result.IsOk) { Console.WriteLine("bake failed: " + result); return 1; }
        Console.WriteLine("baked and validated");
        return 0;
    }
}
