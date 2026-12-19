using System.IO;
using System.Linq;
using NUnit.Framework;

namespace TerribleTransit.Events.EditModeTests
{
    /// <summary>E04: every event has an effect for its active and end phase, and the validator's id list says the same as the code.</summary>
    public sealed class EventEffectsTests
    {
        static string Find(string relative)
        {
            foreach (var start in new[] { Directory.GetCurrentDirectory(), TestContext.CurrentContext.TestDirectory })
                for (var d = new DirectoryInfo(start); d != null; d = d.Parent)
                    foreach (var path in new[] { Path.Combine(d.FullName, relative), Path.Combine(d.FullName, "Game", relative) })
                        if (File.Exists(path)) return path;
            Assert.Fail("not found: " + relative);
            return null;
        }

        [Test] public void Code_And_Id_List_Agree_For_All_36_Events()
        {
            var rows = File.ReadAllLines(Find("Assets/Art/Vfx/events.vfxids.txt")).Where(l => l.Length > 0 && l[0] != '#')
                .Select(l => l.Split(' ')).ToDictionary(p => p[0], p => p[1]);
            var specs = EventCatalog.All();
            Assert.AreEqual(36 * 3, rows.Count);
            foreach (var s in specs)
            {
                Assert.AreEqual(s.TellVfxId, rows[s.TellVfxId]);
                Assert.IsNotNull(EventEffects.Active(s.Id), s.Id);
                Assert.AreEqual(rows[s.ActiveVfxId], EventEffects.Active(s.Id), s.Id);
                Assert.AreEqual(rows[s.EndVfxId], EventEffects.End(s, EventResult.Resolved), s.Id);
                Assert.IsNotNull(EventEffects.End(s, EventResult.Failed), s.Id);
                Assert.IsNull(EventEffects.End(s, EventResult.Aborted), s.Id);
            }
        }
    }
}
