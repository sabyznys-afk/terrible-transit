using System.Collections.Generic;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Routes;

namespace TerribleTransit.Sim.Tests
{
    /// <summary>Body damage: which zones a hit reaches, what it does to the driving, repair and the save text.</summary>
    public class BusBodyDamageTests
    {
        const float Dt = 1f / 60f, HalfL = 7.25f, HalfW = 1.275f;

        static BusRouteFollower Bus()
        {
            var specs = new List<string> { "id: r0\nstart: [0,0,0]\ngenerate:\n  kind: straight\n" };
            for (int i = 1; i < 4; i++) specs.Add("id: r" + i + "\ngenerate:\n  kind: straight\n");
            var line = new List<(float X, float Z)>();
            for (float z = 0f; z <= 600f; z += 4f) line.Add((0f, z));
            var world = new RoamWorld(-100f, 100f, -50f, 650f, line);
            world.Add(new RoamBox(30f, 100f, 6f, 6f, 0f));          // a house: its near face at z = 94
            var bus = new BusRouteFollower(new RouteSource("r", RouteBaker.BakeSpecs(specs).Value)) { AutoSteer = false };
            bus.EnableFreeRoam(world, HalfL, HalfW);
            return bus;
        }

        // drive at a held speed into the house and report the hardest hit
        static float Ram(float x, float speed, BusBodyDamage body)
        {
            var bus = Bus();
            Assert.IsTrue(bus.PlaceAt(x, 60f, 0f));
            bus.MaxAccelMps2 = 30f;
            var impact = new BusImpact();
            float hardest = 0f;
            for (int i = 0; i < 600; i++)
            {
                bus.TargetSpeedMps = speed; bus.Step(Dt);
                float hit = impact.Step(Dt, bus, body);
                if (hit > hardest) hardest = hit;
            }
            return hardest;
        }

        [Test]
        public void TheGridFindsTheSameSolidAsALookThroughThemAll()
        {
            var world = new RoamWorld(-500f, 500f, -500f, 500f, null);
            var rng = new System.Random(7);
            float Next(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            for (int i = 0; i < 3000; i++) world.Add(new RoamBox(Next(-200f, 200f), Next(-200f, 200f), Next(0.2f, 12f), Next(0.2f, 12f), Next(-3.2f, 3.2f)));
            for (int n = 0; n < 5000; n++)
            {
                float x = Next(-220f, 220f), z = Next(-220f, 220f);
                RoamBox? expected = null;
                foreach (var s in world.Solids)
                {
                    float dx = x - s.X, dz = z - s.Z;
                    if (System.Math.Abs(dx * s.Cos - dz * s.Sin) < s.HalfWidth && System.Math.Abs(dx * s.Sin + dz * s.Cos) < s.HalfLength) { expected = s; break; }
                }
                Assert.AreEqual(expected.HasValue, world.SolidAt(x, z, out var found), $"at {x}, {z}");
                if (expected.HasValue) { Assert.AreEqual(expected.Value.X, found.X); Assert.AreEqual(expected.Value.Z, found.Z); }
            }
        }

        [Test] public void A_Wall_At_30_Kph_Breaks_The_Front_And_Leaves_The_Rear()
        {
            var body = new BusBodyDamage();
            float closing = Ram(30f, 30f / 3.6f, body);
            Assert.AreEqual(30f / 3.6f, closing, 0.3f);
            Assert.AreEqual(3, body.Level(BusZone.FrontBumper));
            Assert.AreEqual(3, body.Level(BusZone.HeadlampLeft));
            Assert.AreEqual(3, body.Level(BusZone.HeadlampRight));
            Assert.AreEqual(2, body.Level(BusZone.Windscreen));
            Assert.AreEqual(0, body.Level(BusZone.RearBumper));
            Assert.AreEqual(0, body.Level(BusZone.SideLeft));
            Assert.Less(body.Points(BusZone.FrontBumper), BusBodyDamage.Max, "pushing on afterwards adds nothing");
        }

        [Test] public void A_Slow_Touch_Scratches_And_A_Very_Slow_One_Leaves_Nothing()
        {
            var body = new BusBodyDamage();
            Ram(30f, 0.8f, body);
            Assert.IsFalse(body.Any);
            Ram(30f, 10f / 3.6f, body);
            Assert.AreEqual(1, body.Level(BusZone.FrontBumper));
        }

        [Test] public void A_Walking_Pace_Bump_Is_At_Most_A_Scuff()
        {
            var body = new BusBodyDamage();
            Ram(30f, 6f / 3.6f, body);
            for (int i = 0; i < BusBodyDamage.ZoneCount; i++) Assert.LessOrEqual(body.Level((BusZone)i), 1, ((BusZone)i).ToString());
            Assert.AreEqual(0f, body.Points(BusZone.Windscreen));
            Assert.Less(body.Loss01, 0.03f);
            var h = body.Handling(null);
            Assert.AreEqual(1f, h.Power); Assert.AreEqual(1f, h.Brakes); Assert.AreEqual(0f, h.SteerPullDeg);
        }

        [Test] public void Slow_Knocks_Do_Not_Add_Up_Past_A_Scuff()
        {
            var body = new BusBodyDamage();
            var all = new[] { new BusContact(-1f, 1f, 2f), new BusContact(0f, 1f, 2f), new BusContact(1f, 1f, 2f), new BusContact(1f, 0f, 2f) };
            for (int i = 0; i < 40; i++) BusImpact.Apply(body, all, BusBodyDamage.HitPoints(2.4f), 2f);
            for (int i = 0; i < BusBodyDamage.ZoneCount; i++) Assert.LessOrEqual(body.Level((BusZone)i), 1, ((BusZone)i).ToString());
            Assert.AreEqual(0f, body.Points(BusZone.Windscreen), "glass stays whole at walking pace");
            Assert.AreEqual(0f, body.Points(BusZone.WindowsRight));
        }

        [Test] public void Under_Twenty_Kph_Nothing_Breaks_Off()
        {
            var body = new BusBodyDamage();
            for (int i = 0; i < 6; i++) Ram(30f, 18f / 3.6f, body);
            Assert.AreEqual(2, body.Level(BusZone.FrontBumper), "dented");
            for (int i = 0; i < BusBodyDamage.ZoneCount; i++) Assert.LessOrEqual(body.Level((BusZone)i), 2, ((BusZone)i).ToString());
        }

        [Test] public void A_Corner_Clip_Reaches_Only_That_Corner()
        {
            var body = new BusBodyDamage();
            Ram(23.2f, 30f / 3.6f, body);                            // only the right front corner overlaps the house
            Assert.Greater(body.Level(BusZone.HeadlampRight), 0);
            Assert.AreEqual(0, body.Level(BusZone.HeadlampLeft));
            Assert.AreEqual(0, body.Level(BusZone.TailLampRight));
        }

        [TestCase(1f, 0f, BusZone.SideRight)] [TestCase(-1f, 0f, BusZone.SideLeft)]
        [TestCase(1f, 0.85f, BusZone.DoorFront)] [TestCase(1f, 0.18f, BusZone.DoorMiddle)]
        [TestCase(1f, 0.6f, BusZone.WheelFrontRight)] [TestCase(-1f, -0.63f, BusZone.WheelRearLeft)]
        [TestCase(0f, -1f, BusZone.RearBumper)] [TestCase(-0.8f, -1f, BusZone.TailLampLeft)]
        [TestCase(0f, 1f, BusZone.FrontPanel)]
        public void A_Contact_Selects_Its_Zone(float u, float w, BusZone zone)
        {
            var body = new BusBodyDamage();
            BusImpact.Apply(body, new[] { new BusContact(u, w, 8f) }, BusBodyDamage.HitPoints(8f));
            Assert.Greater(body.Points(zone), BusBodyDamage.MediumAt, zone.ToString());
        }

        [Test] public void Consequences_Follow_The_Zones_And_Never_Stop_The_Bus()
        {
            var body = new BusBodyDamage();
            var sound = body.Handling(new BusDamage());
            Assert.AreEqual(1f, sound.Power); Assert.AreEqual(1f, sound.Brakes); Assert.AreEqual(0f, sound.SteerPullDeg);
            body.Add(BusZone.WheelFrontLeft, 70f);
            Assert.Less(body.Handling(null).SteerPullDeg, 0f, "pulls to the struck side");
            Assert.Less(body.Handling(null).Damping, 1f);
            body.Add(BusZone.RearBody, 70f);
            Assert.Less(body.Handling(null).Power, 1f);
            for (int i = 0; i < BusBodyDamage.ZoneCount; i++) body.Add((BusZone)i, 100f);
            var wreck = body.Handling(null);
            Assert.GreaterOrEqual(wreck.Power, BusBodyDamage.MinPower);
            Assert.GreaterOrEqual(wreck.Brakes, BusBodyDamage.MinBrakes);
            Assert.GreaterOrEqual(wreck.Damping, BusBodyDamage.MinDamping);
        }

        [Test] public void A_Head_On_Hit_At_30_Kph_Changes_The_Driving()
        {
            var body = new BusBodyDamage();
            Ram(30f, 30f / 3.6f, body);
            var h = body.Handling(null);
            Assert.AreNotEqual(0f, h.SteerPullDeg);
            Assert.Less(h.Brakes, 1f);
            var light = new BusBodyDamage();
            Ram(30f, 10f / 3.6f, light);
            Assert.AreEqual(0f, light.Handling(null).SteerPullDeg, "a scratched nose drives straight");
            Assert.AreEqual(1f, light.Handling(null).Brakes);
        }

        [Test] public void The_Nose_Pulls_To_The_Side_That_Took_More()
        {
            var left = new BusBodyDamage(); left.Add(BusZone.FrontPanel, 80f); left.Add(BusZone.HeadlampLeft, 40f);
            var right = new BusBodyDamage(); right.Add(BusZone.FrontPanel, 80f); right.Add(BusZone.HeadlampRight, 40f);
            Assert.Less(left.Handling(null).SteerPullDeg, 0f);
            Assert.Greater(right.Handling(null).SteerPullDeg, 0f);
        }

        [Test] public void A_Hit_Wears_The_Systems_Behind_The_Zones()
        {
            var body = new BusBodyDamage(); var systems = new BusDamage(); var before = new float[BusBodyDamage.ZoneCount];
            body.Add(BusZone.SideLeft, 50f);
            body.CopyPoints(before);
            body.Add(BusZone.HeadlampLeft, 80f); body.Add(BusZone.HeadlampRight, 80f);
            body.StrainSystems(systems, before);
            Assert.AreEqual(80f * BusBodyDamage.LightStrain, systems.Wear(BusSystem.Lights), "the pair of lamps counts once");
            Assert.AreEqual(0f, systems.Wear(BusSystem.Door));
            Assert.AreEqual(0f, systems.Wear(BusSystem.Tyres));
            body.CopyPoints(before);
            body.Add(BusZone.DoorFront, 100f); body.Add(BusZone.WheelRearLeft, 40f); body.Add(BusZone.RearBody, 40f);
            body.StrainSystems(systems, before);
            Assert.Greater(systems.Wear(BusSystem.Door), 0f);
            Assert.Greater(systems.Wear(BusSystem.Tyres), systems.Wear(BusSystem.Brakes));
            Assert.Greater(systems.Wear(BusSystem.Engine), 0f);
        }

        [Test] public void Repair_Costs_By_Damage_And_Makes_Sound()
        {
            var body = new BusBodyDamage();
            Assert.AreEqual(0, body.Price);
            body.Add(BusZone.Windscreen, 40f); int less = body.Price;
            body.Add(BusZone.Windscreen, 40f); Assert.Greater(body.Price, less);
            body.RepairAll();
            Assert.IsFalse(body.Any); Assert.AreEqual(0, body.Price); Assert.AreEqual(0f, body.Loss01);
        }

        [Test] public void The_Worst_Part_Is_Mended_First_And_The_Price_Is_The_Parts()
        {
            var body = new BusBodyDamage();
            Assert.IsFalse(body.TryWorst(out _));
            body.Add(BusZone.SideLeft, 7.9f);
            Assert.IsFalse(body.TryWorst(out _), "under a whole scratch there is nothing to mend");
            body.Add(BusZone.Windscreen, 65f); body.Add(BusZone.RearBumper, 30f);
            Assert.IsTrue(body.TryWorst(out var zone)); Assert.AreEqual(BusZone.Windscreen, zone);
            int whole = body.Price;
            Assert.AreEqual(whole, BusBodyDamage.PriceOf(BusZone.Windscreen, 65f) + BusBodyDamage.PriceOf(BusZone.RearBumper, 30f));
            body.Set(zone, 0f);
            Assert.IsTrue(body.TryWorst(out zone)); Assert.AreEqual(BusZone.RearBumper, zone);
            Assert.Less(body.Price, whole);
        }

        [Test] public void The_Hosts_Message_Brings_The_Same_Damage_And_Drives_The_Same()
        {
            var host = new BusBodyDamage();
            host.Add(BusZone.WheelFrontLeft, 61.7f); host.Add(BusZone.FrontPanel, 90f); host.Add(BusZone.SideRight, 7.6f);
            var client = new BusBodyDamage();
            Assert.IsTrue(client.DecodeWire(host.EncodeWire((int)BusZone.FrontPanel), out int next));
            Assert.AreEqual((int)BusZone.FrontPanel, next);
            for (int i = 0; i < BusBodyDamage.ZoneCount; i++) Assert.AreEqual(host.Level((BusZone)i), client.Level((BusZone)i), ((BusZone)i).ToString());
            var h = host.Handling(null); var c = client.Handling(null);
            Assert.AreEqual(h.SteerPullDeg, c.SteerPullDeg); Assert.AreEqual(h.Brakes, c.Brakes); Assert.AreEqual(h.Grip, c.Grip);

            var bad = host.EncodeWire(); bad[0] = 101;
            client.RepairAll();
            Assert.IsFalse(client.DecodeWire(bad, out _)); Assert.IsFalse(client.Any, "a refused message changes nothing");
            Assert.IsFalse(client.DecodeWire(new byte[5], out _));
            bad = host.EncodeWire(); bad[BusBodyDamage.ZoneCount] = BusBodyDamage.ZoneCount;
            Assert.IsFalse(client.DecodeWire(bad, out _));
            Assert.IsTrue(client.DecodeWire(host.EncodeWire(), out next)); Assert.AreEqual(BusBodyDamage.NoZone, next);
        }

        [Test] public void Body_Damage_Alone_Never_Destroys_The_Bus()
        {
            var body = new BusBodyDamage();
            Assert.AreEqual(0.8f, body.HealthAfter(0.8f));
            for (int i = 0; i < BusBodyDamage.ZoneCount; i++) body.Add((BusZone)i, BusBodyDamage.Max);
            Assert.AreEqual(BusBodyDamage.HealthFloor, body.HealthAfter(1f), 1e-6f);
            Assert.AreEqual(0.05f, body.HealthAfter(0.05f), 1e-6f, "the floor never gives back what wear took");
            Assert.AreEqual(0f, body.HealthAfter(0f));
        }

        [Test] public void The_Save_Text_Comes_Back()
        {
            var body = new BusBodyDamage(); body.Add(BusZone.MirrorRight, 42f); body.Add(BusZone.WheelRearRight, 7f);
            var books = new BusBodyBooks(); books.Store("city", body);
            Assert.IsTrue(BusBodyBooks.TryParse(books.Write(), out var back));
            var loaded = new BusBodyDamage(); back.Load("city", loaded);
            Assert.AreEqual(42f, loaded.Points(BusZone.MirrorRight)); Assert.AreEqual(7f, loaded.Points(BusZone.WheelRearRight));
            back.Load("another", loaded); Assert.IsFalse(loaded.Any, "a bus without a record is sound");
            Assert.IsFalse(BusBodyBooks.TryParse("1|city:1,x", out _));
            Assert.IsFalse(BusBodyBooks.TryParse("1|city:101", out _));
            Assert.IsTrue(BusBodyBooks.TryParse("1|city:5,9", out _), "an older, shorter list");
        }
    }
}
