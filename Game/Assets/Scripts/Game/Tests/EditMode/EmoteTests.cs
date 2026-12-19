using NUnit.Framework;
using TerribleTransit.Game;
using UnityEngine;

namespace TerribleTransit.Game.EditModeTests
{
    /// <summary>C07: the emote movements and the emote key.</summary>
    public class EmoteTests
    {
        static readonly string[] Ids = { "emote.wave", "emote.point", "emote.thumbs_up", "emote.shrug", "emote.cheer", "emote.bow", "emote.honk", "emote.dance" };

        [Test] public void Every_Emote_Moves_The_Figure_And_Starts_And_Ends_At_Rest()
        {
            foreach (var id in Ids)
            {
                bool moved = false;
                for (int i = 0; i <= 20; i++)
                {
                    EmoteMotion.Sample(id, i * 0.1f, 2f, out var offset, out var euler);
                    if (offset.magnitude > 0.03f || Quaternion.Angle(Quaternion.Euler(euler), Quaternion.identity) > 3f) moved = true;
                    if (i == 0 || i == 20) { Assert.AreEqual(Vector3.zero, offset, id); Assert.AreEqual(Vector3.zero, euler, id); }
                }
                Assert.IsTrue(moved, id);
            }
        }

        [Test] public void The_Emote_Key_Is_Bindable_And_An_Older_Key_Map_Keeps_Its_Own_Keys()
        {
            CollectionAssert.Contains(KeyBindings.Actions, KeyBindings.Emote);
            Assert.AreEqual(KeyCode.U, KeyBindings.Defaults().Primary(KeyBindings.Emote));
            // a map saved before the emote key existed, with its key on another action: that action keeps it, nothing else is reset
            var old = KeyBindings.Parse("camera.view=U,None;station.pa=F1,None");
            Assert.AreEqual(KeyCode.U, old.Primary(KeyBindings.View));
            Assert.AreEqual(KeyCode.F1, old.Primary(KeyBindings.Pa));
            Assert.AreEqual(KeyCode.None, old.Primary(KeyBindings.Emote));
        }
    }
}
