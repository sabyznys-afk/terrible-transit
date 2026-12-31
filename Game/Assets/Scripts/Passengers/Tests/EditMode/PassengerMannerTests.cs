using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace TerribleTransit.Passengers.Tests
{
    /// <summary>Neighbours do not move in step: each person's own way of moving, looking and standing, from the id and type alone.</summary>
    public class PassengerMannerTests
    {
        static readonly string[] Types = PassengerBehaviours.ArchetypeIds.ToArray();
        const float Step = 0.05f;

        static string Seen(PassengerManner m) => m.Temperament + "/" + m.Tempo + "/" + m.Stride + "/" + m.WalkPhase + "/" + m.Sits + "/" + m.StandYaw + "/" + m.SpotYaw;

        [Test] public void The_Same_Id_And_Type_Moves_The_Same_Way_On_Every_Screen()
        {
            var a = PassengerManner.For(17, "carl");
            PassengerManner.For(3, "karen");
            Assert.AreEqual(Seen(a), Seen(PassengerManner.For(17, "carl")));
        }

        [Test] public void People_Next_To_Each_Other_Set_Off_On_Different_Feet()
        {
            for (int id = 1; id < 200; id++)
                for (int next = 1; next <= 3; next++)
                {
                    float apart = Math.Abs(PassengerManner.For(id, "carl").WalkPhase - PassengerManner.For(id + next, "carl").WalkPhase);
                    Assert.Greater(Math.Min(apart, 1f - apart), 0.1f, id + " and " + (id + next));
                }
        }

        [Test] public void Forty_People_Of_A_Type_Differ_In_Temper_Stride_And_How_They_Sit()
        {
            foreach (var type in Types)
            {
                var all = Enumerable.Range(1, 40).Select(id => PassengerManner.For(id, type)).ToList();
                Assert.GreaterOrEqual(all.Select(m => m.Temperament).Distinct().Count(), 3, type);
                Assert.GreaterOrEqual(all.Select(m => m.Sits).Distinct().Count(), 4, type);
                Assert.GreaterOrEqual(all.Select(m => (int)(m.Stride * 200f)).Distinct().Count(), 8, type);
                Assert.GreaterOrEqual(all.Select(m => (int)(m.Reaction * 100f)).Distinct().Count(), 8, type);
            }
        }

        [Test] public void Nothing_Strays_Far_Enough_To_Skate_Or_Leave_The_Queue()
        {
            foreach (var type in Types)
                for (int id = 1; id <= 300; id++)
                {
                    var m = PassengerManner.For(id, type);
                    Assert.That(m.Stride, Is.InRange(0.96f, 1.04f), "the walk plays at speed over stride: more would slide the feet");
                    Assert.That(m.Tempo, Is.InRange(0.85f, 1.15f));
                    Assert.That(m.WalkPhase, Is.InRange(0f, 1f));
                    Assert.That(Math.Abs(m.SpotRight), Is.LessThanOrEqualTo(0.15f));
                    Assert.That(Math.Abs(m.SpotAhead), Is.LessThanOrEqualTo(0.16f));
                    Assert.That(Math.Abs(m.StandYaw), Is.LessThanOrEqualTo(40f));
                    Assert.Greater(m.Reaction, 0f);
                }
        }

        static List<Gaze> Watch(GazeSchedule eyes, GazeContext context, float seconds)
        {
            var seen = new List<Gaze>();
            for (float t = 0f; t < seconds; t += Step) seen.Add(eyes.Tick(Step, context));
            return seen;
        }

        static GazeSchedule Eyes(int id) => new GazeSchedule(id, PassengerManner.For(id, "carl"));

        [Test] public void Left_Alone_The_Eyes_Wander_And_Two_People_Do_Not_Wander_Together()
        {
            var context = new GazeContext { Neighbour = true };
            var one = Watch(Eyes(1), context, 60f); var two = Watch(Eyes(2), context, 60f);
            Assert.GreaterOrEqual(one.Distinct().Count(), 4);
            Assert.Less(one.Zip(two, (a, b) => a == b ? 1 : 0).Sum(), one.Count * 0.7f);
        }

        [Test] public void A_Jolt_Brings_Every_Head_To_The_Front_But_Not_In_The_Same_Frame()
        {
            var context = new GazeContext { Seated = true, Startled = true };
            var when = new HashSet<int>();
            for (int id = 1; id <= 30; id++)
            {
                var seen = Watch(Eyes(id), context, 1f);
                Assert.AreEqual(Gaze.Front, seen.Last(), "id " + id);
                var fresh = Eyes(id);
                int frames = 0; while (fresh.Tick(0.01f, context) != Gaze.Front) frames++;
                when.Add(frames);
            }
            Assert.Greater(when.Count, 5);
        }

        [Test] public void Somebody_At_A_Stop_Watches_The_Bus_Come()
        {
            for (int id = 1; id <= 30; id++)
            {
                var seen = Watch(Eyes(id), new GazeContext { AtStop = true, BusInSight = true }, 20f);
                Assert.Greater(seen.Count(g => g == Gaze.Bus), seen.Count / 2, "id " + id);
                Assert.IsFalse(seen.Contains(Gaze.Window), "there is no window on a pavement");
            }
        }

        [Test] public void Nobody_Looks_At_A_Neighbour_Who_Is_Not_There()
        {
            var eyes = Eyes(5);
            Watch(eyes, new GazeContext { Neighbour = true, SpokenTo = true }, 2f);
            Assert.AreEqual(Gaze.Neighbour, eyes.Current);
            Assert.IsFalse(Watch(eyes, default, 30f).Contains(Gaze.Neighbour));
        }

        [Test] public void A_Driver_Looks_At_The_Road_And_The_Mirrors()
        {
            var eyes = Eyes(1);
            var context = new GazeContext { AtWheel = true };
            bool left = false, right = false;
            for (float t = 0f; t < 90f; t += Step)
            {
                var gaze = eyes.Tick(Step, context);
                Assert.That(gaze, Is.EqualTo(Gaze.Ahead).Or.EqualTo(Gaze.Aside));
                if (gaze == Gaze.Aside) { left |= eyes.Yaw < 0f; right |= eyes.Yaw > 0f; }
            }
            Assert.IsTrue(left && right);
        }

        [Test] public void Weight_Goes_From_One_Foot_To_The_Other_Without_A_Jump_And_Not_Together()
        {
            var one = new WeightShift(1, 4f); var two = new WeightShift(2, 4f);
            float last = one.Value, low = 0f, high = 0f; int same = 0, frames = 0;
            for (float t = 0f; t < 80f; t += Step, frames++)
            {
                float v = one.Tick(Step);
                Assert.That(v, Is.InRange(-1f, 1f));
                if (t > 0f) Assert.Less(Math.Abs(v - last), 0.2f, "at " + t);
                last = v; low = Math.Min(low, v); high = Math.Max(high, v);
                if (Math.Abs(two.Tick(Step) - v) < 0.1f) same++;
            }
            Assert.Less(low, -0.3f); Assert.Greater(high, 0.3f);
            Assert.Less(same, frames / 2);
        }

        [Test]
        public void A_Face_Down_Get_Up_Goes_From_Lying_To_Standing_Without_A_Jump()
        {
            var was = FaceDownRise.At(0f);
            Assert.Greater(was.Pitch, 80f); Assert.AreEqual(1f, was.Hands); Assert.AreEqual(0f, was.Turn);
            for (int i = 1; i <= 100; i++)
            {
                var now = FaceDownRise.At(i / 100f);
                Assert.GreaterOrEqual(now.Hips, was.Hips - 1e-4f, "the hips never sink again");
                Assert.Less(System.Math.Abs(now.Pitch - was.Pitch), 4f);
                Assert.Less(System.Math.Abs(now.Back - was.Back), 0.05f);
                if (now.Hips > 0.75f) Assert.Less(now.Hands, 0.05f, "nobody stands up with their hands on the floor");
                was = now;
            }
            Assert.AreEqual(0f, was.Pitch); Assert.AreEqual(1f, was.Hips); Assert.AreEqual(0f, was.Back); Assert.AreEqual(1f, was.Turn);
        }
    }
}
