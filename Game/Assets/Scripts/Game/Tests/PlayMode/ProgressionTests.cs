using NUnit.Framework;

namespace TerribleTransit.Game.PlayModeTests
{
    /// <summary>Stars for a shift, money, and the move to the next stage under the owner's rule (DR-0006).</summary>
    public class ProgressionTests
    {
        static ShiftStats Perfect() => new ShiftStats { Stops = 8, Missed = 0, Delivered = 30 };

        [Test] public void A_Clean_Shift_Is_Five_Stars_And_Missing_Every_Stop_Is_One()
        {
            Assert.AreEqual(5, Progression.Stars(Perfect()));
            Assert.AreEqual(1, Progression.Stars(new ShiftStats { Stops = 8, Missed = 8 }));
            Assert.AreEqual(1, Progression.Stars(default), "an empty shift earns the minimum");
        }

        [Test] public void Every_Kind_Of_Mistake_Never_Raises_The_Score()
        {
            int last = 6;
            for (int missed = 0; missed <= 8; missed++) { var s = Perfect(); s.Missed = missed; int now = Progression.Stars(s); Assert.LessOrEqual(now, last); last = now; }
            Assert.Less(last, 5);
            var angry = Perfect(); angry.LeftAngry = 30; Assert.Less(Progression.Stars(angry), 5, "half of the passengers walked out");
            var sloppy = Perfect(); sloppy.Mistakes = 12; Assert.Less(Progression.Stars(sloppy), 5, "lost fares, luggage and wrong rulings count");
        }

        [Test] public void Money_Follows_The_Stage_Income_And_The_Quality()
        {
            Assert.Greater(Progression.Cash(0, Perfect()), Progression.Cash(0, new ShiftStats { Stops = 8, Missed = 8 }));
            Assert.AreEqual(2 * Progression.Cash(0, Perfect()), Progression.Cash(1, Perfect()), "stage 2 pays twice stage 1");
        }

        static Company With(params int[] stars)
        {
            var c = new Company();
            foreach (var s in stars) c.Record(s, 1000);
            return c;
        }

        [Test] public void Promotion_Needs_Shifts_Money_And_Three_Of_The_Last_Five_Good()
        {
            Assert.AreEqual(0, With(5, 5, 5, 5, 5, 5, 5).Stage, "seven shifts are one short");
            Assert.AreEqual(1, With(5, 5, 5, 5, 5, 5, 5, 5).Stage);

            var poor = new Company(); for (int i = 0; i < 8; i++) poor.Record(5, 100);
            Assert.AreEqual(0, poor.Stage, "not enough money");

            Assert.AreEqual(0, With(5, 5, 5, 5, 1, 1, 1, 5).Stage, "last five are 5,1,1,1,5: only two good");
            Assert.AreEqual(1, With(1, 1, 1, 1, 2, 1, 2, 2).Stage, "three of the last five reach the two stars needed");
        }

        [Test] public void A_New_Stage_Starts_Clean_And_The_Last_Stage_Never_Ends()
        {
            var c = With(5, 5, 5, 5, 5, 5, 5, 5);
            Assert.AreEqual(0, c.Shifts); Assert.AreEqual(0, c.Cash); Assert.AreEqual(0, c.Recent.Count);
            for (int i = 0; i < 200; i++) c.Record(5, 100000);
            Assert.AreEqual(Progression.Stages.Length - 1, c.Stage);
            Assert.AreEqual(5, c.Recent.Count, "only the last five are kept");
        }

        [Test] public void The_Parts_Add_Up_To_The_Quality_That_Sets_The_Stars()
        {
            var s = new ShiftStats { Stops = 16, Missed = 3, Delivered = 20, LeftAngry = 5, Mistakes = 3 };
            Progression.Parts(s, out int served, out int kept, out int care, out int quality);
            Assert.AreEqual(81, served); Assert.AreEqual(80, kept); Assert.AreEqual(75, care);
            Assert.AreEqual((int)System.Math.Round(Progression.Quality(s) * 100f), quality);
            Assert.AreEqual(Progression.Stars(s), 1 + (int)System.Math.Round(4f * System.Math.Max(0f, System.Math.Min(1f, (Progression.Quality(s) - 0.45f) / 0.5f))));
            Progression.Parts(default, out served, out kept, out care, out quality);
            Assert.AreEqual(0, served); Assert.AreEqual(0, kept); Assert.AreEqual(100, care); Assert.AreEqual(20, quality, "nothing served still earns the care share: R3 in PROGRESSION_BALANCE.md");
        }

        [Test] public void The_Company_Survives_Saving_And_Rejects_Damage()
        {
            var c = With(3, 4, 2);
            Assert.IsTrue(Company.TryParse(c.Write(), out var d));
            Assert.AreEqual(c.Stage, d.Stage); Assert.AreEqual(c.Shifts, d.Shifts); Assert.AreEqual(c.Cash, d.Cash); CollectionAssert.AreEqual(c.Recent, d.Recent);
            foreach (var bad in new[] { null, "", "x", "1|9|0|0|", "1|0|-1|0|", "1|0|0|0|9", "1|0|0|0|1,2,3,4,5,1" }) Assert.IsFalse(Company.TryParse(bad, out _), bad);
        }
    }
}
