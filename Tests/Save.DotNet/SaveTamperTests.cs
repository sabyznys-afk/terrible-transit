using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;
using TerribleTransit.Achievements;
using TerribleTransit.Cosmetics;
using TerribleTransit.Economy;
using TerribleTransit.Game;
using TerribleTransit.Levels;
using TerribleTransit.Meta;
using TerribleTransit.Save;
using TerribleTransit.Tutorial;

namespace TerribleTransit.Save.Tests
{
    /// <summary>
    /// J10 slice: tamper and fuzz tests for the company save parser and the field parsers inside it.
    /// Rules: never throw, never hang, never report Ok for a file whose checksum or content was altered.
    /// </summary>
    public class SaveTamperTests
    {
        const char Break = '\u001f';

        static byte[] GoldenBytes()
        {
            string assets = typeof(SaveTamperTests).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().First(a => a.Key == "GameAssetsPath").Value;
            return File.ReadAllBytes(Path.Combine(assets, "Scripts", "Save", "Tests", "EditMode", "Fixtures", "company_v1_all_fields.ttsave"));
        }

        static SaveDocument Golden() { Assert.AreEqual(SaveFormat.ParseResult.Ok, SaveFormat.TryParse(GoldenBytes(), out var d)); return d; }

        static string Dump(SaveDocument d) => d.Version + "\n" + string.Join("\n", d.Fields.Select(f => f.Key + "=" + f.Value));

        // the same bytes a valid file would have, with a correct checksum, for hand-built bodies
        static byte[] WithCrc(string body)
        {
            var b = Encoding.UTF8.GetBytes(body);
            return Encoding.UTF8.GetBytes(body + "crc32=" + Crc32.Compute(b, 0, b.Length).ToString("X8") + "\n");
        }

        static SaveFormat.ParseResult Parse(byte[] bytes, out SaveDocument doc)
        {
            SaveFormat.ParseResult r = default;
            SaveDocument d = null;
            Assert.DoesNotThrow(() => r = SaveFormat.TryParse(bytes, out d), "TryParse threw");
            doc = d; return r;
        }

        // ---------- flipped byte, truncation ----------

        [Test] public void Every_Flipped_Byte_Is_Refused_Or_Means_The_Same_Document()
        {
            var good = GoldenBytes(); var want = Dump(Golden());
            var sw = Stopwatch.StartNew(); int ok = 0;
            foreach (byte mask in new byte[] { 0x01, 0x20, 0x80, 0xFF })
                for (int i = 0; i < good.Length; i++)
                {
                    var bad = (byte[])good.Clone(); bad[i] ^= mask;
                    var r = Parse(bad, out var doc);
                    if (r == SaveFormat.ParseResult.Ok) { ok++; Assert.AreEqual(want, Dump(doc), "byte " + i + " mask " + mask + " changed the data but passed"); }
                }
            Assert.Less(sw.Elapsed.TotalSeconds, 30);
            // the only flips that may pass are ones that cannot change a value (hex letter case of the checksum digits)
            Assert.LessOrEqual(ok, 8 * 4, "unexpectedly many flips were accepted");
        }

        [Test] public void Every_Truncation_Is_Refused()
        {
            var good = GoldenBytes();
            for (int len = 0; len < good.Length; len++)
            {
                var cut = good.Take(len).ToArray();
                Assert.AreNotEqual(SaveFormat.ParseResult.Ok, Parse(cut, out _), "truncated to " + len);
            }
        }

        [Test] public void Appended_Garbage_Is_Refused()
        {
            var good = GoldenBytes();
            foreach (var extra in new[] { "x", "\n", "a=b\n", "crc32=00000000\n", "\0" })
            {
                var more = good.Concat(Encoding.UTF8.GetBytes(extra)).ToArray();
                Assert.AreNotEqual(SaveFormat.ParseResult.Ok, Parse(more, out _), extra);
            }
        }

        [Test] public void Wrong_Or_Malformed_Checksum_Is_Refused()
        {
            var body = "TTSAVE 1\ncash=5\n";
            var b = Encoding.UTF8.GetBytes(body); uint crc = Crc32.Compute(b, 0, b.Length);
            Assert.AreEqual(SaveFormat.ParseResult.Ok, Parse(Encoding.UTF8.GetBytes(body + "crc32=" + crc.ToString("X8") + "\n"), out _));
            foreach (var bad in new[] { (crc + 1).ToString("X8"), "00000000", "+" + crc.ToString("X7"), " " + crc.ToString("X7"), crc.ToString("X7"), crc.ToString("X8") + "0", "-" + crc.ToString("X7"), "0x" + crc.ToString("X6"), "", "ZZZZZZZZ", "１２３４５６７８" })
                Assert.AreNotEqual(SaveFormat.ParseResult.Ok, Parse(Encoding.UTF8.GetBytes(body + "crc32=" + bad + "\n"), out _), "[" + bad + "]");
            // a checksum line in the middle, and two checksum lines
            Assert.AreNotEqual(SaveFormat.ParseResult.Ok, Parse(WithCrc("TTSAVE 1\ncrc32=00000000\ncash=5\n"), out _));
            Assert.AreNotEqual(SaveFormat.ParseResult.Ok, Parse(Encoding.UTF8.GetBytes(body + "crc32=" + crc.ToString("X8") + "\ncrc32=" + crc.ToString("X8") + "\n"), out _));
        }

        // ---------- version ----------

        [Test] public void Wrong_Version_Headers()
        {
            foreach (var h in new[] { "TTSAVE -1", "TTSAVE 99999999999999999999", "TTSAVE 1.5", "TTSAVE", "TTSAVE ", "TTSAVE  1", "ttsave 1", "TTSAVE 0x1", "TTSAVE +1", "TTSAVE 1 2", "TTSAVE\t1", "XTSAVE 1", "\uFEFFTTSAVE 1", "TTSAVE ١", "" })
                Assert.AreNotEqual(SaveFormat.ParseResult.Ok, Parse(WithCrc(h + "\ncash=5\n"), out _), "[" + h + "]");
            // a plain future number is read fine, and migration then refuses it without throwing
            Assert.AreEqual(SaveFormat.ParseResult.Ok, Parse(WithCrc("TTSAVE 2147483647\ncash=5\n"), out var doc));
            Assert.AreEqual(SaveMigrations.Outcome.FutureVersion, SaveMigrations.Migrate(doc));
            Assert.AreEqual(SaveMigrations.Outcome.NoPath, SaveMigrations.Migrate(new SaveDocument(0)));
        }

        [Test] public void Future_Version_File_Is_Not_Overwritten_And_Damaged_Primary_Falls_Back()
        {
            var dir = Path.Combine(Path.GetTempPath(), "tt_tamper_" + Guid.NewGuid().ToString("N"));
            try
            {
                var store = new CompanySaveStore(dir);
                var doc = new SaveDocument(1); doc.Set("cash", "1");
                Assert.AreEqual(CompanySaveStore.SaveStatus.Saved, store.Save(doc));
                doc.Set("cash", "2"); store.Save(doc);
                // flip a byte in the primary: the backup must be used, never the damaged file
                var bytes = File.ReadAllBytes(store.PrimaryPath); bytes[bytes.Length / 2] ^= 0x04; File.WriteAllBytes(store.PrimaryPath, bytes);
                Assert.AreEqual(CompanySaveStore.LoadStatus.LoadedFromBackup, store.Load(out var back));
                Assert.AreEqual("1", back.Get("cash"));
                // a file from a newer build with intact checksum stays untouched
                var future = WithCrc("TTSAVE 77\ncash=9\n"); File.WriteAllBytes(store.PrimaryPath, future);
                Assert.AreEqual(CompanySaveStore.SaveStatus.RefusedFutureVersion, store.Save(doc));
                Assert.AreEqual(future, File.ReadAllBytes(store.PrimaryPath));
                // everything damaged: reported, not thrown
                foreach (var p in new[] { store.PrimaryPath, store.BackupPath(1), store.BackupPath(2), store.BackupPath(3) }) File.WriteAllBytes(p, new byte[] { 0xFF, 0x00, 0x13 });
                Assert.AreEqual(CompanySaveStore.LoadStatus.AllCorrupt, store.Load(out _));
            }
            finally { try { Directory.Delete(dir, true); } catch (IOException) { } }
        }

        // ---------- keys, slot names, duplicates ----------

        [Test] public void Path_Traversal_And_Odd_Keys_Never_Become_Fields()
        {
            foreach (var key in new[] { "../x", "..\\x", "a/b", "a\\b", "C:evil", "con\0", "UPPER", "a b", "", null, new string('a', 65), "crc32", "ключ", "a=b", "a\n", "../../etc/passwd" })
            {
                Assert.IsFalse(SaveFormat.IsValidKey(key), key ?? "null");
                Assert.Throws<ArgumentException>(() => new SaveDocument(1).Set(key, "v"));
                if (key == null || key.Contains("\n") || key.Contains("=") || key == "") continue;
                Assert.AreNotEqual(SaveFormat.ParseResult.Ok, Parse(WithCrc("TTSAVE 1\n" + key + "=v\n"), out _), key);
            }
            // values must stay single-line
            Assert.Throws<ArgumentException>(() => new SaveDocument(1).Set("k", "a\nb"));
            Assert.Throws<ArgumentException>(() => new SaveDocument(1).Set("k", "a\rb"));
            Assert.Throws<ArgumentException>(() => new SaveDocument(1).Set("k", null));
        }

        [Test] public void Duplicate_Keys_And_Bare_Lines_Are_Refused()
        {
            Assert.AreEqual(SaveFormat.ParseResult.BadLine, Parse(WithCrc("TTSAVE 1\ncash=1\ncash=2\n"), out _));
            Assert.AreEqual(SaveFormat.ParseResult.BadLine, Parse(WithCrc("TTSAVE 1\ncash\n"), out _));
            Assert.AreEqual(SaveFormat.ParseResult.BadLine, Parse(WithCrc("TTSAVE 1\n=1\n"), out _));
            Assert.AreEqual(SaveFormat.ParseResult.Ok, Parse(WithCrc("TTSAVE 1\ncash=\nname=a=b=c\n"), out var d));
            Assert.AreEqual("a=b=c", d.Get("name")); Assert.AreEqual("", d.Get("cash"));
        }

        [Test] public void Invalid_Utf8_And_Nul_Bytes_Do_Not_Throw()
        {
            foreach (var bytes in new[] { new byte[] { 0xFF }, new byte[] { 0xC0, 0xAF }, new byte[] { 0xED, 0xA0, 0x80 }, new byte[1], Enumerable.Repeat((byte)0, 5000).ToArray(), Encoding.UTF8.GetBytes("TTSAVE 1\n").Concat(new byte[] { 0xFF, 0x0A }).ToArray() })
                Assert.AreNotEqual(SaveFormat.ParseResult.Ok, Parse(bytes, out _));
            Assert.IsFalse(SaveFormat.TryPeekVersion(null, out _));
            Assert.IsFalse(SaveFormat.TryPeekVersion(new byte[] { 0xFF, 0xFE, 10 }, out _));
        }

        // ---------- huge counts and sizes ----------

        [Test] public void Many_Fields_Do_Not_Hang_The_Parser()
        {
            // 15,000 fields is below the limit and must still parse; the old list scan made this quadratic
            var sb = new StringBuilder("TTSAVE 1\n");
            for (int i = 0; i < 15000; i++) sb.Append("k").Append(i).Append("=v\n");
            var sw = Stopwatch.StartNew();
            Assert.AreEqual(SaveFormat.ParseResult.Ok, Parse(WithCrc(sb.ToString()), out var d));
            Assert.AreEqual(15000, d.Fields.Count);
            Assert.Less(sw.Elapsed.TotalSeconds, 5, "15,000 fields took " + sw.Elapsed.TotalSeconds + " s");

            // a file with far too many fields is refused, fast
            sb = new StringBuilder("TTSAVE 1\n");
            for (int i = 0; i < 400000; i++) sb.Append("k").Append(i).Append("=v\n");
            sw.Restart();
            Assert.AreNotEqual(SaveFormat.ParseResult.Ok, Parse(WithCrc(sb.ToString()), out _));
            Assert.Less(sw.Elapsed.TotalSeconds, 5, "400,000 fields took " + sw.Elapsed.TotalSeconds + " s");
        }

        [Test] public void Oversized_File_Is_Refused_And_One_Huge_Value_Is_Fine()
        {
            var big = new byte[SaveFormat.MaxFileBytes + 1];
            Assert.AreEqual(SaveFormat.ParseResult.TooLarge, Parse(big, out _));
            var sw = Stopwatch.StartNew();
            Assert.AreEqual(SaveFormat.ParseResult.Ok, Parse(WithCrc("TTSAVE 1\nblob=" + new string('x', 4 * 1024 * 1024) + "\n"), out var d));
            Assert.AreEqual(4 * 1024 * 1024, d.Get("blob").Length);
            Assert.Less(sw.Elapsed.TotalSeconds, 5);
        }

        [Test] public void Field_Operations_Stay_Consistent_After_Remove_And_Overwrite()
        {
            var d = new SaveDocument(1);
            for (int i = 0; i < 50; i++) d.Set("k" + i, i.ToString());
            Assert.IsTrue(d.Remove("k10")); Assert.IsFalse(d.Remove("k10")); Assert.IsFalse(d.Remove(null));
            d.Set("k20", "new"); d.Set("k99", "x");
            Assert.IsNull(d.Get("k10")); Assert.IsNull(d.Get(null));
            Assert.AreEqual("new", d.Get("k20")); Assert.AreEqual("x", d.Get("k99")); Assert.AreEqual("11", d.Get("k11")); Assert.AreEqual("49", d.Get("k49"));
            Assert.AreEqual(50, d.Fields.Count);
            Assert.AreEqual("k11", d.Fields[10].Key);     // order kept
        }

        // ---------- seeded random fuzz ----------

        [Test] public void Random_Mutations_Never_Throw_And_Never_Pass_Altered()
        {
            var good = GoldenBytes(); var want = Dump(Golden());
            var rnd = new Random(20261224); var sw = Stopwatch.StartNew(); int accepted = 0;
            for (int n = 0; n < 20000; n++)
            {
                var m = (byte[])good.Clone();
                int edits = 1 + rnd.Next(4);
                for (int e = 0; e < edits; e++)
                {
                    switch (rnd.Next(5))
                    {
                        case 0: m[rnd.Next(m.Length)] = (byte)rnd.Next(256); break;
                        case 1: m[rnd.Next(m.Length)] ^= (byte)(1 << rnd.Next(8)); break;
                        case 2: m = m.Take(rnd.Next(m.Length)).ToArray(); break;
                        case 3: { int at = rnd.Next(m.Length + 1); var ins = new byte[1 + rnd.Next(8)]; rnd.NextBytes(ins); m = m.Take(at).Concat(ins).Concat(m.Skip(at)).ToArray(); break; }
                        default: { int at = rnd.Next(m.Length); m = m.Take(at).Concat(m.Skip(at + 1 + rnd.Next(4))).ToArray(); break; }
                    }
                    if (m.Length == 0) break;
                }
                var r = Parse(m, out var doc);
                if (r == SaveFormat.ParseResult.Ok)
                {
                    accepted++;
                    // accepted means: a valid file. Its checksum matches whatever it says, so it must re-serialise to a file that parses to the same fields.
                    Assert.AreEqual(SaveFormat.ParseResult.Ok, SaveFormat.TryParse(SaveFormat.Serialize(doc), out var again));
                    Assert.AreEqual(Dump(doc), Dump(again));
                    if (Dump(doc) != want) Assert.Fail("a changed file passed the checksum at iteration " + n);
                }
            }
            Assert.Less(sw.Elapsed.TotalSeconds, 60);
            TestContext.WriteLine("random mutations accepted unchanged: " + accepted + " of 20000");
        }

        [Test] public void Random_Garbage_Never_Throws()
        {
            var rnd = new Random(7);
            for (int n = 0; n < 3000; n++)
            {
                var b = new byte[rnd.Next(0, 300)]; rnd.NextBytes(b);
                if (n % 3 == 0 && b.Length > 9) Encoding.ASCII.GetBytes("TTSAVE 1\n").CopyTo(b, 0);
                Assert.AreNotEqual(SaveFormat.ParseResult.Ok, Parse(b, out _));
                Assert.DoesNotThrow(() => SaveFormat.TryPeekVersion(b, out _));
            }
        }

        // ---------- hostile numbers inside the field parsers ----------

        static readonly string[] Hostile = { "NaN", "-1", "-0", "99999999999999999999", "2147483648", "-2147483649", "1e999", "-1e999", "Infinity", "-Infinity", "0x10", "1,5", "", " ", "١٢٣", "１２", "9" + "9999999999999999999999999999999999", "1e-999", "+5", "5.", ".5" };

        // replace each digit run (and each separator-delimited token) of the golden text with every hostile value in turn
        static IEnumerable<string> Mutants(string text)
        {
            foreach (Match m in Regex.Matches(text, @"-?\d+(\.\d+)?"))
                foreach (var h in Hostile)
                    yield return text.Substring(0, m.Index) + h + text.Substring(m.Index + m.Length);
            // whole value replaced
            foreach (var h in Hostile) yield return h;
            yield return new string('9', 5000); yield return string.Join(",", Enumerable.Repeat("1", 20000)); yield return string.Join("|", Enumerable.Repeat("1", 5000));
            yield return string.Join(";", Enumerable.Repeat("1:1:1:1", 5000));
        }

        static void NeverThrows(string name, IEnumerable<string> inputs, Action<string> parse)
        {
            var sw = Stopwatch.StartNew(); int n = 0;
            foreach (var s in inputs)
            {
                n++;
                try { parse(s); }
                catch (Exception e) { Assert.Fail(name + " threw " + e.GetType().Name + " on [" + (s.Length > 80 ? s.Substring(0, 80) + "..." : s) + "]: " + e.Message); }
            }
            Assert.Less(sw.Elapsed.TotalSeconds, 20, name + " took " + sw.Elapsed.TotalSeconds + " s for " + n + " inputs");
        }

        [Test] public void Company_Field_Parsers_Survive_Hostile_Numbers()
        {
            var d = Golden();
            NeverThrows("Company", Mutants(d.Get("company")), s => Company.TryParse(s, out _));
            NeverThrows("CompanyEconomy", Mutants(d.Get("economy").Replace(Break, '\n')), s => CompanyEconomy.TryParse(s, out _));
            NeverThrows("Garage", Mutants(d.Get("garage").Replace(Break, '\n')), s => Garage.TryParse(s, out _));
            NeverThrows("LevelProgress", Mutants(d.Get("levels")), s => LevelProgress.TryParse(s, out _));
            NeverThrows("LevelBest", Mutants(d.Get("levelbest")), s => { LevelProgress.TryParse(d.Get("levels"), out var p); p.ReadBest(s); });
            NeverThrows("Achievements", Mutants(d.Get("achievements")), s => AchievementProgress.TryParse(s, out _));
            NeverThrows("Tutorial", Mutants(d.Get(TutorialSave.Key)), s => { var doc = new SaveDocument(1); doc.Set(TutorialSave.Key, s); TutorialSave.Load(doc, new TutorialFlow(TutorialSteps.All)); });
            NeverThrows("Cosmetics", Mutants(d.Get(CosmeticLoadout.SaveKey)), s => CosmeticLoadout.Parse(CosmeticCatalog.Default, s, out _));
        }

        [Test] public void Rejected_Field_Text_Leaves_Safe_Defaults()
        {
            // a refused parse must not hand out a half-filled object: callers keep their defaults
            Assert.IsFalse(AchievementProgress.TryParse("1|first_shift,first_shift", out var a)); Assert.AreEqual(0, a.Count);
            Assert.IsFalse(AchievementProgress.TryParse("1|no_such_achievement", out a)); Assert.AreEqual(0, a.Count);
            Assert.IsFalse(AchievementProgress.TryParse(null, out a)); Assert.AreEqual(0, a.Count);
            Assert.IsFalse(LevelProgress.TryParse("1|NaN|-5|x", out var lp)); Assert.IsNotNull(lp);
        }
    }
}
