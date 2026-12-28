using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace TerribleTransit.Passengers.Tests
{
    /// <summary>Two people of one type look and behave as two people (milestone 2026-12-28, stages B1 to B3).</summary>
    public class PassengerLifeTests
    {
        static readonly string[] Types = PassengerBehaviours.ArchetypeIds.ToArray();

        static string Seen(PassengerLook l) => l.Top + "/" + l.Legs + "/" + l.Head + "/" + l.Face + "/" + l.Neck + "/" + l.Carry + "/" + l.Colour;

        [Test] public void The_Same_Id_And_Type_Is_The_Same_Person()
        {
            var a = PassengerLook.For(17, "carl");
            PassengerLook.For(3, "karen");
            var b = PassengerLook.For(17, "carl");
            Assert.AreEqual(Seen(a), Seen(b));
            Assert.AreEqual(a.Lean, b.Lean); Assert.AreEqual(a.ClipPhase, b.ClipPhase);
        }

        [Test] public void Forty_Riders_Of_One_Type_Give_At_Least_Thirty_Looks()
        {
            foreach (var type in Types)
                Assert.GreaterOrEqual(Enumerable.Range(1, 40).Select(id => Seen(PassengerLook.For(id, type))).Distinct().Count(), 30, type);
        }

        [Test] public void Nothing_Is_Worn_Over_What_The_Type_Already_Wears_Or_Carries()
        {
            var hatted = new[] { "tina", "sid", "stan", "frank", "rita", "brad", "zed", "sally", "karen", "cathy", "gertrude", "ron_and_rhonda" };
            var laden = new[] { "zed", "tina", "carl", "karen", "sid", "rita", "pete" };
            var glasses = new[] { "carl", "gertrude", "ian", "sid", "sally" };
            var smoothChin = new[] { "gertrude", "karen", "sally", "tina", "cathy", "rita", "ian", "frank" };
            for (int id = 1; id <= 300; id++)
                foreach (var type in Types)
                {
                    var l = PassengerLook.For(id, type);
                    if (hatted.Contains(type)) Assert.AreEqual(HeadWear.None, l.Head, type);
                    if (type == "carl") Assert.AreNotEqual(HeadWear.Headphones, l.Head, "carl has earbuds in");
                    if (laden.Contains(type)) Assert.AreEqual(CarryWear.None, l.Carry, type);
                    if (glasses.Contains(type)) Assert.IsFalse(l.Face == FaceWear.Glasses || l.Face == FaceWear.Sunglasses, type);
                    if (smoothChin.Contains(type)) Assert.IsFalse(l.Face == FaceWear.Beard || l.Face == FaceWear.Moustache, type);
                }
        }

        [Test] public void Most_Riders_Are_Not_Dressed_Up_With_Everything()
        {
            var looks = Enumerable.Range(1, 400).Select(id => PassengerLook.For(id, "chad")).ToList();
            Assert.Greater(looks.Count(l => l.Head == HeadWear.None), 160, "bare heads");
            Assert.Less(looks.Count(l => l.Head != HeadWear.None && l.Face != FaceWear.None && l.Neck != NeckWear.None && l.Carry != CarryWear.None), 20, "everything at once");
        }

        [Test] public void Posture_Stays_Small_And_Clips_Start_Apart()
        {
            var looks = Enumerable.Range(1, 200).Select(id => PassengerLook.For(id, "carl")).ToList();
            foreach (var l in looks)
            {
                Assert.LessOrEqual(Math.Abs(l.Lean), 5f); Assert.LessOrEqual(Math.Abs(l.HeadTilt), 6f); Assert.LessOrEqual(Math.Abs(l.ArmsOut), 5f);
                Assert.That(l.Pace, Is.InRange(0.9f, 1.1f));
                Assert.That(l.ClipPhase, Is.InRange(0f, 1f)); Assert.That(l.ClipSpeed, Is.InRange(0.9f, 1.1f));
            }
            Assert.Greater(looks.Select(l => (int)(l.ClipPhase * 10f)).Distinct().Count(), 8);
        }

        [Test] public void Every_Type_Has_Traits()
        {
            foreach (var type in Types) Assert.IsTrue(PassengerTraits.Has(type), type);
            Assert.IsFalse(PassengerTraits.Has("nobody"));
            Assert.Greater(PassengerTraits.For("nobody").LookAround, 0f, "a stranger still looks about");
        }

        // every action a rider starts in a run, and the frame it started on
        static List<(int frame, IdleAction action)> Run(int id, string type, float seconds, bool seated = true, bool neighbour = true)
        {
            var s = new IdleSchedule(id, type); var started = new List<(int, IdleAction)>(); var before = IdleAction.None;
            for (int f = 0; f < (int)(seconds * 10f); f++)
            {
                var now = s.Tick(0.1f, seated, neighbour);
                if (now != before && now != IdleAction.None) started.Add((f, now));
                before = now;
            }
            return started;
        }

        [Test] public void A_Rider_Does_The_Same_Things_Every_Time()
        {
            CollectionAssert.IsNotEmpty(Run(7, "carl", 120f));
            CollectionAssert.AreEqual(Run(7, "carl", 120f), Run(7, "carl", 120f));
        }

        [Test] public void A_Full_Bus_Does_Not_Move_As_One()
        {
            var first = Enumerable.Range(1, 30).Select(id => Run(id, "carl", 60f).First().frame).ToList();
            Assert.Greater(first.Distinct().Count(), 18, "first actions start on their own frames");
        }

        [Test] public void What_A_Rider_Does_Follows_Their_Type()
        {
            Func<string, IdleAction, int> count = (type, action) => Enumerable.Range(1, 20).Sum(id => Run(id, type, 600f).Count(a => a.action == action));
            Assert.Greater(count("zed", IdleAction.Phone), 2 * count("gertrude", IdleAction.Phone));
            Assert.Greater(count("cathy", IdleAction.Talk), 2 * count("zed", IdleAction.Talk));
        }

        [Test] public void Nobody_Talks_To_An_Empty_Seat_Or_Shifts_Their_Weight_Sitting_Down()
        {
            for (int id = 1; id <= 20; id++)
            {
                Assert.IsFalse(Run(id, "cathy", 600f, seated: true, neighbour: false).Any(a => a.action == IdleAction.Talk));
                Assert.IsFalse(Run(id, "cathy", 600f, seated: true).Any(a => a.action == IdleAction.ShiftWeight));
            }
        }
    }
}
