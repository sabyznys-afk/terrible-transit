using NUnit.Framework;
using TerribleTransit.Glass;

namespace TerribleTransit.Glass.Tests
{
    public sealed class GlassTests
    {
        static GlassMath.Rect Bus(float x, float z, float fx = 0f, float fz = 1f) => new GlassMath.Rect(x, z, fx, fz, 7.25f, 1.275f);

        [Test]
        public void FragmentsAreClearedAwayAfterTheirTime()
        {
            Assert.AreEqual(1f, Fade.At(100f, 0f), "no lifetime: they stay");
            Assert.AreEqual(1f, Fade.At(28f, 30f));
            Assert.AreEqual(0.5f, Fade.At(29.5f, 30f), 1e-5f);
            Assert.AreEqual(0f, Fade.At(31f, 30f));
        }

        [Test]
        public void CabinFragmentsStayBetweenTheWalls()
        {
            var piece = new Fragment { X = 1.5f, Z = -8f, Vx = 3f, Vz = -2f };
            piece.KeepIn(1.1f, 7f);
            Assert.AreEqual(1.1f, piece.X); Assert.AreEqual(-7f, piece.Z);
            Assert.Less(piece.Vx, 0f); Assert.Greater(piece.Vz, 0f);
        }

        [Test]
        public void ABusReachesAPaneOnlyWithinTheMargin()
        {
            // a pane along the street, its near face 3.0 m right of the street's middle
            var pane = new GlassMath.Rect(3.0f, 0f, 0f, 1f, 0.56f, 0.01f);
            Assert.That(GlassMath.Overlap(Bus(1.75f, 0f), pane, 0f), Is.True, "body over it");
            Assert.That(GlassMath.Overlap(Bus(1.35f, 0f), pane, 0.45f), Is.True, "mirror reach");
            Assert.That(GlassMath.Overlap(Bus(0.75f, 0f), pane, 0.45f), Is.False, "passes clear");
            Assert.That(GlassMath.Overlap(Bus(1.75f, 20f), pane, 0.45f), Is.False, "further along");
        }

        [Test]
        public void ATurnedBusIsMeasuredAlongItsOwnAxes()
        {
            var pane = new GlassMath.Rect(6f, 0f, 0f, 1f, 1.5f, 0.01f);
            Assert.That(GlassMath.Overlap(Bus(0f, 0f, 1f, 0f), pane, 0f), Is.True, "nose first");
            Assert.That(GlassMath.Overlap(Bus(0f, 0f), pane, 0f), Is.False, "along the street");
            // diagonal: the corner of the bounding box is not the bus
            var corner = new GlassMath.Rect(5.5f, -5.5f, 0f, 1f, 0.2f, 0.01f);
            Assert.That(GlassMath.Overlap(Bus(0f, 0f, 1f, 1f), corner, 0f), Is.False);
        }

        [Test]
        public void AFragmentFallsBouncesAndRestsOnTheGround()
        {
            var piece = new Fragment { Y = 2f, Vx = 3f, Vy = 1f };
            for (int i = 0; i < 600 && !piece.Resting; i++)
            {
                piece.Step(1f / 60f, 0.15f);
                Assert.That(piece.Y, Is.GreaterThanOrEqualTo(0.15f));
            }
            Assert.That(piece.Resting, Is.True);
            Assert.That(piece.Y, Is.EqualTo(0.15f));
            Assert.That(piece.X, Is.InRange(0.5f, 6f));
        }

        [Test]
        public void TheRingReusesTheOldestSlot()
        {
            var ring = new Ring(3);
            Assert.That(new[] { ring.Take(), ring.Take(), ring.Take(), ring.Take() }, Is.EqualTo(new[] { 0, 1, 2, 0 }));
            Assert.That(ring.Used, Is.EqualTo(3));
            ring.Reset();
            Assert.That(ring.Used, Is.EqualTo(0));
            Assert.That(ring.Take(), Is.EqualTo(0));
        }
    }
}
