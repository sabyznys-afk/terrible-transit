using System.Linq;
using NUnit.Framework;
using TerribleTransit.Sim;
using UnityEditor;
using UnityEngine;

namespace TerribleTransit.Game.EditModeTests
{
    /// <summary>The damage models of the five depot buses exist, and BusDamageView shows the right ones for the state.</summary>
    public class BusDamageViewTests
    {
        static readonly string[] Buses = { "CityBus14", "Minibus", "RegionalCoach", "HighwayCoach", "PartyBus" };
        static readonly string[] Parts = { "damage_light", "damage_heavy", "damage_wrecked", "damage_heavy_bumper_rear", "damage_wrecked_bumper_front" };

        static GameObject Rig(out Transform root)
        {
            var go = new GameObject("rig"); root = go.transform;
            foreach (var n in new[] { "bumper_rear", "bumper_rear_LOD1", "bumper_front", "bumper_front_LOD2", "body_lower" }.Concat(Parts).Concat(new[] { "damage_light_LOD1", "damage_wrecked_LOD2" }))
                new GameObject(n).transform.SetParent(root, false);
            return go;
        }

        static bool Active(Transform root, string name) => root.Find(name).gameObject.activeSelf;

        [TestCase("damage_light", 1)] [TestCase("damage_light_LOD1", 1)] [TestCase("damage_heavy", 2)] [TestCase("damage_heavy_bumper_rear_LOD2", 2)]
        [TestCase("damage_wrecked", 3)] [TestCase("damage_wrecked_bumper_front", 3)] [TestCase("body_lower", 0)] [TestCase("damage_lightning", 0)] [TestCase("damage_unknown", 0)]
        public void A_Name_Gives_Its_State(string name, int state) => Assert.AreEqual(state, BusDamageView.StateOf(name));

        [Test] public void Every_State_Adds_To_The_One_Before()
        {
            var go = Rig(out var root);
            try
            {
                var view = new BusDamageView(root);
                foreach (var n in Parts) Assert.IsFalse(Active(root, n), n + " is hidden at the start");
                Assert.IsTrue(Active(root, "bumper_rear") && Active(root, "bumper_front"));

                view.Set(0.90f);
                Assert.IsTrue(Active(root, "damage_light") && Active(root, "damage_light_LOD1"));
                Assert.IsFalse(Active(root, "damage_heavy") || Active(root, "damage_wrecked"));
                Assert.IsTrue(Active(root, "bumper_rear"));

                view.Set(0.60f);
                Assert.AreEqual(BusWreckState.Heavy, view.State);
                Assert.IsTrue(Active(root, "damage_light") && Active(root, "damage_heavy") && Active(root, "damage_heavy_bumper_rear"));
                Assert.IsFalse(Active(root, "bumper_rear") || Active(root, "bumper_rear_LOD1"), "the sagging bumper replaces the rear bumper");
                Assert.IsTrue(Active(root, "bumper_front") && !Active(root, "damage_wrecked"));

                view.Set(0.20f);
                Assert.AreEqual(BusWreckState.Wrecked, view.State);
                foreach (var n in Parts) Assert.IsTrue(Active(root, n), n);
                Assert.IsFalse(Active(root, "bumper_front") || Active(root, "bumper_front_LOD2"));
                Assert.IsTrue(Active(root, "body_lower"));
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test] public void A_New_Shift_Starts_Clean_And_Hysteresis_Applies()
        {
            var go = Rig(out var root);
            try
            {
                var view = new BusDamageView(root);
                view.Set(0.10f); view.Reset();
                Assert.AreEqual(BusWreckState.Clean, view.State);
                foreach (var n in Parts) Assert.IsFalse(Active(root, n));
                Assert.IsTrue(Active(root, "bumper_front") && Active(root, "bumper_rear"));
                view.Set(BusWreck.LightAt - 0.01f); view.Set(BusWreck.LightAt + 0.01f);
                Assert.AreEqual(BusWreckState.Light, view.State, "inside the hysteresis band");
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test] public void A_Bus_Without_Damage_Models_Is_Left_Alone()
        {
            var go = new GameObject("old"); new GameObject("bumper_rear").transform.SetParent(go.transform, false);
            try
            {
                var view = new BusDamageView(go.transform); view.Set(0.1f);
                Assert.AreEqual(0, view.PieceCount);
                Assert.IsTrue(go.transform.Find("bumper_rear").gameObject.activeSelf, "a bumper is hidden only where a replacement exists");
            }
            finally { Object.DestroyImmediate(go); }
        }

        [TestCase("CityBus14")] [TestCase("CityBus14R2")] [TestCase("Minibus")] [TestCase("RegionalCoach")] [TestCase("HighwayCoach")] [TestCase("PartyBus")]
        public void Every_Bus_Model_Has_All_Three_States_At_Every_Level(string bus)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Art/WN/{bus}/TT_{bus}.fbx");
            Assert.IsNotNull(model, bus);
            var names = new System.Collections.Generic.HashSet<string>();
            foreach (var t in model.GetComponentsInChildren<Transform>(true)) names.Add(t.name);
            foreach (var part in Parts)
                foreach (var suffix in new[] { "", "_LOD1", "_LOD2" })
                    Assert.IsTrue(names.Contains(part + suffix), $"{bus}: {part}{suffix}");
        }

        [TestCase("CityBus14")] [TestCase("CityBus14R2")] [TestCase("Minibus")] [TestCase("RegionalCoach")] [TestCase("HighwayCoach")] [TestCase("PartyBus")]
        public void A_Rebuilt_Prefab_Hides_The_Damage(string bus)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(bus == "CityBus14" ? CityBusPrefab : $"Assets/Art/WN/Prefabs/TT_{bus}.prefab");
            if (prefab == null) Assert.Ignore("prefab not built yet");
            int found = 0;
            foreach (var t in prefab.GetComponentsInChildren<Transform>(true))
                if (t.name.StartsWith("damage_")) { found++; Assert.IsFalse(t.gameObject.activeSelf, bus + ": " + t.name); }
            if (found == 0) Assert.Ignore("prefab built before the damage models: run Terrible Transit > Build the bus prefabs");
            Assert.AreEqual(Parts.Length * 3, found);
        }

        const string CityBusPrefab = "Assets/Art/WN/Prefabs/TT_CityBus14.prefab";
    }
}
