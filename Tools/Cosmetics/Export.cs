using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using TerribleTransit.Cosmetics;

// Candidates only: procedural meshes made by project code, no third-party material. Nobody has approved them (see the log status column).
static class Export
{
    static int Main(string[] args)
    {
        bool verify = args.Length > 0 && args[0] == "--verify";
        string root = FindRoot();
        string dir = Path.Combine(root, "Documentation", "Production", "cosmetics_candidates");
        string logPath = Path.Combine(root, "Documentation", "COSMETICS_CANDIDATES_LOG.csv");
        var log = new StringBuilder("file,item_id,slot,generator,seed,triangles,licence,status,sha256\n");
        int bad = 0;
        foreach (var item in CosmeticCatalog.Default.Items)
        {
            var mesh = CosmeticModels.Build(item.Id);
            var bytes = new UTF8Encoding(false).GetBytes(mesh.ToObj(item.Id));
            string sha = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
            string rel = "Documentation/Production/cosmetics_candidates/" + item.Id + ".obj";
            log.Append(rel).Append(',').Append(item.Id).Append(',').Append(item.Slot).Append(",Game/Assets/Scripts/Cosmetics/CosmeticModels.cs,none (deterministic),")
               .Append(mesh.TriangleCount).Append(",\"original procedural code by project tools, no third-party material; licence to be set by owner (CC0 proposed)\",\"procedural, awaiting owner approval\",").Append(sha).Append('\n');
            string path = Path.Combine(root, rel.Replace('/', Path.DirectorySeparatorChar));
            if (verify) { if (!File.Exists(path) || !SameBytes(File.ReadAllBytes(path), bytes)) { Console.Error.WriteLine("MISMATCH " + item.Id); bad++; } }
            else { Directory.CreateDirectory(dir); File.WriteAllBytes(path, bytes); }
        }
        if (verify)
        {
            if (!File.Exists(logPath) || File.ReadAllText(logPath) != log.ToString()) { Console.Error.WriteLine("MISMATCH log"); bad++; }
            Console.WriteLine(bad == 0 ? "cosmetic candidates verified: 60" : "cosmetic candidates NOT verified: " + bad);
            return bad == 0 ? 0 : 1;
        }
        File.WriteAllText(logPath, log.ToString(), new UTF8Encoding(false));
        Console.WriteLine("wrote 60 candidates and the log");
        return 0;
    }

    static bool SameBytes(byte[] a, byte[] b) { if (a.Length != b.Length) return false; for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false; return true; }

    static string FindRoot()
    {
        var d = new DirectoryInfo(Directory.GetCurrentDirectory());
        while (d != null && !File.Exists(Path.Combine(d.FullName, "AGENTS.md"))) d = d.Parent;
        if (d == null) throw new InvalidOperationException("run from inside the repository");
        return d.FullName;
    }
}
