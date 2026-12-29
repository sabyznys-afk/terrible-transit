using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using TerribleTransit.Contracts;

namespace TerribleTransit.Crew.Tests
{
    /// <summary>The real layout, helpers to drive the simulation, and an overlap check written independently of CrewWorld's geometry.</summary>
    public abstract class CrewTestBase
    {
        protected const float Dt = 1f / 60f;
        protected static readonly StationId[] AllStations = (StationId[])Enum.GetValues(typeof(StationId));

        protected CrewLayout L;
        protected CrewWorld World;
        protected CrewPathfinder Finder;
        protected CrewState[] Crew;
        protected CrewInput[] Inputs;

        protected static string LayoutText()
        {
            const string file = "Assets/Layout/city_bus_layout.json";   // Unity runs with the project folder as current directory
            foreach (var root in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
            {
                var path = Path.Combine(root, file);
                if (File.Exists(path)) return File.ReadAllText(path);
            }
            Assert.Fail("layout file not found: " + file);
            return null;
        }

        [SetUp]
        public void SetUp()
        {
            L = CrewLayoutJson.Parse(LayoutText());
            Use(new CrewWorld(L));
            Crew = new CrewState[8];
            Inputs = new CrewInput[8];
        }

        protected void Use(CrewWorld world) { World = world; Finder = new CrewPathfinder(world); }

        protected CrewState Put(int i, float x, float z, CrewLevel level = CrewLevel.Cabin)
        {
            Crew[i] = new CrewState { Active = true, Level = level, X = x, Z = z };
            return Crew[i];
        }

        protected void PutAtStation(int i, StationId id)
        {
            Assert.IsTrue(World.TryGetStationStand(id, out var level, out float x, out float z));
            Put(i, x, z, level);
        }

        protected void Step(float dt, CrewDoors doors, float ax = 0f, float az = 0f) => World.Step(Crew, Inputs, Crew.Length, dt, ax, az, doors);

        protected void Run(float seconds, CrewDoors doors, float ax = 0f, float az = 0f)
        {
            for (int n = (int)Math.Round(seconds / Dt); n > 0; n--) Step(Dt, doors, ax, az);
        }

        protected void Move(int i, float x, float z) => Inputs[i] = new CrewInput { MoveX = x, MoveZ = z };

        protected void AssertAt(int i, float x, float z, float within, string what)
        {
            Assert.AreEqual(x, Crew[i].X, within, what + " x");
            Assert.AreEqual(z, Crew[i].Z, within, what + " z");
        }

        /// <summary>Walks crew[i] along a route through the simulation; false if it does not arrive in 40 simulated seconds.</summary>
        protected bool Follow(int i, List<CrewWaypoint> path, CrewDoors doors)
        {
            var follower = new CrewPathFollower();
            for (int frame = 0; frame < 2400; frame++)
            {
                if (!follower.TryGetInput(World, Crew[i], path, Dt, out var input)) { Inputs[i] = default; return true; }
                Inputs[i] = input;
                Step(Dt, doors);
                Assert.AreEqual(CrewEvents.None, Crew[i].Events & CrewEvents.Recovered, "walking must never need recovery");
                AssertNoOverlap(doors, "while following a route");
            }
            return false;
        }

        // ---- independent overlap oracle ----

        const float Slack = 0.001f;

        static float Distance(float x, float z, float x0, float x1, float z0, float z1)
        {
            float dx = x - Math.Max(x0, Math.Min(x1, x)), dz = z - Math.Max(z0, Math.Min(z1, z));
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }

        protected string Violation(CrewState[] crew, int i, CrewDoors doors)
        {
            var s = crew[i];
            float r = L.crewRadius, min = r - Slack, hw = L.halfWidth, hl = L.halfLength, t = World.Tuning.WallThickness;
            if (float.IsNaN(s.X) || float.IsNaN(s.Z) || float.IsInfinity(s.X) || float.IsInfinity(s.Z)) return "not a number";
            if (s.Level == CrewLevel.Roof)
            {
                var w = L.roofWalk;
                if (s.X < w.x0 + min || s.X > w.x1 - min || s.Z < w.z0 + min || s.Z > w.z1 - min) return "off the roof walk";
            }
            else
            {
                float strip = t + World.Tuning.KerbDepth - min;
                if (Math.Abs(s.X) > hw + strip || Math.Abs(s.Z) > hl + strip) return "beyond the strip round the bus";
                if ((Math.Abs(s.X) > hw + t / 2f || Math.Abs(s.Z) > hl + t / 2f) && !doors.BusStopped) return "outside a moving bus";
                if (Distance(s.X, s.Z, -(hw + t), -hw, -hl, hl) < min) return "left wall";
                if (Distance(s.X, s.Z, -(hw + t), hw + t, -(hl + t), -hl) < min || Distance(s.X, s.Z, -(hw + t), hw + t, hl, hl + t) < min) return "end wall";
                // The right wall is everything except the passable door gaps.
                var gaps = new List<float[]>();
                for (int d = 0; d < L.doors.Length; d++)
                    if (doors.Passable(d)) gaps.Add(new[] { L.doors[d].z - L.doors[d].width / 2f, L.doors[d].z + L.doors[d].width / 2f });
                gaps.Sort((a, b) => a[0].CompareTo(b[0]));
                float from = -hl;
                foreach (var gap in gaps)
                {
                    if (Distance(s.X, s.Z, hw, hw + t, from, gap[0]) < min) return "right wall";
                    from = gap[1];
                }
                if (Distance(s.X, s.Z, hw, hw + t, from, hl) < min) return "right wall";
                foreach (var seat in L.seats)
                    if (Distance(s.X, s.Z, seat.x - L.seatWidth / 2f, seat.x + L.seatWidth / 2f, seat.z - L.seatLength / 2f, seat.z + L.seatLength / 2f) < min)
                        return "seat at " + seat.x + ", " + seat.z;
            }
            float floor = s.Level == CrewLevel.Roof ? L.roofY : L.floorY;
            foreach (var solid in s.Level == CrewLevel.Roof ? L.roofSolids : L.solids)
            {
                if (solid.y - solid.h / 2f >= floor + L.crewHeight || solid.y + solid.h / 2f <= floor) continue;
                if (Distance(s.X, s.Z, solid.x - solid.w / 2f, solid.x + solid.w / 2f, solid.z - solid.l / 2f, solid.z + solid.l / 2f) < min) return solid.id;
            }
            for (int j = 0; j < crew.Length; j++)
            {
                if (j == i || !crew[j].Active || crew[j].Level != s.Level) continue;
                float dx = s.X - crew[j].X, dz = s.Z - crew[j].Z;
                if (Math.Sqrt(dx * dx + dz * dz) < 2f * r - Slack) return "crew " + j;
            }
            return null;
        }

        protected void AssertNoOverlap(CrewDoors doors, string when)
        {
            for (int i = 0; i < Crew.Length; i++)
            {
                if (!Crew[i].Active) continue;
                var v = Violation(Crew, i, doors);
                if (v != null) Assert.Fail(when + ": crew " + i + " at " + Crew[i].X + ", " + Crew[i].Z + " (" + Crew[i].Level + ") overlaps " + v);
            }
        }
    }
}
