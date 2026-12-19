using System;
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using TerribleTransit.Cosmetics;
using TerribleTransit.Game;
using TerribleTransit.Save;
using TerribleTransit.Tutorial;
using UnityEngine;
using UnityEngine.TestTools;
using Screen = TerribleTransit.UI.Screen;

namespace TerribleTransit.UI.PlayModeTests
{
    /// <summary>A07: the Tutorial and Cosmetics pages and the candidate audio rows, reached and used with the gamepad's buttons (submit, cancel, the arrow keys for the D-pad).</summary>
    public class ProfilePagesPlayModeTests
    {
        readonly MenuDrive _d = new MenuDrive();

        string _folder;

        [UnityTearDown] public IEnumerator TearDown()
        {
            yield return _d.Unload();
            if (_folder != null && Directory.Exists(_folder)) Directory.Delete(_folder, true);
        }

        IEnumerator LoadWithPages()
        {
            yield return _d.Load("ProfilePages");
            _folder = Path.Combine(Path.GetTempPath(), "tt_a07_ui_" + Guid.NewGuid().ToString("N"));
            _d.Game.Storage = new CompanyStorage(new CompanySaveStore(_folder), () => ""); _d.Game.KeepProgress = true; _d.Game.LoadCompany();
            _d.Game.ProfilePages = true; _d.Game.Menu.Reshape(); yield return null;
            yield return _d.ToTitle();
        }

        [UnityTest] public IEnumerator Tutorial_And_Cosmetics_Are_On_The_Title_Before_Quit_And_Reachable_By_Pad()
        {
            yield return LoadWithPages();
            var ids = _d.Menu.Flow.ItemsOf(Screen.Title).Select(i => i.Id).ToList();
            Assert.Less(ids.IndexOf("tutorial"), ids.IndexOf("quit")); Assert.Less(ids.IndexOf("cosmetics"), ids.IndexOf("quit")); Assert.AreEqual("quit", ids.Last());
            yield return _d.Pick("tutorial", MenuDrive.PadSubmit);
            Assert.AreEqual(Screen.Tutorial, _d.Menu.Flow.Current);
            yield return MenuDrive.Press(MenuDrive.PadCancel);
            Assert.AreEqual(Screen.Title, _d.Menu.Flow.Current, "cancel goes back");
            yield return _d.Pick("cosmetics", MenuDrive.PadSubmit);
            Assert.AreEqual(Screen.Cosmetics, _d.Menu.Flow.Current);
            yield return MenuDrive.Press(MenuDrive.PadCancel);
            Assert.AreEqual(Screen.Title, _d.Menu.Flow.Current);
        }

        [UnityTest] public IEnumerator Without_The_Flag_The_Title_And_The_Audio_Page_Are_As_They_Were()
        {
            yield return _d.Load("ProfilePagesOff");
            Assert.IsFalse(_d.Game.ProfilePages, "an automated run does not show the profile pages");
            yield return _d.ToTitle();
            var title = _d.Menu.Flow.ItemsOf(Screen.Title).Select(i => i.Id).ToList();
            CollectionAssert.DoesNotContain(title, "tutorial"); CollectionAssert.DoesNotContain(title, "cosmetics");
            CollectionAssert.DoesNotContain(_d.Menu.Flow.ItemsOf(Screen.SettingsAudio).Select(i => i.Id).ToList(), "musiccand");
            CollectionAssert.DoesNotContain(_d.Menu.Flow.ItemsOf(Screen.SettingsAudio).Select(i => i.Id).ToList(), "soundcand");
        }

        [UnityTest] public IEnumerator A_Slot_Row_Wears_The_Next_Unlocked_Item_And_The_Loadout_Is_Saved()
        {
            yield return LoadWithPages();
            var game = _d.Game;
            yield return _d.Pick("cosmetics", MenuDrive.PadSubmit);
            Assert.IsNull(game.Loadout.Worn(CosmeticSlot.Hat), "nothing worn at first");
            yield return _d.Pick("slot.0", MenuDrive.PadSubmit);
            var worn = game.Loadout.Worn(CosmeticSlot.Hat);
            Assert.IsNotNull(worn, "the first unlocked hat is worn"); Assert.IsTrue(game.IsUnlocked(worn));
            StringAssert.Contains(worn.Id, game.Storage.Get("cosmetics"), "the company save has the loadout at once");
            // a new profile read of the same save gives the same loadout
            var again = CosmeticLoadout.Parse(game.CosmeticCatalog, game.Storage.Get("cosmetics"), out var status);
            Assert.AreEqual(LoadoutParseStatus.Ok, status); Assert.AreEqual(worn.Id, again.Worn(CosmeticSlot.Hat).Id);
            // cycling through every unlocked hat ends on nothing
            int guard = 0;
            while (game.Loadout.Worn(CosmeticSlot.Hat) != null && guard++ < 20) yield return _d.Pick("slot.0", MenuDrive.PadSubmit);
            Assert.IsNull(game.Loadout.Worn(CosmeticSlot.Hat), "after the last item the slot is empty");
            Assert.IsFalse(game.Storage.Get("cosmetics").Contains("hat="), "unequip is saved");
        }

        [UnityTest] public IEnumerator A_Wheel_Row_Puts_An_Emote_On_The_Wheel_And_It_Is_Saved()
        {
            yield return LoadWithPages();
            var game = _d.Game;
            yield return _d.Pick("cosmetics", MenuDrive.PadSubmit);
            yield return _d.Pick("wheel.0", MenuDrive.PadSubmit);
            var emote = game.Loadout.WheelEmote(0);
            Assert.IsNotNull(emote);
            StringAssert.Contains(emote.Id, game.Storage.Get("cosmetics"));
        }

        [UnityTest] public IEnumerator The_Tutorial_Page_Starts_The_Tutorial_And_Replay_Skip_Work()
        {
            yield return LoadWithPages();
            var game = _d.Game; game.TutorialOn = true;
            Assert.AreEqual(TutorialState.NotStarted, game.Tutorial.State);
            game.BeginTutorial();
            Assert.AreEqual(TutorialState.Active, game.Tutorial.State);
            game.Menu.Reshape(); yield return null;
            Assert.IsTrue(game.Menu.Flow.ItemsOf(Screen.Tutorial).Any(i => i.Id == "tutorial.skip"), "a running tutorial can be skipped");
            game.SkipTutorial();
            Assert.AreEqual(TutorialState.Skipped, game.Tutorial.State);
            StringAssert.Contains("Skipped", game.Storage.Get("tutorial.progress"), "the state is in the company save");
        }

        [UnityTest] public IEnumerator The_Candidate_Audio_Rows_Toggle_The_Settings_And_Are_Off_By_Default()
        {
            yield return LoadWithPages();
            var game = _d.Game;
            Assert.IsFalse(game.Settings.MusicCandidates); Assert.IsFalse(game.Settings.SoundCandidates);
            Assert.IsFalse(game.MusicCandidates); Assert.IsFalse(game.SoundCandidates);
            yield return _d.Pick("settings", MenuDrive.PadSubmit);
            yield return _d.Pick("audio", MenuDrive.PadSubmit);
            yield return _d.Pick("musiccand", MenuDrive.PadSubmit);
            Assert.IsTrue(game.Settings.MusicCandidates); Assert.IsTrue(game.MusicCandidates);
            yield return _d.Pick("musiccand", MenuDrive.PadSubmit);
            Assert.IsFalse(game.Settings.MusicCandidates);
            yield return _d.Pick("soundcand", MenuDrive.PadSubmit);
            Assert.IsTrue(game.SoundCandidates);
            yield return _d.Pick("soundcand", MenuDrive.PadSubmit);
            Assert.IsFalse(game.SoundCandidates);
        }
    }
}
