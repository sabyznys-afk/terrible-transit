using System;
using System.Collections.Generic;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Events;
using TerribleTransit.Game;
using TerribleTransit.Levels;
using TerribleTransit.Sim;
using TerribleTransit.Stations;
using TerribleTransit.TestSupport;

namespace TerribleTransit.Recovery.EditModeTests
{
    /// <summary>
    /// E09 verify: 1000 seeded shifts in which a monkey breaks things, moves the crew about, lets them nod off and presses the wrong
    /// buttons. With the watchdog every one ends; the same shifts without it must leave many stuck, or the monkey proves nothing.
    /// </summary>
    public sealed class ChaosMonkeyShiftTests
    {
        const int Shifts = 1000;
        /// <summary>Simulated seconds; far longer than a clean run of the longest monkey route.</summary>
        const float Patience = 1800f, MonkeyEverySec = 4f;

        static ShiftRig Build(int seed, bool watchdog)
        {
            var rng = SeededRng.Create(seed);
            var stops = new float[rng.Next(3, 7)];
            float at = 0f;
            for (int i = 0; i < stops.Length; i++) stops[i] = at += 40f + (float)rng.NextDouble() * 120f;
            // some lines end right at the terminus, others run on past it
            float route = (float)Math.Ceiling((at + (rng.Next(2) == 0 ? 1f : 60f)) / RouteConstants.ChunkLengthMeters) * RouteConstants.ChunkLengthMeters;
            if (rng.Next(2) == 0) stops[stops.Length - 1] = route - 5f;
            int level = seed % 5 == 0 ? rng.Next(1, LevelTable.Count + 1) : 0;
            var rig = new ShiftRig(stops, route, seed, watchdog, seed % 2 == 0, level) { Night = rng.Next(3) == 0 };
            for (int s = 0; s < 8; s++) if (rng.Next(2) == 0) rig.Seat((StationId)s, rng.Next(3) == 0);
            return rig;
        }

        static void Monkey(ShiftRig rig, Random rng, List<EventSpec> events)
        {
            var station = (StationId)rng.Next(8);
            switch (rng.Next(12))
            {
                case 0: rig.Shift.Damage.Strain((BusSystem)rng.Next(BusDamage.SystemCount), BusDamage.FailAt); break;
                case 1: rig.Shift.Mechanic.Fault((MechanicFault)rng.Next(3)); break;
                case 2: if (rng.Next(4) == 0) rig.Shift.Mechanic.Update(3000f, 0f, 0f, 1f); break;      // the tank runs dry
                case 3: rig.Seat(station, rng.Next(2) == 0); break;
                case 4: rig.Leave(station); break;
                case 5: if (rig.Manned[(int)station]) rig.Idle[(int)station] = !rig.Idle[(int)station]; break;
                case 6: rig.Shift.DoorAction(rig.Speed); break;                                          // somebody hits the door button
                case 7: rig.Shift.Door.SetRamp(rng.Next(3) > 0, rig.Speed); break;
                case 8: rig.Steer = (float)(rng.NextDouble() * 2.0 - 1.0); break;
                case 9: rig.Runner.ForceStart(events[rng.Next(events.Count)].Id); break;
                case 10: if (!rig.Manned[0] && rig.Speed < DemoShift.DockSpeedMps) rig.Parked = true; break;   // a lost connection leaves it standing
                default: rig.Shift.EntertainerAction(); break;
            }
        }

        static bool Play(ShiftRig rig, int seed)
        {
            var rng = SeededRng.Create(seed * 31 + 1);
            var events = EventCatalog.All();
            float next = 1f;
            return rig.Run(Patience, r => { if (r.Time >= next) { next += MonkeyEverySec * (0.25f + 1.5f * (float)rng.NextDouble()); Monkey(r, rng, events); } });
        }

        [Test]
        public void Every_One_Of_A_Thousand_Chaos_Shifts_Ends()
        {
            var stuck = new List<int>();
            var steps = new int[Enum.GetValues(typeof(RecoveryStep)).Length];
            int towedHome = 0, endOfLine = 0, judged = 0;
            float overrun = 0f, longest = 0f;
            for (int seed = 1; seed <= Shifts; seed++)
            {
                var rig = Build(seed, true);
                if (!Play(rig, seed)) stuck.Add(seed);
                foreach (var o in rig.Orders) steps[(int)o.Step]++;
                if (rig.Watchdog.TowedToDepot) towedHome++; else if (rig.Shift.Finished) endOfLine++; else judged++;
                overrun = Math.Max(overrun, rig.MaxEventOverrunSec); longest = Math.Max(longest, rig.Time);
            }
            TestContext.Progress.WriteLine($"chaos: {Shifts} shifts, {endOfLine} to the end of the line, {towedHome} towed to the depot, {judged} level failed first, " +
                $"longest {longest:0} s; scooter {steps[(int)RecoveryStep.WalkOfShame]}, rest {steps[(int)RecoveryStep.RestStop]}, " +
                $"tow {steps[(int)RecoveryStep.TowAndFine]}, night quiet {steps[(int)RecoveryStep.NightQuiet]}");
            Assert.IsEmpty(stuck, "seeds that never ended");
            Assert.LessOrEqual(overrun, ShiftRig.Dt * 2f, "an event outlived its window");
            // the depot tow is the last resort and random trouble rarely gets that far; StuckShiftTests forces it
            foreach (RecoveryStep s in Enum.GetValues(typeof(RecoveryStep)))
                if (s != RecoveryStep.None && s != RecoveryStep.TowToDepot) Assert.Greater(steps[(int)s], 0, s + " never happened, so it was not tested");
            // recovery must get shifts going again, not just give up on them
            Assert.Greater(endOfLine, towedHome * 4, "too many shifts only ended at the depot");
        }

        [Test]
        public void The_Same_Shifts_Do_Get_Stuck_Without_The_Watchdog()
        {
            int stuck = 0;
            for (int seed = 1; seed <= 100; seed++) if (!Play(Build(seed, false), seed)) stuck++;
            TestContext.Progress.WriteLine($"chaos control: {stuck} of 100 shifts never ended without the watchdog");
            Assert.Greater(stuck, 10);
        }
    }
}
