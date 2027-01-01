using System;
using NUnit.Framework;

namespace TerribleTransit.Sim.Tests
{
    /// <summary>The bus's windows pane by pane: speed thresholds, where a hit lands, faults, parts torn off, save, wire and repair.</summary>
    public class BusBodyGlassTests
    {
        const int Screen = BusGlazing.Windscreen;

        // one new knock of the outline at (u, w) at this speed, as BusImpact does it
        static void Hit(BusBodyDamage body, float u, float w, float kph) =>
            BusImpact.Apply(body, new[] { new BusContact(u, w, kph / 3.6f) }, BusBodyDamage.HitPoints(kph / 3.6f), kph / 3.6f);

        static float FlankAt(BusBodyDamage body, int pane) => body.Glazing.SideSpan(pane).Middle / body.Glazing.ContactHalfLength;

        static int Damaged(BusBodyDamage body)
        {
            int n = 0;
            for (int i = 0; i < BusGlazing.PaneCount; i++) if (body.Pane(i) != PaneStage.Intact) n++;
            return n;
        }

        [TestCase(8f)] [TestCase(13f)]
        public void Glass_Stays_Whole_Under_Fourteen_Kph(float kph)
        {
            var body = new BusBodyDamage();
            for (int i = 0; i < 20; i++) { Hit(body, 0f, 1f, kph); Hit(body, 1f, 0f, kph); Hit(body, 0f, -1f, kph); }
            Assert.AreEqual(0, Damaged(body));
        }

        [Test] public void Between_Fourteen_And_Twenty_Glass_Cracks_And_Never_Opens()
        {
            var body = new BusBodyDamage();
            for (int i = 0; i < 40; i++) { Hit(body, 0f, 1f, 18f); Hit(body, -1f, 0f, 18f); Hit(body, 0f, -1f, 18f); }
            Assert.AreEqual(PaneStage.Cracked, body.Pane(Screen));
            Assert.Greater(Damaged(body), 1);
            Assert.AreEqual(0, body.ShatteredCount);
        }

        [Test] public void The_Windscreen_Breaks_Step_By_Step_And_Hard_Hits_Open_It()
        {
            var body = new BusBodyDamage();
            Hit(body, 0f, 1f, 22f);
            Assert.AreEqual(PaneStage.Cracked, body.Pane(Screen), "a first hit cracks");
            Hit(body, 0f, 1f, 22f);
            Assert.AreEqual(PaneStage.Crazed, body.Pane(Screen), "the next one crazes it: it is laminated and holds");
            Hit(body, 0f, 1f, 22f);
            Assert.AreEqual(PaneStage.Shattered, body.Pane(Screen));
            var fast = new BusBodyDamage();
            Hit(fast, 0f, 1f, 45f);
            Assert.AreEqual(PaneStage.Shattered, fast.Pane(Screen), "one hit at speed is enough");
        }

        [Test] public void A_Tempered_Window_Goes_From_Cracked_To_Shattered()
        {
            Assert.AreEqual(PaneStage.Shattered, BusBodyDamage.StageOf(BusGlazing.FirstLeft, BusBodyDamage.HeavyAt));
            Assert.AreEqual(PaneStage.Shattered, BusBodyDamage.StageOf(BusGlazing.DoorFront, BusBodyDamage.HeavyAt));
            Assert.AreEqual(PaneStage.Crazed, BusBodyDamage.StageOf(Screen, BusBodyDamage.HeavyAt));
            Assert.AreEqual(PaneStage.Intact, BusBodyDamage.StageOf(Screen, BusBodyDamage.LightAt - 0.5f));
            Assert.AreEqual(PaneStage.Chipped, BusBodyDamage.StageOf(Screen, BusBodyDamage.LightAt));
        }

        [Test] public void A_Side_Hit_Breaks_The_Window_That_Was_Struck()
        {
            var body = new BusBodyDamage();
            int pane = BusGlazing.FirstLeft + 2;
            Hit(body, -1f, FlankAt(body, pane), 40f);
            Assert.IsTrue(body.Shattered(pane));
            Assert.AreEqual(1, Damaged(body), "localised: the others are whole");
            Assert.GreaterOrEqual(body.Level(BusZone.WindowsLeft), 2, "its zone is damaged, so it can be mended");
            Assert.AreEqual(0, body.Level(BusZone.WindowsRight));
        }

        [Test] public void Door_Glass_Rear_Window_And_Windscreen_Are_Their_Own_Panes()
        {
            var body = new BusBodyDamage();
            Hit(body, 1f, body.Glazing.DoorFrontZ / body.Glazing.ContactHalfLength, 40f);
            Assert.IsTrue(body.Shattered(BusGlazing.DoorFront));
            Assert.AreEqual(PaneStage.Intact, body.Pane(BusGlazing.DoorMiddle));
            Assert.AreEqual(PaneStage.Intact, body.Pane(Screen));
            body.RepairAll();
            Hit(body, 0f, -1f, 40f);
            Assert.IsTrue(body.Shattered(BusGlazing.RearWindow));
            Assert.AreEqual(1, Damaged(body));
        }

        [Test] public void Every_Bus_Has_Its_Own_Windows()
        {
            foreach (var g in new[] { BusGlazing.City, BusGlazing.Minibus, BusGlazing.Regional, BusGlazing.Highway, BusGlazing.Party })
            {
                var body = new BusBodyDamage { Glazing = g };
                Assert.LessOrEqual(g.Left.Length, BusGlazing.MaxPerSide, g.Name);
                Assert.LessOrEqual(g.Right.Length, BusGlazing.MaxPerSide, g.Name);
                Assert.IsFalse(g.Exists(BusGlazing.FirstRight + g.Right.Length), g.Name);
                body.SetPane(BusGlazing.FirstRight + g.Right.Length, 90f);
                Assert.AreEqual(0, Damaged(body), "a window the bus does not have cannot break");
                Assert.AreSame(g, BusGlazing.For("TT_" + g.Name));
            }
            Assert.AreSame(BusGlazing.City, BusGlazing.For("TT_CityBus14R2"));
            Assert.AreSame(BusGlazing.City, BusGlazing.For(null));
        }

        [Test] public void Repair_Mends_The_Panes_Of_The_Zone_It_Mends()
        {
            var body = new BusBodyDamage();
            body.SetPane(Screen, 95f); body.SetPane(BusGlazing.FirstRight + 1, 80f); body.SetPane(BusGlazing.DoorMiddle, 70f); body.SetPane(BusGlazing.RearWindow, 70f);
            Assert.AreEqual(4, body.ShatteredCount);
            body.Set(BusZone.WindowsRight, 0f);
            Assert.AreEqual(PaneStage.Intact, body.Pane(BusGlazing.FirstRight + 1));
            Assert.AreEqual(3, body.ShatteredCount, "the other openings stay until their zones are mended");
            Assert.IsTrue(body.TryWorst(out var zone));
            body.Set(zone, 0f);
            body.RepairAll();
            Assert.AreEqual(0, Damaged(body));
        }

        [Test] public void Broken_Panes_Come_Back_From_The_Books()
        {
            var body = new BusBodyDamage(); body.SetPane(BusGlazing.FirstLeft + 3, 77f); body.SetPane(Screen, 40f);
            var books = new BusBodyBooks(); books.Store("city", body);
            Assert.IsTrue(BusBodyBooks.TryParse(books.Write(), out var back), "the zones field keeps its old form");
            Assert.IsTrue(back.ReadGlass(books.WriteGlass()));
            var loaded = new BusBodyDamage(); back.Load("city", loaded);
            for (int i = 0; i < BusGlazing.PaneCount; i++) Assert.AreEqual(body.Pane(i), loaded.Pane(i), "pane " + i);
            back.Load("another", loaded); Assert.AreEqual(0, Damaged(loaded));
            Assert.IsFalse(back.ReadGlass("1|city:1,x"));
            Assert.IsFalse(back.ReadGlass("2|city:1"));
            back.Load("city", loaded); Assert.IsTrue(loaded.Shattered(BusGlazing.FirstLeft + 3), "a refused field changes nothing");
        }

        [Test] public void An_Older_Save_Shows_Cracks_But_No_Hole()
        {
            Assert.IsTrue(BusBodyBooks.TryParse("1|city:0,0,100,0,0,0,0,0,0,100,100", out var books));
            var body = new BusBodyDamage(); books.Load("city", body);
            Assert.Greater(Damaged(body), 1);
            Assert.AreEqual(0, body.ShatteredCount);
        }

        [Test] public void A_Pane_Whose_Zone_Was_Mended_Elsewhere_Is_Whole()
        {
            // an older build mends the zone and leaves the pane field as it was
            var body = new BusBodyDamage(); body.SetPane(BusGlazing.FirstLeft, 77f);
            var books = new BusBodyBooks(); books.Store("city", body);
            string glass = books.WriteGlass();
            Assert.IsTrue(BusBodyBooks.TryParse("1|city:0", out var older));
            Assert.IsTrue(older.ReadGlass(glass));
            older.Load("city", body);
            Assert.AreEqual(0, Damaged(body));
        }

        [Test] public void The_Hosts_Message_Brings_The_Same_Panes()
        {
            var host = new BusBodyDamage();
            host.SetPane(Screen, 61.4f); host.SetPane(BusGlazing.FirstRight + 4, 99f); host.SetPane(BusGlazing.DoorFront, 33f);
            var wire = host.EncodeWire();
            Assert.AreEqual(BusBodyDamage.WireBytes, wire.Length);
            var client = new BusBodyDamage();
            Assert.IsTrue(client.DecodeWire(wire, out _));
            for (int i = 0; i < BusGlazing.PaneCount; i++) Assert.AreEqual(host.Pane(i), client.Pane(i), "pane " + i);
            var bad = host.EncodeWire(); bad[BusBodyDamage.ZoneWireBytes] = 101;
            client.RepairAll();
            Assert.IsFalse(client.DecodeWire(bad, out _)); Assert.AreEqual(0, Damaged(client));
            var zonesOnly = new byte[BusBodyDamage.ZoneWireBytes];
            Array.Copy(wire, zonesOnly, zonesOnly.Length);
            Assert.IsTrue(client.DecodeWire(zonesOnly, out _), "a host without panes");
            Assert.AreEqual(0, client.ShatteredCount);
            host.RepairAll();
            Assert.IsTrue(client.DecodeWire(host.EncodeWire(), out _)); Assert.AreEqual(0, Damaged(client));
        }

        [Test] public void Bumpers_And_Mirrors_Come_Off_Only_At_High_Severity()
        {
            var body = new BusBodyDamage();
            body.Add(BusZone.FrontBumper, BusBodyDamage.DetachAt - 0.5f); body.Add(BusZone.SideLeft, 100f);
            Assert.IsFalse(body.Detached(BusZone.FrontBumper), "hanging, not gone");
            Assert.AreEqual(3, body.Level(BusZone.FrontBumper));
            Assert.IsFalse(body.Detached(BusZone.SideLeft), "panels do not come off");
            body.Add(BusZone.FrontBumper, 1f); body.Add(BusZone.MirrorRight, 95f);
            Assert.IsTrue(body.Detached(BusZone.FrontBumper)); Assert.IsTrue(body.Detached(BusZone.MirrorRight));
            var slow = new BusBodyDamage();
            for (int i = 0; i < 10; i++) Hit(slow, 0f, 1f, 18f);
            Assert.IsFalse(slow.Detached(BusZone.FrontBumper), "nothing breaks off under twenty");
        }

        [TestCase(BusZone.FrontPanel, BusFault.Steering | BusFault.Brakes)]
        [TestCase(BusZone.WheelFrontLeft, BusFault.Steering | BusFault.Brakes | BusFault.Suspension | BusFault.Tyres)]
        [TestCase(BusZone.WheelRearRight, BusFault.Brakes | BusFault.Suspension | BusFault.Tyres)]
        [TestCase(BusZone.RearBody, BusFault.Engine | BusFault.Cooling)]
        [TestCase(BusZone.TailLampLeft, BusFault.Cooling)]
        [TestCase(BusZone.SideLeft, BusFault.Electrical)]
        [TestCase(BusZone.DoorMiddle, BusFault.Doors)]
        [TestCase(BusZone.SideRight, BusFault.None)]
        public void Each_Part_Has_Its_Own_Faults(BusZone zone, BusFault faults)
        {
            var body = new BusBodyDamage();
            body.Add(zone, 100f);
            Assert.AreEqual(faults, body.Faults);
            body.Set(zone, 0f);
            Assert.AreEqual(BusFault.None, body.Faults, "repair takes the fault with it");
        }

        [Test] public void A_Struck_Door_Drags_And_A_Wrecked_One_More()
        {
            var body = new BusBodyDamage();
            Assert.AreEqual(1f, body.DoorSlowFactor);
            body.Add(BusZone.DoorFront, BusBodyDamage.MediumAt);
            Assert.AreEqual(BusBodyDamage.BentDoorFactor, body.DoorSlowFactor);
            body.Add(BusZone.DoorFront, 60f);
            Assert.AreEqual(BusBodyDamage.WreckedDoorFactor, body.DoorSlowFactor);
        }
    }
}
