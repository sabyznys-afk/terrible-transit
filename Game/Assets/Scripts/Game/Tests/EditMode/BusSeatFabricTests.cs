using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace TerribleTransit.Game.EditModeTests
{
    /// <summary>The passenger seats of the city bus wear the moquette of DR-0031, and nothing else on the bus does.</summary>
    public sealed class BusSeatFabricTests
    {
        static bool Dressed(Material m) => m != null && m.HasProperty("_FabricStrength") && m.GetFloat("_FabricStrength") > 0f && m.GetTexture("_FabricMap") != null;

        [TestCase("Assets/Art/WN/Prefabs/TT_CityBus14.prefab")]
        [TestCase("Assets/Art/WN/Prefabs/TT_CityBus14R2.prefab")]
        public void Passenger_Seats_Wear_The_Moquette_And_Nothing_Else_Does(string prefab)
        {
            var bus = AssetDatabase.LoadAssetAtPath<GameObject>(prefab); Assert.IsNotNull(bus, prefab);
            int seats = 0;
            foreach (var filter in bus.GetComponentsInChildren<MeshFilter>(true))
            {
                var renderer = filter.GetComponent<MeshRenderer>(); if (renderer == null || filter.sharedMesh == null) continue;
                bool seat = filter.name.StartsWith("seat_p_"), dressed = false;
                foreach (var material in renderer.sharedMaterials) dressed |= Dressed(material);
                if (seat) seats++;
                Assert.AreEqual(seat, dressed, filter.name + " (" + filter.sharedMesh.name + ")");
            }
            Assert.Greater(seats, 20, "the bus has its seats");
        }
    }
}
