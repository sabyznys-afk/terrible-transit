using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TerribleTransit.Passengers;
using UnityEngine;
using Object = UnityEngine.Object;

namespace TerribleTransit.Game.EditModeTests
{
    /// <summary>Passengers of one type differ a little, by their id alone, so that every screen draws the same person.</summary>
    public class PassengerVariationTests
    {
        readonly List<GameObject> _made = new List<GameObject>();

        [TearDown] public void TearDown()
        {
            foreach (var g in _made) if (g != null) Object.DestroyImmediate(g);
            _made.Clear();
        }

        GameObject New(string name) { var g = new GameObject(name); _made.Add(g); return g; }

        // a figure with bare renderers named like the parts of the real models and costumes
        PassengerFigure Figure(params string[] parts)
        {
            var figure = New("figure").AddComponent<PassengerFigure>();
            foreach (var part in parts)
            {
                var g = new GameObject(part); g.transform.SetParent(figure.transform, false); g.AddComponent<MeshRenderer>();
            }
            return figure;
        }

        // as the property block gives the colour back (no block at all is the palette as painted)
        static Color Stored(Color colour)
        {
            var block = new MaterialPropertyBlock(); block.SetColor("_BaseColor", colour);
            return block.GetColor("_BaseColor");
        }

        static void AssertTint(Color expected, PassengerFigure figure, string part)
        {
            var block = new MaterialPropertyBlock(); figure.transform.Find(part).GetComponent<Renderer>().GetPropertyBlock(block);
            var got = block.isEmpty ? Color.white : block.GetColor("_BaseColor");
            var want = block.isEmpty ? expected : Stored(expected);
            Assert.AreEqual(want.r, got.r, 1e-3f, part + " red"); Assert.AreEqual(want.g, got.g, 1e-3f, part + " green"); Assert.AreEqual(want.b, got.b, 1e-3f, part + " blue");
        }

        static string Signature(PassengerVariation v) => $"{v.Scale:F4} {v.Tone} {v.Hair} {v.Carried}";

        static PassengerVariation Sample => new PassengerVariation(1.02f, new Color(0.9f, 0.85f, 0.8f), new Color(0.5f, 0.55f, 0.6f), new Color(0.8f, 1f, 0.7f));

        [Test] public void The_Same_Id_Always_Looks_The_Same()
        {
            var first = Enumerable.Range(1, 50).Select(id => Signature(PassengerVariation.For(id))).ToList();
            var again = Enumerable.Range(1, 50).Reverse().Select(id => Signature(PassengerVariation.For(id))).Reverse().ToList();
            CollectionAssert.AreEqual(first, again);
        }

        [Test] public void Passengers_Look_Different_From_One_Another()
        {
            var looks = Enumerable.Range(1, 60).Select(PassengerVariation.For).ToList();
            Assert.Greater(looks.Select(Signature).Distinct().Count(), 45);
            Assert.GreaterOrEqual(looks.Select(v => v.Tone).Distinct().Count(), 4, "overall shades");
            Assert.GreaterOrEqual(looks.Select(v => v.Hair).Distinct().Count(), 4, "hair colours");
            Assert.GreaterOrEqual(looks.Select(v => v.Carried).Distinct().Count(), 4, "colours of what they carry");
            Assert.Less(looks.Min(v => v.Scale), 0.985f); Assert.Greater(looks.Max(v => v.Scale), 1.015f);
        }

        [Test] public void Nobody_Changes_Enough_To_Pass_For_Another_Type()
        {
            for (int id = 0; id <= 500; id++)
            {
                var v = PassengerVariation.For(id);
                Assert.That(v.Scale, Is.InRange(0.97f, 1.03f), "height of " + id);
                foreach (var c in new[] { v.Tone.r, v.Tone.g, v.Tone.b }) Assert.That(c, Is.InRange(0.75f, 1.05f), "shade of " + id);
                foreach (var c in new[] { v.Hair.r, v.Hair.g, v.Hair.b, v.Carried.r, v.Carried.g, v.Carried.b }) Assert.That(c, Is.InRange(0.4f, 1.5f), "colours of " + id);
            }
        }

        [Test] public void Hair_And_What_They_Carry_Take_Their_Own_Colour_And_All_Of_Them_The_Same_Shade()
        {
            var v = Sample;
            var figure = Figure("body", "face_calm", "glasses", "hair_a", "hair_b_LOD1", "prop", "costume_carl_root");
            v.Apply(figure, "carl");
            foreach (var part in new[] { "body", "face_calm", "glasses", "costume_carl_root" }) AssertTint(v.Tone, figure, part);
            AssertTint(v.Tone * v.Hair, figure, "hair_a"); AssertTint(v.Tone * v.Hair, figure, "hair_b_LOD1");
            AssertTint(v.Tone * v.Carried, figure, "prop");
        }

        [Test] public void A_Type_Known_By_Its_Hair_Or_Hat_Keeps_That_Colour()
        {
            var v = Sample;
            foreach (var type in new[] { "karen", "cathy", "gertrude", "ron_and_rhonda", "tina", "sid" })
            {
                Assert.IsTrue(PassengerBehaviours.IsKnown(type), type);
                var figure = Figure("hair_a", "hair_b");
                v.Apply(figure, type);
                AssertTint(v.Tone, figure, "hair_a"); AssertTint(v.Tone, figure, "hair_b");
            }
        }

        [Test] public void Height_Builds_On_The_Types_Own_Size_And_Applying_Twice_Changes_Nothing()
        {
            var figure = Figure("body");
            Sample.Apply(figure, "frank"); Sample.Apply(figure, "frank");
            var want = PassengerCostume.For("frank").Scale * 1.02f;
            Assert.AreEqual(want, figure.transform.localScale.x, 1e-4f); Assert.AreEqual(want, figure.transform.localScale.y, 1e-4f); Assert.AreEqual(want, figure.transform.localScale.z, 1e-4f);
        }

        [Test] public void The_Crowd_Draws_Each_Rider_With_The_Look_Of_Their_Id()
        {
            var model = Figure("body"); model.Archetype = "carl";
            var crowd = new PassengerCrowd(new[] { model.gameObject }, new BusSeats());
            var bus = New("bus").transform; var world = New("world").transform;
            byte carl = 0; while (ShiftView.ArchetypeName(carl) != "carl") carl++;
            var view = new ShiftView();
            for (int id = 1; id <= 6; id++) view.Passengers.Add(new PassengerSight { Id = id, Stop = 0, Archetype = carl, State = PassengerState.Boarding, Mood = 1f });
            crowd.Tick(0.1f, view, bus, world, (stop, place) => new Pose(new Vector3(place, 0f, 0f), Quaternion.identity));
            var sizes = new List<float>();
            for (int id = 1; id <= 6; id++)
            {
                var rider = crowd.Of(id); var v = PassengerVariation.For(id);
                Assert.AreEqual(v.Scale, rider.Root.localScale.y, 1e-4f, "height of " + id);
                AssertTint(v.Tone, rider.Figure, "body");
                sizes.Add(rider.Root.localScale.y);
            }
            Assert.Greater(sizes.Distinct().Count(), 3, "six of one type are not all alike");
        }
    }
}
