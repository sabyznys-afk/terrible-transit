using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using NUnit.Framework;
using TerribleTransit.Save;
using TerribleTransit.Save.KillTest;

namespace TerribleTransit.Save.ProcessKillTests
{
    /// <summary>
    /// E06 accept "0 corrupt in 200 forced-kill writes", S-10. A real child process (SaveKillWriter) saves generation
    /// after generation into one directory; the parent kills it (SIGKILL / TerminateProcess) at a random moment, 200
    /// times in a row on the SAME directory, so partial files left by one kill are still there for the next run.
    /// After every kill the store must load the primary file, and it must be exactly the last generation the child
    /// reported as saved ("old") or the one after it ("new", the write that was in flight). Corruption is judged by the
    /// real store checksum AND by a second, independent CRC-32 written in this file.
    ///
    /// Scope, stated honestly: this kills the PROCESS. It does not simulate power loss or an OS crash with unflushed
    /// disk cache; that needs a VM or a power-cut rig and is not covered. Kill timing is random, so the runs are not
    /// reproducible bit for bit; the seed only fixes the delays that are requested.
    /// </summary>
    [Category("Slow")]
    public class ProcessKillTests
    {
        public const int Runs = 200;
        const int Seed = 20261217;
        // PROVISIONAL: kill delay window after the child says READY, in microseconds. Tuned so that a clear share of kills lands inside a write.
        const int MaxDelayMicros = 40000;

        static string Meta(string key) =>
            typeof(ProcessKillTests).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().First(a => a.Key == key).Value;

        string _dir;
        [SetUp] public void SetUp() { _dir = Path.Combine(Path.GetTempPath(), "tt_save_kill_" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(_dir); }
        [TearDown] public void TearDown() { try { Directory.Delete(_dir, true); } catch (IOException) { } catch (UnauthorizedAccessException) { } }

        /// <summary>Independent bitwise CRC-32 (IEEE), deliberately not the table version used by the game.</summary>
        static uint IndependentCrc32(byte[] data, int count)
        {
            uint c = 0xFFFFFFFFu;
            for (int i = 0; i < count; i++)
            {
                c ^= data[i];
                for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? (c >> 1) ^ 0xEDB88320u : c >> 1;
            }
            return ~c;
        }

        /// <summary>The file ends with "crc32=XXXXXXXX\n" and the checksum covers every byte before that line.</summary>
        static bool FileChecksumIsGood(byte[] bytes)
        {
            var text = Encoding.UTF8.GetString(bytes);
            int at = text.LastIndexOf("\ncrc32=", StringComparison.Ordinal);
            if (at < 0 || !text.EndsWith("\n", StringComparison.Ordinal)) return false;
            int bodyLen = Encoding.UTF8.GetByteCount(text.Substring(0, at + 1));
            var stored = text.Substring(at + 7).TrimEnd('\n');
            return stored.Length == 8 && uint.TryParse(stored, System.Globalization.NumberStyles.AllowHexSpecifier, null, out uint s) && s == IndependentCrc32(bytes, bodyLen);
        }

        static string DotnetHost()
        {
            var h = Environment.GetEnvironmentVariable("DOTNET_HOST_PATH");
            return string.IsNullOrEmpty(h) ? "dotnet" : h;
        }

        sealed class Child
        {
            public Process Proc;
            public readonly List<long> Acks = new List<long>();
            public readonly ManualResetEventSlim Ready = new ManualResetEventSlim(false);
        }

        static Child Start(string dir, long firstGen)
        {
            var dll = Meta("WriterDll");
            Assert.IsTrue(File.Exists(dll), "child process not built: " + dll);
            var psi = new ProcessStartInfo(DotnetHost()) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true };
            psi.ArgumentList.Add(dll); psi.ArgumentList.Add(dir); psi.ArgumentList.Add(firstGen.ToString());
            var c = new Child { Proc = new Process { StartInfo = psi } };
            c.Proc.OutputDataReceived += (s, e) =>
            {
                if (e.Data == null) return;
                if (e.Data == "READY") c.Ready.Set();
                else if (e.Data.StartsWith("ACK ", StringComparison.Ordinal) && long.TryParse(e.Data.Substring(4), out long g)) lock (c.Acks) c.Acks.Add(g);
            };
            c.Proc.ErrorDataReceived += (s, e) => { };
            c.Proc.Start();
            c.Proc.BeginOutputReadLine(); c.Proc.BeginErrorReadLine();
            return c;
        }

        static void SleepMicros(long micros)
        {
            var sw = Stopwatch.StartNew();
            long ms = micros / 1000;
            if (ms > 1) Thread.Sleep((int)(ms - 1));
            var spin = new SpinWait();
            while (sw.Elapsed.TotalMilliseconds * 1000.0 < micros) spin.SpinOnce(-1);
        }

        static void CopyDir(string from, string to)
        {
            Directory.CreateDirectory(to);
            foreach (var f in Directory.GetFiles(from)) File.Copy(f, Path.Combine(to, Path.GetFileName(f)), true);
        }

        [Test, Timeout(900000)]
        public void Two_Hundred_Real_Process_Kills_Leave_No_Corrupt_Primary_And_Backups_Work()
        {
            var store = new CompanySaveStore(_dir);
            for (long g = 0; g < 4; g++) Assert.AreEqual(CompanySaveStore.SaveStatus.Saved, store.Save(KillDoc.Make(g))); // primary + 3 backups exist from the start
            var rng = new Random(Seed);
            long nextGen = 4;
            int killedMidWrite = 0, childSavedAtLeastOnce = 0, tempLeftBehind = 0, primaryWasInFlightWrite = 0, runsWithCorruptBackup = 0, backupFallbackChecked = 0;
            var failures = new List<string>();

            for (int run = 0; run < Runs; run++)
            {
                var child = Start(_dir, nextGen);
                try
                {
                    Assert.IsTrue(child.Ready.Wait(30000), "child never reported READY");
                    SleepMicros(rng.Next(0, MaxDelayMicros));
                }
                finally
                {
                    try { child.Proc.Kill(); } catch (InvalidOperationException) { }
                    child.Proc.WaitForExit(); // returns after stdout is drained, so every ACK the child managed to send is counted
                }
                long lastAck;
                lock (child.Acks) lastAck = child.Acks.Count > 0 ? child.Acks.Max() : nextGen - 1;
                if (child.Acks.Count > 0) childSavedAtLeastOnce++;

                var fresh = new CompanySaveStore(_dir); // a new store object = a new game start after the crash
                if (!File.Exists(fresh.PrimaryPath))
                    Assert.Fail("run " + run + ": primary missing after kill; directory holds: " + string.Join(", ", Directory.GetFiles(_dir).Select(f => Path.GetFileName(f) + "(" + new FileInfo(f).Length + ")")) + "; lastAck=" + lastAck);
                var primaryBytes = File.ReadAllBytes(fresh.PrimaryPath);
                var status = fresh.Load(out var doc);
                string problem = null;
                if (!FileChecksumIsGood(primaryBytes)) problem = "primary fails the independent CRC-32";
                else if (status != CompanySaveStore.LoadStatus.Loaded) problem = "load status " + status + ", expected Loaded (primary must survive a kill)";
                else if (!KillDoc.TryGetGen(doc, out long gen)) problem = "loaded document has no generation";
                else if (gen != lastAck && gen != lastAck + 1) problem = "generation " + gen + " is neither the last saved (" + lastAck + ") nor the one in flight";
                else if (!KillDoc.IsExactly(doc, gen)) problem = "generation " + gen + " loaded with wrong field contents";
                else
                {
                    if (gen == lastAck + 1) primaryWasInFlightWrite++;
                    nextGen = gen + 1;
                }
                if (File.Exists(fresh.TempPath)) tempLeftBehind++;
                if (File.Exists(fresh.TempPath) || (problem == null && doc != null && KillDoc.TryGetGen(doc, out long g2) && g2 == lastAck + 1)) killedMidWrite++;
                if (problem != null) { failures.Add("run " + run + ": " + problem); if (nextGen <= lastAck) nextGen = lastAck + 1; continue; }

                // Backups: take the directory as the crash left it, destroy the primary, and the store must fall back to a real older generation.
                var copy = Path.Combine(_dir + "_copy", "r" + run);
                CopyDir(_dir, copy);
                try
                {
                    int corruptBackups = 0;
                    for (int n = 1; n <= CompanySaveStore.BackupCount; n++)
                    {
                        var bp = fresh.BackupPath(n);
                        if (File.Exists(bp) && !FileChecksumIsGood(File.ReadAllBytes(bp))) corruptBackups++;
                    }
                    if (corruptBackups > 0) { runsWithCorruptBackup++; failures.Add("run " + run + ": a kill left a corrupt backup file (" + corruptBackups + ")"); }
                    var cs = new CompanySaveStore(copy);
                    File.Delete(cs.PrimaryPath);
                    var bstatus = cs.Load(out var bdoc);
                    backupFallbackChecked++;
                    if (bstatus != CompanySaveStore.LoadStatus.LoadedFromBackup) failures.Add("run " + run + ": primary destroyed, store answered " + bstatus + " instead of LoadedFromBackup");
                    else if (!KillDoc.TryGetGen(bdoc, out long bg) || !KillDoc.IsExactly(bdoc, bg) || bg > nextGen - 1 || bg < nextGen - 1 - 2 * CompanySaveStore.BackupCount)
                        failures.Add("run " + run + ": backup fallback produced an invalid document or one outside the expected generation window");
                }
                finally { try { Directory.Delete(copy, true); } catch (IOException) { } }
            }
            try { Directory.Delete(_dir + "_copy", true); } catch (DirectoryNotFoundException) { } catch (IOException) { }

            TestContext.Progress.WriteLine($"[S-10] runs={Runs} childSavedAtLeastOnce={childSavedAtLeastOnce} killedMidWrite={killedMidWrite} tempLeftBehind={tempLeftBehind} " +
                                           $"newGenerationWasLoaded={primaryWasInFlightWrite} runsWithACorruptBackupFile={runsWithCorruptBackup} backupFallbackChecked={backupFallbackChecked}");
            Assert.IsEmpty(failures, string.Join("\n", failures));
            // The check above would pass by construction if no kill ever interrupted a write, so insist that many did.
            // PROVISIONAL threshold: 20 of 200 runs must show evidence of a write in flight (a temp file, or the in-flight generation committed).
            Assert.GreaterOrEqual(killedMidWrite, 20, "too few kills landed inside a write; the run proves nothing, widen or shift the delay window");
            Assert.GreaterOrEqual(childSavedAtLeastOnce, 20, "the child almost never got to save; kills were too early");
            Assert.AreEqual(Runs, backupFallbackChecked);
        }
    }
}
