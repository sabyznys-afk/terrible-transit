using NUnit.Framework;

namespace TerribleTransit.UI.Tests
{
    /// <summary>F05: caption timing, stacking, the off toggle and sound mapping.</summary>
    public class SubtitleCaptionsTests
    {
        static SubtitleCaptions Make() => new SubtitleCaptions(k => k == "caption.door_open" ? "[doors hiss open]" : k == "bark.long" ? new string('x', 200) : "x") { Enabled = true };

        [Test] public void Duration_GrowsWithText_WithinBounds()
        {
            var c = Make();
            Assert.AreEqual(1.5 + 17 * 0.06, c.DurationOf("caption.door_open"), 1e-9);
            Assert.AreEqual(6.0, c.DurationOf("bark.long"), 1e-9, "capped");
            Assert.GreaterOrEqual(c.DurationOf("other"), 1.5);
        }

        [Test] public void Line_ShowsThenExpires()
        {
            var c = Make();
            Assert.IsTrue(c.OnSound("DoorOpen", 10.0));
            Assert.AreEqual("[doors hiss open]", c.Render(10.5));
            double end = 10.0 + c.DurationOf("caption.door_open");
            Assert.AreEqual("[doors hiss open]", c.Render(end - 0.01));
            Assert.AreEqual("", c.Render(end + 0.01)); Assert.AreEqual(0, c.Active(end + 0.01).Count);
        }

        [Test] public void Repeat_Extends_DoesNotStack()
        {
            var c = Make();
            c.OnSound("DoorOpen", 0.0); c.OnSound("DoorOpen", 2.0);
            Assert.AreEqual(1, c.Active(2.0).Count);
            Assert.AreEqual(2.0 + c.DurationOf("caption.door_open"), c.Active(2.0)[0].End, 1e-9);
            Assert.AreEqual(0.0, c.Active(2.0)[0].Start, 1e-9);
        }

        [Test] public void MaxLines_DropsOldest_AndBarkHasSpeaker()
        {
            var c = Make(); c.MaxLines = 2;
            c.Push("a.one", 0, null); c.Push("a.two", 0.1, null); c.OnBark("Carl", "a.three", 0.2);
            var lines = c.Active(0.3);
            Assert.AreEqual(2, lines.Count); Assert.AreEqual("a.two", lines[0].Key); Assert.AreEqual("Carl", lines[1].Speaker);
            Assert.AreEqual("x\nCarl: x", c.Render(0.3));
        }

        [Test] public void Disabled_AddsNothing_AndClears()
        {
            var c = Make(); c.Enabled = false;
            Assert.IsFalse(c.OnSound("DoorOpen", 0)); Assert.AreEqual("", c.Render(0.1));
            c.Enabled = true; c.OnSound("DoorOpen", 0); c.Enabled = false;
            Assert.AreEqual("", c.Render(0.1)); c.Enabled = true; Assert.AreEqual("", c.Render(0.2), "switching off forgets lines");
        }

        [Test] public void UnmappedSounds_AreSilent_AndEveryMappedKeyIsACaptionKey()
        {
            var c = Make();
            Assert.IsFalse(c.OnSound("UiClick", 0)); Assert.IsFalse(c.OnSound("Footstep", 0)); Assert.IsFalse(c.OnSound(null, 0));
            foreach (var kv in SubtitleCaptions.DefaultSoundKeys) StringAssert.StartsWith("caption.", kv.Value);
        }
    }
}
