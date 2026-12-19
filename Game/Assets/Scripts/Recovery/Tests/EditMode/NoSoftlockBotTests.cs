using System;
using System.Collections.Generic;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Levels;
using TerribleTransit.Meta;
using TerribleTransit.Sim;
using TerribleTransit.Stations;
using TerribleTransit.TestSupport;

namespace TerribleTransit.Recovery.EditModeTests
{
    /// <summary>
    /// J06: 1000 shifts played by hostile bots on the real shift, level, contract, recovery and free-driving logic. Every one must
    /// end (passed, failed, or the end of the line) with finite state. This is one process with seats; it does NOT cover the
    /// networked part (several clients, dropped packets, host migration): that needs J03's network bots.
    /// The one open-ended case is by design (DR-0014): free driving without a level has no clock, so a crew that keeps driving or
    /// sits at the wheel looking around is not ended. There the bots stop after <see cref="WalkAwaySec"/> and leave their seats.
    /// </summary>
    public sealed class NoSoftlockBotTests
    {
        const int Shifts = 1000;
        const float WalkAwaySec = 600f, Patience = 3600f;

        enum Mode { Level, Contract, Line, FreeDrive }
        enum Bot { Competent, Monkey, Garbage, SeatGriefer, Sleepers, ButtonMasher, Saboteur }

        static readonly float[] Junk = { float.NaN, float.PositiveInfinity, float.NegativeInfinity, float.MaxValue, float.MinValue, -1f, 0f, 1f, 1e9f, float.Epsilon };
        static float Any(Random rng) => rng.Next(2) == 0 ? Junk[rng.Next(Junk.Length)] : (float)(rng.NextDouble() * 4.0 - 2.0);

        static void Chaos(ShiftRig rig, Bot bot, Random rng)
        {
            var station = (StationId)rng.Next(8);
            switch (bot)
            {
                case Bot.Competent:
                    if (rng.Next(200) == 0) rig.Shift.Mechanic.Fault((MechanicFault)rng.Next(3));
                    break;
                case Bot.Monkey:
                    if (rng.Next(12) != 0) return;
                    switch (rng.Next(6))
                    {
                        case 0: rig.Shift.Damage.Strain((BusSystem)rng.Next(BusDamage.SystemCount), BusDamage.FailAt); break;
                        case 1: rig.Shift.Mechanic.Fault((MechanicFault)rng.Next(3)); break;
                        case 2: rig.Seat(station, rng.Next(2) == 0); break;
                        case 3: rig.Leave(station); break;
                        case 4: rig.Shift.DoorAction(rig.Speed); break;
                        default: rig.Steer = (float)(rng.NextDouble() * 2.0 - 1.0); break;
                    }
                    break;
                case Bot.Garbage:
                    if (rng.Next(4) != 0) return;
                    if (!rig.Manned[0]) rig.Seat(StationId.Driver);
                    rig.Raw = new DriverCommand
                    {
                        Valid = rng.Next(8) != 0, AgeSec = rng.Next(8) == 0 ? Any(rng) : 0f,
                        Input = new DriverInput { Throttle = Any(rng), Brake = rng.Next(3) == 0 ? Any(rng) : 0f, Steer = Any(rng), Clutch = rng.Next(4) == 0 ? Any(rng) : 0f, ShiftUp = rng.Next(3) == 0, ShiftDown = rng.Next(3) == 0 }
                    };
                    if (rng.Next(20) == 0) rig.Shift.Damage.Strain((BusSystem)rng.Next(BusDamage.SystemCount), BusDamage.FailAt);
                    break;
                case Bot.SeatGriefer:       // hops in and out of seats to keep resetting whatever waits for somebody
                    if (rng.Next(3) == 0) { if (rig.Manned[(int)station]) rig.Leave(station); else rig.Seat(station, rng.Next(2) == 0); }
                    if (rng.Next(100) == 0) rig.Shift.Mechanic.Fault((MechanicFault)rng.Next(3));
                    break;
                case Bot.Sleepers:          // everybody sits down and does nothing while things break
                    if (rng.Next(60) == 0) rig.Shift.Damage.Strain((BusSystem)rng.Next(BusDamage.SystemCount), BusDamage.FailAt);
                    if (rng.Next(60) == 0) rig.Shift.Mechanic.Fault((MechanicFault)rng.Next(3));
                    if (rng.Next(200) == 0) rig.Shift.Door.SetRamp(true, rig.Speed);
                    break;
                case Bot.ButtonMasher:
                    var s = rig.Shift;
                    s.DoorAction(rig.Speed); s.Door.SetRamp(rng.Next(2) == 0, rig.Speed); s.ConductorAction(); s.MechanicAction(rig.Speed); s.EntertainerAction();
                    s.GenreAction(); s.PaAction(); s.StrapLuggage(); s.Rule(rng.Next(2) == 0); s.RestCallAction();
                    if (rng.Next(50) == 0) rig.Seat(station);
                    break;
                default:                    // breaks everything, again and again
                    if (rng.Next(25) != 0) return;
                    for (int i = 0; i < BusDamage.SystemCount; i++) rig.Shift.Damage.Strain((BusSystem)i, BusDamage.FailAt);
                    rig.Shift.Mechanic.Fault((MechanicFault)rng.Next(3));
                    rig.Shift.Mechanic.Update(3000f, 0f, 0f, 1f);
                    break;
            }
            if (!rig.Roaming) return;
            if (rng.Next(300) == 0) rig.Drive.Bus.BackToRoad();
            if (rng.Next(300) == 0) rig.Drive.Bus.PlaceAt((float)(rng.NextDouble() * 200.0 - 100.0), (float)rng.NextDouble() * 3000f, rng.Next(360));
        }

        static RoamWorld World(float routeM, Random rng)
        {
            var road = new List<(float X, float Z)>();
            for (float z = 0f; z < routeM; z += 4f) road.Add((0f, z));
            road.Add((0f, routeM));
            var world = new RoamWorld(-60f, 60f, -30f, routeM + 30f, road, (x, z) => x > 45f);
            for (int i = 0; i < 40; i++)
                world.Add(new RoamBox((float)(rng.NextDouble() * 110.0 - 55.0), (float)rng.NextDouble() * routeM,
                    1f + (float)rng.NextDouble() * 6f, 1f + (float)rng.NextDouble() * 6f, (float)rng.NextDouble() * 6.28f));
            return world;
        }

        sealed class Tally
        {
            public int Passed, Failed, LineEnd, Towed, WalkedAway, Legs;
            public float Longest;
            public readonly HashSet<int> Levels = new HashSet<int>();
            public readonly HashSet<string> Mixes = new HashSet<string>();
            public readonly Dictionary<LevelFailReason, int> Reasons = new Dictionary<LevelFailReason, int>();
        }

        /// <summary>One whole shift, every leg of it. Returns null when it ended, else what was stuck or broken.</summary>
        static string Play(int seed, Tally tally, bool watchdog = true)
        {
            var rng = SeededRng.Create(seed * 97 + 5);
            var mode = (Mode)(seed % 4);
            var bot = (Bot)(seed / 4 % 7);
            bool roam = mode == Mode.FreeDrive || rng.Next(2) == 0;       // the played game drives freely, levels too
            LevelRun run = null;
            if (mode == Mode.Level)
            {
                int level = 1 + seed / 4 % LevelTable.Count;
                run = new LevelRun(LevelRules.For(level, rng.Next(2, 9)));
                tally.Levels.Add(level);
            }
            else if (mode == Mode.Contract)
                run = new LevelRun(FreeContracts.Generate((ulong)seed, (ContractTier)rng.Next(Enum.GetValues(typeof(ContractTier)).Length), rng.Next(2, 9)).Rules);
            tally.Mixes.Add(mode + "/" + bot + "/" + roam);

            float total = 0f, step = rng.Next(3) == 0 ? 0.25f : 0.2f;
            int legs = run == null ? 1 : run.Rules.Legs.Count;
            for (int leg = 0; leg < legs; leg++)
            {
                float length = run == null ? 1800f : run.Rules.Legs[leg].LengthM;
                int count = run == null ? rng.Next(3, 17) : run.Rules.Legs[leg].Stops;
                var stops = new float[count];
                for (int i = 0; i < count; i++) stops[i] = (length - (rng.Next(2) == 0 ? 5f : 60f)) * (i + 1) / count;
                float route = (float)Math.Ceiling(length / RouteConstants.ChunkLengthMeters) * RouteConstants.ChunkLengthMeters;

                // the real watchdog, a new one per leg as the game does; a level runs on road events, the others on either
                var rig = new ShiftRig(stops, route, seed + leg, watchdog, rng.Next(2) == 0, 0, run) { StepSec = step, Night = rng.Next(3) == 0 };
                if (roam) rig.EnableRoam(World(route, rng));
                if (bot == Bot.Competent) for (int s = 0; s < 8; s++) rig.Seat((StationId)s);
                else for (int s = 0; s < 8; s++) if (bot == Bot.Sleepers || rng.Next(2) == 0) rig.Seat((StationId)s, bot == Bot.Sleepers || rng.Next(3) == 0);

                bool walked = false;
                string bad = null;
                rig.Run(Patience, r =>
                {
                    if (run == null && r.Roaming && r.Time >= WalkAwaySec)
                    {
                        if (walked) return;
                        walked = true; tally.WalkedAway++; r.Raw = null;
                        for (int s = 0; s < 8; s++) r.Leave((StationId)s);
                        return;
                    }
                    if (bot == Bot.Competent && r.Roaming) r.Steer = r.Drive.Bus.AutopilotSteerCommand;
                    Chaos(r, bot, rng);
                    var p = r.Drive.Bus.Position;
                    if (!Finite(r.Speed) || !Finite(r.Distance) || !Finite(p.X) || !Finite(p.Z)) bad = "non-finite bus state at " + r.Time + " s";
                });
                total += rig.Time; tally.Legs++;
                if (bad == null && !rig.Ended) bad = "never ended: stop " + rig.Shift.NextStop + ", done " + rig.Shift.DoneCount + "/" + count + ", " + rig.Distance + " m, door " + rig.Shift.Door.State;
                if (bad == null && !Finite(rig.Speed)) bad = "ended with a non-finite speed";
                if (bad != null) return $"seed {seed} ({mode}, {bot}, roam {roam}, leg {leg}): {bad}";
                if (rig.Watchdog != null && rig.Watchdog.TowedToDepot) tally.Towed++;
                if (run == null) { tally.LineEnd++; break; }
                if (run.Status != LevelStatus.Running) break;
                if (run.Leg != leg + 1) return $"seed {seed}: the leg ended and the level neither moved on nor was judged";
            }
            tally.Longest = Math.Max(tally.Longest, total);
            if (run == null) return null;
            if (run.Status == LevelStatus.Running) return $"seed {seed} ({mode}, {bot}): every leg driven and the level is still running";
            if (run.ElapsedSec > run.Rules.TimeLimitSec + 1f) return $"seed {seed}: ran {run.ElapsedSec} s past a limit of {run.Rules.TimeLimitSec} s";
            if (run.Status == LevelStatus.Passed) tally.Passed++;
            else { tally.Failed++; tally.Reasons.TryGetValue(run.Reason, out int n); tally.Reasons[run.Reason] = n + 1; }
            return null;
        }

        static bool Finite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);

        [Test]
        public void A_Thousand_Hostile_Shifts_All_End()
        {
            var tally = new Tally();
            var stuck = new List<string>();
            for (int seed = 1; seed <= Shifts && stuck.Count < 10; seed++)
            {
                string problem;
                try { problem = Play(seed, tally); }
                catch (Exception e) { problem = $"seed {seed}: {e.GetType().Name}: {e.Message}\n{e.StackTrace}"; }
                if (problem != null) stuck.Add(problem);
            }
            var reasons = new List<string>();
            foreach (var kv in tally.Reasons) reasons.Add(kv.Key + " " + kv.Value);
            TestContext.Progress.WriteLine($"[J06] shifts={Shifts} legs={tally.Legs} passed={tally.Passed} failed={tally.Failed} ({string.Join(", ", reasons)}) " +
                $"ended-without-a-level={tally.LineEnd} towedToDepot={tally.Towed} walkedAway={tally.WalkedAway} levels={tally.Levels.Count} mixes={tally.Mixes.Count} longest={tally.Longest:0} s");
            Assert.IsEmpty(stuck, string.Join("\n", stuck));
            // the run must really have reached the things it claims to have tried
            Assert.AreEqual(LevelTable.Count, tally.Levels.Count, "levels played");
            Assert.Greater(tally.Passed, 0, "no level or contract was ever passed");
            Assert.Greater(tally.Failed, 0, "no level or contract was ever failed");
            Assert.Greater(tally.Towed, 0, "the last rung was never reached");
        }

        /// <summary>The bot must be able to find a softlock: the same shifts without the recovery layer leave many stuck.</summary>
        [Test]
        public void The_Bot_Does_Find_Stuck_Shifts_Without_The_Watchdog()
        {
            int stuck = 0;
            for (int seed = 2; seed <= 162; seed += 4) if (Play(seed, new Tally(), false) != null) stuck++;      // 41 shifts without a level
            TestContext.Progress.WriteLine($"[J06] control: {stuck} of 41 shifts without a level never ended without the watchdog");
            Assert.Greater(stuck, 5);
        }

        /// <summary>The documented open-ended case, pinned: free driving without a level stands for as long as the driver does.</summary>
        [Test]
        public void Free_Driving_Without_A_Level_Waits_For_A_Seated_Driver_And_Ends_Once_He_Leaves()
        {
            var rig = new ShiftRig(new[] { 300f, 600f, 900f }, 960f, 1);
            rig.EnableRoam(World(960f, SeededRng.Create(1)));
            rig.Seat(StationId.Driver, idle: true);
            Assert.IsFalse(rig.Run(900f), "by design: a driver looking around is not towed");
            Assert.IsTrue(rig.StandingByChoice);
            rig.Leave(StationId.Driver);
            Assert.IsTrue(rig.Run(rig.Time + 600f), "once the seat is empty the shift ends");
        }
    }
}
