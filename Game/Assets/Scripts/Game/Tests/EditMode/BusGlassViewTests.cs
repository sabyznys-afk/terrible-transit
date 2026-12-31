using NUnit.Framework;
using TerribleTransit.Sim;
using UnityEngine;

namespace TerribleTransit.Game.EditModeTests
{
    /// <summary>A shattered pane really opens the model, and mending closes it again.</summary>
    public class BusGlassViewTests
    {
        static Renderer Part(Transform parent, string name, Material material)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            var r = go.GetComponent<MeshRenderer>(); r.sharedMaterial = material;
            return r;
        }

        [Test] public void Shattered_Panes_Open_And_Repair_Closes_Them()
        {
            var shader = Shader.Find("Sprites/Default");
            var glass = new Material(shader) { name = "tt_glass" };
            var bus = new GameObject("bus");
            try
            {
                var screen = Part(bus.transform, "glass_windscreen", glass);
                var side = Part(bus.transform, "glass_side_left", glass);
                var leaf = Part(bus.transform, "door_front_leaf_a", glass);
                var mirror = Part(bus.transform, "mirror_left", glass);
                var view = new BusDamageView(bus.transform);
                var body = new BusBodyDamage();

                body.SetPane(BusGlazing.Windscreen, 40f);
                view.ShowBody(body, glass);
                Assert.IsTrue(screen.enabled, "cracked glass is still there");
                Assert.AreEqual(PaneStage.Cracked, view.DrawnPane(BusGlazing.Windscreen));

                body.SetPane(BusGlazing.Windscreen, 95f); body.SetPane(BusGlazing.FirstLeft + 1, 80f); body.SetPane(BusGlazing.DoorFront, 80f);
                body.Add(BusZone.MirrorLeft, 95f);
                view.ShowBody(body, glass);
                Assert.IsFalse(screen.enabled); Assert.IsFalse(side.enabled);
                Assert.AreNotSame(glass, leaf.sharedMaterial);
                Assert.IsFalse(mirror.enabled, "torn off");
                Assert.IsNotNull(bus.transform.Find(BusDamageView.BodyPrefix + "whole_side"), "the whole windows of that side are drawn again");

                body.RepairAll();
                view.ShowBody(body, glass);
                Assert.IsTrue(screen.enabled); Assert.IsTrue(side.enabled); Assert.IsTrue(mirror.enabled);
                Assert.AreSame(glass, leaf.sharedMaterial);
                Assert.AreEqual(0, view.BodyPieceCount);
                Assert.IsNull(bus.transform.Find(BusDamageView.BodyPrefix + "whole_side"));
                view.DropBody();
            }
            finally { Object.DestroyImmediate(bus); Object.DestroyImmediate(glass); }
        }
    }
}
