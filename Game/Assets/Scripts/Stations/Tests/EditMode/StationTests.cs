using System;
using System.Collections.Generic;
using NUnit.Framework;
using TerribleTransit.Contracts;
using UnityEngine;

namespace TerribleTransit.Stations.Tests
{
    public class StationCoreTests
    {
        static StationCore Make(StationRegistry r, StationId id) => new StationCore(id, r);

        [Test] public void Unmanned_UsesClunkyAutoEfficiency()
        {
            var s = Make(new StationRegistry(), StationId.Driver);
            Assert.IsFalse(s.IsManned);
            Assert.AreEqual(StationRules.ClunkyAutoEfficiency, s.Efficiency);
        }

        [Test] public void Manned_UsesManualEfficiency()
        {
            var s = Make(new StationRegistry(), StationId.Driver);
            Assert.IsTrue(s.SetOperator(new PlayerId(7)).IsOk);
            Assert.IsTrue(s.IsManned);
            Assert.AreEqual(StationRules.ManualEfficiency, s.Efficiency);
        }

        [Test] public void SecondStation_SamePlayer_IsConflict()
        {
            var r = new StationRegistry(); var a = Make(r, StationId.Driver); var b = Make(r, StationId.Navigator);
            Assert.IsTrue(a.SetOperator(new PlayerId(1)).IsOk);
            var res = b.SetOperator(new PlayerId(1));
            Assert.AreEqual(ErrorCode.Conflict, res.Code);
            Assert.IsFalse(b.IsManned);
        }

        [Test] public void DoubleHat_Allowed_WhenPermitted()
        {
            var r = new StationRegistry { AllowDoubleHat = true }; var a = Make(r, StationId.Driver); var b = Make(r, StationId.Navigator);
            Assert.IsTrue(a.SetOperator(new PlayerId(1)).IsOk);
            Assert.IsTrue(b.SetOperator(new PlayerId(1)).IsOk);
        }

        [Test] public void LeavingStation_FreesPlayerForAnother()
        {
            var r = new StationRegistry(); var a = Make(r, StationId.Driver); var b = Make(r, StationId.Navigator);
            a.SetOperator(new PlayerId(1)); a.SetOperator(PlayerId.None);
            Assert.IsTrue(b.SetOperator(new PlayerId(1)).IsOk);
        }

        [Test] public void OperatorChanged_FiresWithOldAndNew()
        {
            var s = Make(new StationRegistry(), StationId.Mechanic); StationId st = default; PlayerId o = default, n = default; int calls = 0;
            s.OperatorChanged += (i, a, b) => { st = i; o = a; n = b; calls++; };
            s.SetOperator(new PlayerId(5)); s.SetOperator(new PlayerId(5));   // second is a no-op
            Assert.AreEqual(1, calls); Assert.AreEqual(StationId.Mechanic, st); Assert.AreEqual(PlayerId.None, o); Assert.AreEqual(new PlayerId(5), n);
        }

        [Test] public void NullRegistry_Throws() => Assert.Throws<ArgumentNullException>(() => new StationCore(StationId.Driver, null));
    }

    public class StationStubTests
    {
        static readonly Type[] Stubs = { typeof(DriverStation), typeof(NavigatorStation), typeof(ConductorStation), typeof(DoorOperatorStation),
            typeof(MechanicStation), typeof(RoofOperatorStation), typeof(EntertainerStation), typeof(SupervisorStation) };
        readonly List<GameObject> _made = new List<GameObject>();
        [TearDown] public void Cleanup() { foreach (var g in _made) UnityEngine.Object.DestroyImmediate(g); _made.Clear(); }

        StationBase Create(Type t, StationRegistry r)
        {
            var go = new GameObject(t.Name); _made.Add(go);
            var s = (StationBase)go.AddComponent(t); s.Init(r); return s;
        }

        [Test] public void AllEightStubs_ImplementIStation_WithDistinctIds()
        {
            var r = new StationRegistry(); var ids = new HashSet<StationId>();
            foreach (var t in Stubs) { IStation s = Create(t, r); Assert.IsTrue(ids.Add(s.Id), "duplicate id " + s.Id); }
            Assert.AreEqual(8, ids.Count);
            Assert.AreEqual(Enum.GetValues(typeof(StationId)).Length, ids.Count, "every StationId has a stub");
        }

        [Test] public void Interact_ClaimsStation_ThenDeniesOthers()
        {
            var s = Create(typeof(DriverStation), new StationRegistry());
            Assert.IsTrue(s.Interact(new PlayerId(1)).IsOk);
            Assert.AreEqual(ErrorCode.Denied, s.Interact(new PlayerId(2)).Code);
            Assert.IsFalse(s.CanInteract(PlayerId.None));
            Assert.AreEqual("station.interact.driver", s.PromptKey);
        }

        [Test] public void UninitialisedStation_ThrowsClearError()
        {
            var go = new GameObject("x"); _made.Add(go); var s = go.AddComponent<DriverStation>();
            Assert.Throws<InvalidOperationException>(() => { var _ = s.IsManned; });
        }
    }

    public class InteractionInputTests
    {
        sealed class FakeInput : IInputService
        {
            public bool Down; public bool Pressed(string a, PlayerId p) => Down && a == InteractionInput.InteractAction; public string GlyphFor(string a) => "[E]";
        }
        [Test] public void MapsToInteractAction() { var f = new FakeInput(); var i = new InteractionInput(f); Assert.IsFalse(i.InteractPressed(new PlayerId(1))); f.Down = true; Assert.IsTrue(i.InteractPressed(new PlayerId(1))); Assert.AreEqual("[E]", i.InteractGlyph()); }
        [Test] public void NullInput_Throws() => Assert.Throws<ArgumentNullException>(() => new InteractionInput(null));
    }
}