using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Threading;
using NUnit.Framework;
using TerribleTransit.TestSupport;

namespace TerribleTransit.Crew.Tests
{
    public class CrewMovementTests : CrewTestBase
    {
        static readonly CrewDoors Moving = CrewDoors.Moving;

        [Test] public void The_Real_Layout_Parses_Also_With_A_Decimal_Comma_Locale()
        {
            var before = Thread.CurrentThread.CurrentCulture;
            try
            {
                Thread.CurrentThread.CurrentCulture = new CultureInfo("cs-CZ");
                var l = CrewLayoutJson.Parse(LayoutText());
                Assert.AreEqual(8, l.stations.Length); Assert.AreEqual(24, l.seats.Length); Assert.AreEqual(2, l.doors.Length);
                Assert.AreEqual(15, l.solids.Length); Assert.AreEqual(4, l.roofSolids.Length);
                Assert.AreEqual(0.3f, l.crewRadius); Assert.AreEqual(7.11f, l.halfLength); Assert.AreEqual("front", l.doors[0].id);
            }
            finally { Thread.CurrentThread.CurrentCulture = before; }
            Assert.Throws<FormatException>(() => CrewLayoutJson.Parse("{\"halfWidth\": 1.18}"));
            Assert.Throws<FormatException>(() => CrewLayoutJson.Parse("not json"));
        }

        [Test] public void The_Overlap_Check_Of_These_Tests_Can_Fail()
        {
            var doors = CrewDoors.Stopped();
            Put(0, L.seats[10].x, L.seats[10].z); StringAssert.StartsWith("seat", Violation(Crew, 0, doors));
            Put(0, 1.0f, -3f); Assert.IsNotNull(Violation(Crew, 0, doors));
            Put(0, 0f, 0f); Put(1, 0.5f, 0f); Assert.AreEqual("crew 1", Violation(Crew, 0, doors));
            Put(1, 0f, 3f); Put(0, 1.0f, 1.3f); Assert.AreEqual("right wall", Violation(Crew, 0, doors));
            Assert.IsNull(Violation(Crew, 0, CrewDoors.Stopped(middleOpen: true)));
        }

        [Test] public void Walking_Into_Seats_Walls_And_Furniture_Stops_At_Contact()
        {
            float r = L.crewRadius;
            // seat at (-0.52, -3.55): its aisle face is x = -0.30
            Put(0, 0.2f, -3.55f); Move(0, -1f, 0f); Run(2f, Moving);
            AssertAt(0, -0.30f + r, -3.55f, 0.001f, "seat");
            // left wall in the standing bay
            Put(0, 0f, 0.35f); Move(0, -1f, 0f); Run(2f, Moving);
            AssertAt(0, -L.halfWidth + r, 0.35f, 0.001f, "left wall");
            // door pedestal beside the middle door: face x = 0.83
            Put(0, 0.2f, 0.35f); Move(0, 1f, 0f); Run(2f, Moving);
            Assert.AreEqual(1.005f - 0.175f - r, Crew[0].X, 0.001f, "door pedestal");
            // mechanic panel at the rear: face z = -6.86
            Put(0, 0f, -6.2f); Move(0, 0f, -1f); Run(2f, Moving);
            AssertAt(0, 0f, -6.86f + r, 0.001f, "mechanic panel");
            // dashboard on the kerb side: face z = 6.90
            Put(0, 0.3f, 6.2f); Move(0, 0f, 1f); Run(2f, Moving);
            AssertAt(0, 0.3f, 6.90f - r, 0.001f, "dashboard");
            AssertNoOverlap(Moving, "after walking into things");
        }

        [Test] public void Walking_Diagonally_Into_An_Obstacle_Slides_Along_It()
        {
            // mechanic panel, face z = -6.86
            Put(0, 0.5f, -6.2f); Move(0, -1f, -1f); Run(0.6f, Moving);
            Assert.AreEqual(-6.86f + L.crewRadius, Crew[0].Z, 0.001f, "against the panel");
            Assert.Less(Crew[0].X, -0.2f, "still moving along it");
            AssertNoOverlap(Moving, "sliding");
        }

        [Test] public void Nothing_Is_Tunnelled_At_A_Large_Time_Step_Or_Speed()
        {
            Use(new CrewWorld(L, new CrewTuning { WalkSpeed = 100f }));
            float r = L.crewRadius;
            // The driver partition is 4 cm thick (z 5.35 to 5.39); one step here asks for 100 m.
            Put(0, -0.8f, 6.0f); Move(0, 0f, -1f); Step(1f, Moving);
            AssertAt(0, -0.8f, 5.39f + r, 0.001f, "partition from the cockpit");
            Put(0, -0.44f, 4.6f); Move(0, 0f, 1f); Step(1000f, Moving);
            AssertAt(0, -0.44f, 5.22f - r, 0.001f, "navigator desk from the aisle");
            // closed door
            Put(0, 0.2f, 1.3f); Move(0, 1f, 0f); Step(1f, Moving);
            AssertAt(0, L.halfWidth - r, 1.3f, 0.001f, "closed door");
            // another crew member
            Put(0, 0.2f, -5f); Put(1, 0.2f, -3f); Move(0, 0f, 1f); Step(1f, Moving);
            AssertAt(0, 0.2f, -3f - 2f * r, 0.001f, "crew");
            AssertAt(1, 0.2f, -3f, 0f, "the standing one is not shoved");
            AssertNoOverlap(Moving, "after huge steps");
        }

        [Test] public void Two_Crew_Meeting_Head_On_In_The_Rear_Aisle_Block_Each_Other()
        {
            Put(0, 0.2f, -5f); Put(1, 0.2f, -3f);
            Move(0, 0f, 1f); Move(1, 0f, -1f);
            for (int frame = 0; frame < 300; frame++) { Step(Dt, Moving); AssertNoOverlap(Moving, "head on"); }
            Assert.AreEqual(2f * L.crewRadius, Crew[1].Z - Crew[0].Z, 0.01f, "touching");
            Assert.Less(Crew[0].Z, Crew[1].Z, "did not swap");
            // Even steering apart does not get them past each other here: there is no room.
            Move(0, 1f, 1f); Move(1, -1f, -1f);
            for (int frame = 0; frame < 600; frame++) { Step(Dt, Moving); AssertNoOverlap(Moving, "head on, steering"); }
            Assert.Less(Crew[0].Z, Crew[1].Z, "cannot pass in the 2+1 rows");
        }

        /// <summary>Two circles can pass only where two free centres, 2r apart across the bus, exist at the same z.</summary>
        [Test] public void Passing_Places_In_The_Cabin_Are_Measured()
        {
            var bands = new List<string>();
            float need = 2f * L.crewRadius, widestRear = 0f, from = float.NaN, last = 0f;
            for (int k = 0; ; k++)
            {
                float z = -L.halfLength + 0.01f * k;
                if (z > L.halfLength) break;
                float min = float.MaxValue, max = float.MinValue;
                for (float x = -L.halfWidth; x <= L.halfWidth; x += 0.002f)
                    if (World.IsWalkable(CrewLevel.Cabin, x, z, Moving)) { min = Math.Min(min, x); max = Math.Max(max, x); }
                float spread = max - min;
                if (z >= -5.8f && z <= -2.8f) widestRear = Math.Max(widestRear, spread);
                if (spread >= need) { if (float.IsNaN(from)) from = z; last = z; }
                else if (!float.IsNaN(from)) { bands.Add(string.Format(CultureInfo.InvariantCulture, "[{0:0.00}, {1:0.00}]", from, last)); from = float.NaN; }
            }
            if (!float.IsNaN(from)) bands.Add(string.Format(CultureInfo.InvariantCulture, "[{0:0.00}, {1:0.00}]", from, last));
            TestContext.Progress.WriteLine("PASSING z bands (m): " + string.Join(" ", bands));
            TestContext.Progress.WriteLine(string.Format(CultureInfo.InvariantCulture,
                "PASSING widest centre spread in rear 2+1 rows: {0:0.000} m, needed {1:0.000} m", widestRear, need));
            Assert.Less(widestRear, need, "no passing in the rear rows");
            Assert.IsNotEmpty(bands, "somewhere two people can pass");
        }

        [Test] public void Two_Crew_Can_Pass_In_The_Standing_Bay()
        {
            Put(0, -0.6f, -0.1f); Put(1, 0.2f, 1.0f);
            Move(0, 0f, 1f); Move(1, 0f, -1f);
            for (int frame = 0; frame < 90; frame++) { Step(Dt, Moving); AssertNoOverlap(Moving, "passing"); }
            Assert.Greater(Crew[0].Z, Crew[1].Z, "passed each other");
        }

        [Test] public void Hard_Braking_Pushes_Crew_Forward_And_Turns_Push_Sideways()
        {
            Put(0, 0.2f, -4f); Run(1f, Moving, 0f, -2f);
            AssertAt(0, 0.2f, -4f, 0f, "gentle braking is absorbed");
            Run(1f, Moving, 0f, -8f);
            Assert.Greater(Crew[0].Z, -3.4f, "braking throws forward");
            float afterBraking = Crew[0].Z;
            Run(2f, Moving);
            Assert.AreEqual(0f, Crew[0].PushZ, "the stumble ends");
            Assert.Less(Crew[0].Z - afterBraking, 0.6f);

            Put(0, 0f, 0.35f); Run(3f, Moving, 5f, 0f);
            Assert.AreEqual(-L.halfWidth + L.crewRadius, Crew[0].X, 0.001f, "bus accelerating to the right throws left, up to the wall");
            Assert.AreEqual(0f, Crew[0].PushX, 1e-3f, "the wall stops the stumble");

            Put(0, 0.2f, -4f); Put(1, 0.2f, -3f); Run(2f, Moving, 0f, -15f);
            AssertNoOverlap(Moving, "pushed into each other");
        }

        [Test] public void Braced_Crew_And_People_On_The_Kerb_Are_Not_Pushed_And_Stumbling_Slows_Walking()
        {
            Put(0, 0.2f, -4f); Crew[0].Braced = true;
            Put(1, 1.8f, 1.3f);
            Run(1f, CrewDoors.Stopped(false, true), 0f, -10f);
            AssertAt(0, 0.2f, -4f, 0f, "braced"); AssertAt(1, 1.8f, 1.3f, 0f, "kerb");

            // Walking backwards against a stumble is slower than free walking.
            Put(1, 0f, 3f); Put(0, 0.2f, -3f); Crew[0].PushZ = 1.5f; Move(0, 0f, -1f); Step(0.2f, Moving);
            float against = -3f - Crew[0].Z;
            Assert.Less(against, 0.2f * World.Tuning.WalkSpeed * 0.6f);
        }

        [Test] public void Bad_Input_Is_Sanitised()
        {
            Put(0, 0.2f, -4f); Move(0, float.NaN, float.PositiveInfinity); Run(0.5f, Moving, float.NaN, float.NegativeInfinity);
            AssertAt(0, 0.2f, -4f, 0f, "NaN and infinity do nothing");
            Move(0, 0f, 1e30f); Step(0.5f, Moving);
            AssertAt(0, 0.2f, -4f + 0.5f * World.Tuning.WalkSpeed, 0.001f, "long input is walking speed");
            Put(0, 0f, 0f); Move(0, 5f, 5f); Step(0.1f, Moving);
            Assert.AreEqual(0.1f * World.Tuning.WalkSpeed, (float)Math.Sqrt(Crew[0].X * Crew[0].X + Crew[0].Z * Crew[0].Z), 0.001f, "diagonal is not faster");
            var before = Crew[0];
            Step(float.NaN, Moving); Step(-1f, Moving);
            AssertAt(0, before.X, before.Z, 0f, "bad dt");
        }

        [Test] public void Broken_States_Are_Recovered_To_The_Nearest_Free_Point_Inside()
        {
            var seat = L.seats[16];   // (-0.52, -4.30)
            Put(0, seat.x, seat.z); Step(Dt, Moving);
            Assert.AreNotEqual(CrewEvents.None, Crew[0].Events & CrewEvents.Recovered);
            Assert.Less(Math.Abs(Crew[0].Z - seat.z) + Math.Abs(Crew[0].X - seat.x), 0.7f, "moved only a little");
            AssertNoOverlap(Moving, "out of a seat");

            Put(0, float.NaN, float.NaN); Put(1, 1000f, -1000f); Put(2, -1e30f, 1e30f); Put(3, 0.1f, -3f); Put(4, 0.1f, -3f);
            Put(5, 1.05f, -0.7f); Put(6, 0f, 20f, CrewLevel.Roof); Put(7, 0f, 0f, (CrewLevel)7); Crew[3].PushX = float.NaN;
            Step(Dt, Moving);
            AssertNoOverlap(Moving, "after recovery");
            AssertAt(3, 0.1f, -3f, 0f, "the first of an overlapping pair stays");
            Assert.AreEqual(CrewLevel.Roof, Crew[6].Level);
            Assert.AreEqual(CrewLevel.Cabin, Crew[7].Level);
            Assert.AreEqual(0f, Crew[3].PushX);
            for (int i = 0; i < 8; i++)
                if (i != 3) Assert.AreNotEqual(CrewEvents.None, Crew[i].Events & CrewEvents.Recovered, "crew " + i);

            Step(Dt, Moving);
            for (int i = 0; i < 8; i++) Assert.AreEqual(CrewEvents.None, Crew[i].Events, "stable afterwards " + i);
        }

        [Test] public void The_Step_Is_Deterministic()
        {
            var first = Play(1234); var second = Play(1234); var other = Play(99);
            CollectionAssert.AreEqual(first, second);
            CollectionAssert.AreNotEqual(first, other);
        }

        List<float> Play(int seed)
        {
            var random = SeededRng.Create(seed);
            for (int i = 0; i < 8; i++) World.Spawn(Crew, 8, i, CrewLevel.Cabin, 0f, -4f + i);
            var trace = new List<float>();
            for (int frame = 0; frame < 300; frame++)
            {
                for (int i = 0; i < 8; i++) Move(i, (float)random.NextDouble() * 2f - 1f, (float)random.NextDouble() * 2f - 1f);
                Step(Dt, CrewDoors.Stopped(true, true), 0f, frame % 100 < 20 ? -6f : 0f);
                foreach (var s in Crew) { trace.Add(s.X); trace.Add(s.Z); }
            }
            return trace;
        }

        [Test] public void Random_Input_Never_Leaves_Anyone_Overlapping()
        {
            int outside = 0, roof = 0, climbs = 0;
            for (int seed = 0; seed < 40; seed++)
            {
                var random = SeededRng.Create(seed);
                for (int i = 0; i < 8; i++)
                {
                    float x = i < 2 ? 0.5f : i < 4 ? 1.8f : 0f;
                    float z = i == 0 ? -0.7f : i == 1 ? -1.4f : i == 2 ? 1.3f : i == 3 ? 6.15f : 5f - i;
                    Assert.IsTrue(World.Spawn(Crew, 8, i, CrewLevel.Cabin, x, z));
                }
                var doors = CrewDoors.Stopped(true, true);
                if (seed % 2 == 0) { Put(2, 1.8f, 1.3f); Put(3, 1.8f, 6.15f); }
                var headingX = new float[8]; var headingZ = new float[8];
                float ax = 0f, az = 0f;
                for (int frame = 0; frame < 1500; frame++)
                {
                    if (random.Next(200) == 0) doors = random.Next(4) == 0 ? Moving : CrewDoors.Stopped(random.Next(3) > 0, random.Next(3) > 0);
                    if (random.Next(60) == 0) { ax = (float)random.NextDouble() * 20f - 10f; az = (float)random.NextDouble() * 20f - 10f; }
                    for (int i = 0; i < 8; i++)
                    {
                        if (random.Next(40) == 0) { headingX[i] = (float)random.NextDouble() * 3f - 1.5f; headingZ[i] = (float)random.NextDouble() * 3f - 1.5f; }
                        // The first two head for the hatch so the roof is exercised too.
                        if (i < 2 && frame % 400 < 200 && Crew[i].Level == CrewLevel.Cabin) { headingX[i] = L.hatch.x - Crew[i].X; headingZ[i] = L.hatch.z - Crew[i].Z; }
                        Inputs[i] = new CrewInput { MoveX = headingX[i], MoveZ = headingZ[i], Climb = random.Next(20) == 0 };
                    }
                    if (random.Next(300) == 0)
                    {
                        int victim = random.Next(8);
                        Crew[victim].X = random.Next(5) == 0 ? float.NaN : (float)random.NextDouble() * 6f - 3f;
                        Crew[victim].Z = (float)random.NextDouble() * 18f - 9f;
                    }
                    float dt = random.Next(50) == 0 ? (float)random.NextDouble() : Dt;
                    Step(dt, doors, ax, az);
                    AssertNoOverlap(doors, "seed " + seed + " frame " + frame);
                    for (int i = 0; i < 8; i++)
                    {
                        if (World.IsOutside(Crew[i])) outside++;
                        if (Crew[i].Level == CrewLevel.Roof) roof++;
                        if ((Crew[i].Events & (CrewEvents.ClimbedUp | CrewEvents.ClimbedDown)) != 0) climbs++;
                    }
                }
            }
            TestContext.Progress.WriteLine("FUZZ crew-frames outside " + outside + ", on roof " + roof + ", climbs " + climbs);
            Assert.Greater(outside, 1000, "the fuzz really went outside");
            Assert.Greater(roof, 1000, "the fuzz really used the roof");
        }

        [Test] public void The_Step_Allocates_Nothing()
        {
            var method = typeof(GC).GetMethod("GetAllocatedBytesForCurrentThread", BindingFlags.Public | BindingFlags.Static);
            if (method == null) Assert.Ignore("allocation counter not available on this runtime");
            var bytes = (Func<long>)Delegate.CreateDelegate(typeof(Func<long>), method);
            long probe = bytes(); var junk = new byte[4096];
            if (bytes() - probe < junk.Length) Assert.Ignore("allocation counter does not count on this runtime");

            for (int i = 0; i < 8; i++) World.Spawn(Crew, 8, i, CrewLevel.Cabin, 0f, -4f + i);
            var doors = CrewDoors.Stopped(true, true);
            Inputs[0] = new CrewInput { MoveZ = 1f, Climb = true };
            for (int i = 1; i < 8; i++) Move(i, 0.5f, -1f);
            Run(0.5f, doors);
            long before = bytes();
            long overhead = bytes() - before;
            before = bytes();
            for (int frame = 0; frame < 600; frame++)
            {
                Inputs[0].Climb = frame % 2 == 0;
                if (frame % 100 == 0) Crew[1].X = float.NaN;      // recovery path too
                World.Step(Crew, Inputs, 8, Dt, 3f, -9f, frame % 200 < 100 ? doors : CrewDoors.Moving);
            }
            long used = bytes() - before;
            TestContext.Progress.WriteLine("ALLOC bytes over 600 steps: " + used + ", counter overhead " + overhead);
            Assert.AreEqual(overhead, used);
        }
    }
}
