using System.Collections.Generic;
using NUnit.Framework;
using TerribleTransit.Contracts;

namespace TerribleTransit.UI.Tests
{
    public class UiTests
    {
        sealed class FakeInput : IInputService
        {
            public readonly HashSet<string> Down = new HashSet<string>(); public string Glyph = "[A]";
            public bool Pressed(string action, PlayerId p) => Down.Contains(action); public string GlyphFor(string action) => Glyph + action;
        }

        static UiNavigator Menu(out List<string> log)
        {
            var l = new List<string>(); log = l; var nav = new UiNavigator();
            nav.Add(new Focusable { Id = "play", Down = "options", OnConfirm = () => l.Add("play") });
            nav.Add(new Focusable { Id = "options", Up = "play", Down = "quit", Right = "lang", OnConfirm = () => l.Add("options") });
            nav.Add(new Focusable { Id = "lang", Left = "options", OnConfirm = () => l.Add("lang") });
            nav.Add(new Focusable { Id = "quit", Up = "options", OnConfirm = () => l.Add("quit") });
            return nav;
        }

        [Test] public void Menu_Navigates_Directionally_And_Confirms()
        {
            var nav = Menu(out var log); Assert.AreEqual("play", nav.FocusedId);
            nav.Handle(UiAction.Down); nav.Handle(UiAction.Down); Assert.AreEqual("quit", nav.FocusedId);
            nav.Handle(UiAction.Down); Assert.AreEqual("quit", nav.FocusedId, "no neighbour => stays");
            nav.Handle(UiAction.Up); nav.Handle(UiAction.Right); Assert.AreEqual("lang", nav.FocusedId);
            nav.Handle(UiAction.Confirm); CollectionAssert.AreEqual(new[] { "lang" }, log);
            Assert.IsEmpty(nav.Validate());
        }

        [Test] public void Controller_And_Keyboard_Use_The_Same_Actions_And_Edge_Trigger()
        {
            var nav = Menu(out _); var inp = new FakeInput(); var ui = new UiInput(inp, new PlayerId(1));
            inp.Down.Add("ui.down"); nav.Poll(ui); nav.Poll(ui); nav.Poll(ui);
            Assert.AreEqual("options", nav.FocusedId, "holding the button moves once");
            inp.Down.Clear(); nav.Poll(ui); inp.Down.Add("ui.down"); nav.Poll(ui); Assert.AreEqual("quit", nav.FocusedId);
            Assert.AreEqual("[A]ui.confirm", ui.Glyph(UiAction.Confirm));
        }

        [Test] public void Disabled_Items_Are_Skipped_And_Cannot_Be_Focused()
        {
            var nav = new UiNavigator(); nav.Add(new Focusable { Id = "a", Down = "b" }); nav.Add(new Focusable { Id = "b", Enabled = false, Down = "c" }); nav.Add(new Focusable { Id = "c", Up = "a" });
            nav.Handle(UiAction.Down); Assert.AreEqual("c", nav.FocusedId);
            Assert.AreEqual(ErrorCode.InvalidState, nav.SetFocus("b").Code);
        }

        [Test] public void Back_Fires_Event_And_Cycles_Of_Disabled_Terminate()
        {
            var nav = new UiNavigator(); int back = 0; nav.BackRequested += () => back++;
            nav.Add(new Focusable { Id = "a", Down = "b" }); nav.Add(new Focusable { Id = "b", Enabled = false, Down = "c" }); nav.Add(new Focusable { Id = "c", Enabled = false, Down = "b" });
            nav.Handle(UiAction.Down); Assert.AreEqual("a", nav.FocusedId, "no enabled target => stays, no infinite loop");
            nav.Handle(UiAction.Back); Assert.AreEqual(1, back);
        }

        [Test] public void Add_And_SetFocus_Errors_And_Validate()
        {
            var nav = new UiNavigator(); Assert.AreEqual(ErrorCode.InvalidArgument, nav.Add(null).Code); Assert.AreEqual(ErrorCode.InvalidArgument, nav.Add(new Focusable()).Code);
            nav.Add(new Focusable { Id = "a", Down = "ghost" }); Assert.AreEqual(ErrorCode.Duplicate, nav.Add(new Focusable { Id = "a" }).Code);
            Assert.AreEqual(ErrorCode.NotFound, nav.SetFocus("zzz").Code); Assert.AreEqual(ErrorCode.NotFound, nav.SetFocus(null).Code);
            StringAssert.Contains("unknown ghost", string.Join("|", nav.Validate()));
            new UiNavigator().Handle(UiAction.Down);   // empty navigator must not throw
        }

        [Test] public void Tokens_Are_Sane() { Assert.Greater(UiTokens.Spacing.Length, 3); Assert.AreEqual(UiTokens.Spacing.Length, new HashSet<int>(UiTokens.Spacing).Count); Assert.GreaterOrEqual(UiTokens.MinTouchTargetPx, 44f); Assert.Throws<System.ArgumentNullException>(() => new UiInput(null, PlayerId.None)); }
    }
}