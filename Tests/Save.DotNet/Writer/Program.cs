using System;
using System.Diagnostics;
using TerribleTransit.Save;
using TerribleTransit.Save.KillTest;

// usage: SaveKillWriter <directory> <first generation>
// Prints READY, then saves generation after generation and prints "ACK <gen>" after each Save returns.
// Never exits on its own except after 120 s (safety net if the parent dies); the parent kills it.
internal static class Program
{
    static int Main(string[] args)
    {
        if (args.Length != 2 || !long.TryParse(args[1], out long gen)) { Console.Error.WriteLine("usage: SaveKillWriter <dir> <first generation>"); return 2; }
        var store = new CompanySaveStore(args[0]);
        Console.Out.WriteLine("READY"); Console.Out.Flush();
        var clock = Stopwatch.StartNew();
        while (clock.Elapsed.TotalSeconds < 120)
        {
            var status = store.Save(KillDoc.Make(gen));
            if (status != CompanySaveStore.SaveStatus.Saved) return 3;
            Console.Out.WriteLine("ACK " + gen); Console.Out.Flush();
            gen++;
        }
        return 0;
    }
}
