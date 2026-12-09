using System;
using NUnit.Framework;
using TerribleTransit.Contracts;
using UnityEngine;

namespace TerribleTransit.Stations.Tests
{
    public class ClunkyAutoTests
    {
        static readonly Type[] All = { typeof(DriverStation), typeof(NavigatorStation), typeof(ConductorStation), typeof(DoorOperatorStation), typeof(MechanicStation), typeof(RoofOperatorStation), typeof(EntertainerStation), typeof(SupervisorStation) };

        [TestCaseSource(nameof(All))] public void Unmanned_Station_Runs_Clunky_Auto_At_60_Percent_Plus_Minus_5(Type t)
        {
            var go = new GameObject(t.Name); try
            {
                var s = (StationBase)go.AddComponent(t); s.Init(new StationRegistry());
                Assert.IsFalse(s.IsManned); Assert.AreEqual(PlayerId.None, s.Operator);
                Assert.That(s.Efficiency * 100f, Is.EqualTo(60f).Within(5f));
                s.SetOperator(new PlayerId(1)); Assert.AreEqual(StationRules.ManualEfficiency, s.Efficiency);
                s.SetOperator(PlayerId.None); Assert.That(s.Efficiency * 100f, Is.EqualTo(60f).Within(5f), "player leaves => back to Clunky Auto");
            } finally { UnityEngine.Object.DestroyImmediate(go); }
        }

        [Test] public void Crew_Of_Two_Leaves_Six_Stations_On_Clunky_Auto()
        {
            var reg = new StationRegistry(); var objs = new GameObject[All.Length]; var st = new StationBase[All.Length];
            try
            {
                for (int i = 0; i < All.Length; i++) { objs[i] = new GameObject(All[i].Name); st[i] = (StationBase)objs[i].AddComponent(All[i]); st[i].Init(reg); }
                st[0].SetOperator(new PlayerId(1)); st[1].SetOperator(new PlayerId(2)); int auto = 0; float total = 0;
                foreach (var s in st) { if (!s.IsManned) auto++; total += s.Efficiency; }
                Assert.AreEqual(6, auto); Assert.AreEqual(2 * 1.0f + 6 * 0.6f, total, 1e-4f);
            } finally { foreach (var o in objs) if (o) UnityEngine.Object.DestroyImmediate(o); }
        }
    }
}