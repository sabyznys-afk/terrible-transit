using System.Collections;
using System.Linq;
using NUnit.Framework;
using TerribleTransit.Passengers;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace TerribleTransit.Game.PlayModeTests
{
#if UNITY_EDITOR
    /// <summary>The drawn side of one person not being the next: clothes, what they carry, and what they do with their hands.</summary>
    public class PassengerLifePlayModeTests
    {
        Scene _scene;

        bool _cull;
        // no camera looks at these figures, and an unseen figure is not posed
        [SetUp] public void SetUp() { _cull = PassengerFigure.CullOffscreen; PassengerFigure.CullOffscreen = false; _scene = SceneManager.CreateScene("PassengerLife", new CreateSceneParameters(LocalPhysicsMode.Physics3D)); }
        [UnityTearDown] public IEnumerator TearDown() { PassengerFigure.CullOffscreen = _cull; yield return SceneManager.UnloadSceneAsync(_scene); }

        PassengerFigure Spawn(string type, float x = 0f)
        {
            var model = PassengerCostume.For(type).Model;
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Art/WN/Prefabs/Passengers/{model}.prefab");
            var previous = SceneManager.GetActiveScene(); SceneManager.SetActiveScene(_scene);
            var figure = Object.Instantiate(prefab, new Vector3(x, 0f, 0f), Quaternion.identity).GetComponent<PassengerFigure>();
            figure.Dress(0); PassengerCostume.Wear(figure, type);
            // no camera looks at it: without this the clips are never applied and the bones stay in the bind pose
            figure.Animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            SceneManager.SetActiveScene(previous);
            return figure;
        }

        static PassengerLook LookWith(string type, System.Func<PassengerLook, bool> wanted)
        {
            for (int id = 1; id < 5000; id++) { var l = PassengerLook.For(id, type); if (wanted(l)) return l; }
            Assert.Fail("no such look for " + type); return default;
        }

        // palette cells of carl, counted from the bottom left as the model's UVs are: trousers, his top, and a cell of skin
        const int Trousers = 19, Top = 0;
        static Color32 Cell(PassengerFigure f, int cell)
        {
            var texture = (Texture2D)f.Body[0].sharedMaterial.GetTexture("_BaseMap");       // what the shader samples
            return texture.GetPixel(cell % 16 * 16 + 8, cell / 16 * 16 + 8);
        }

        [Test] public void Another_Pair_Of_Trousers_Leaves_The_Rest_Of_The_Person_Alone_Also_When_Angry()
        {
            var plain = Spawn("carl"); var other = Spawn("carl", 1f);
            var look = LookWith("carl", l => l.Legs != 0 && l.Top != 0);
            other.Individual(look);
            Assert.AreNotEqual(Cell(plain, Trousers), Cell(other, Trousers), "trousers");
            Assert.AreNotEqual(Cell(plain, Top), Cell(other, Top), "top");
            var differ = Enumerable.Range(0, 256).Count(c => !Cell(plain, c).Equals(Cell(other, c)));
            Assert.Less(differ, 80, "only clothes change, not skin, hair, eyes or shoes");
            var calm = Cell(other, Trousers);
            other.SetFace(PassengerFace.Angry);
            Assert.AreEqual(calm, Cell(other, Trousers), "the same trousers when angry");
        }

        [Test] public void Clothes_Are_Painted_From_What_The_Shader_Samples()
        {
            // a player build keeps only the shader's own properties: there is no _MainTex to fall back on, as the editor has
            var palette = (Texture2D)Spawn("carl").Body[0].sharedMaterial.GetTexture("_BaseMap");
            var bare = new Material(Shader.Find("TerribleTransit/Toybox"));
            bare.SetTexture("_BaseMap", palette);
            var dressed = PassengerWardrobe.Dressed(bare, 1, 1);
            Assert.AreNotSame(bare, dressed);
            Assert.AreNotSame(palette, dressed.GetTexture("_BaseMap"));
            Object.DestroyImmediate(bare);
        }

        [Test] public void Two_Of_A_Kind_Share_One_Outfit_Material()
        {
            var look = LookWith("carl", l => l.Legs == 2 && l.Top == 1);
            var a = Spawn("carl"); var b = Spawn("carl", 1f);
            a.Individual(look); b.Individual(look);
            Assert.AreSame(a.Body[0].sharedMaterial, b.Body[0].sharedMaterial);
        }

        [UnityTest] public IEnumerator Two_Who_Only_Stand_Idle_Do_Not_Move_In_Step()
        {
            var a = Spawn("carl"); var b = Spawn("carl", 1f);
            a.Individual(LookWith("carl", l => l.ClipPhase < 0.15f));
            b.Individual(LookWith("carl", l => l.ClipPhase > 0.5f && l.ClipPhase < 0.65f));
            yield return null; yield return null;
            Assert.AreEqual(PassengerPose.idle, a.Pose, "neither was ever told to do anything");
            float apart = Mathf.Abs(a.Animator.GetCurrentAnimatorStateInfo(0).normalizedTime % 1f - b.Animator.GetCurrentAnimatorStateInfo(0).normalizedTime % 1f);
            Assert.Greater(apart, 0.3f);
        }

        [Test] public void What_The_Look_Says_Is_Put_On_And_Nothing_Else()
        {
            var bare = Spawn("chad"); var laden = Spawn("chad", 1f);
            var none = LookWith("chad", l => l.Head == HeadWear.None && l.Face == FaceWear.None && l.Neck == NeckWear.None && l.Carry == CarryWear.None);
            var all = LookWith("chad", l => l.Head != HeadWear.None && l.Face != FaceWear.None && l.Carry != CarryWear.None);
            Assert.IsEmpty(PassengerCostume.Extras(bare, none));
            var worn = PassengerCostume.Extras(laden, all);
            foreach (var slot in new[] { "extra_head", "extra_face", "extra_carry" }) Assert.IsTrue(worn.Any(r => r.name.StartsWith(slot)), slot);
            Assert.IsEmpty(PassengerCostume.Extras(laden, all), "put on once only");
            Assert.Less(worn.Sum(r => r.GetComponent<MeshFilter>().sharedMesh.triangles.Length / 3), 1500);
        }

        [Test] public void A_Beard_Is_The_Colour_Of_Their_Hair_Whatever_Else_They_Wear()
        {
            Vector2 Ink(int colourOfTheRest, float x)
            {
                var look = LookWith("carl", l => l.Face == FaceWear.Beard && l.Colour % 4 == colourOfTheRest);
                var beard = PassengerCostume.Extras(Spawn("carl", x), look).First(r => r.name.StartsWith("extra_face"));
                return beard.GetComponent<MeshFilter>().sharedMesh.uv[0];
            }
            var first = Ink(0, 0f);
            for (int i = 1; i < 4; i++) Assert.AreEqual(first, Ink(i, i), "carl's hair is brown");
        }

        [Test] public void Every_Accessory_Builds_On_Every_Model()
        {
            foreach (var type in PassengerBehaviours.ArchetypeIds)
                for (int id = 1; id <= 60; id++)
                {
                    var f = Spawn(type);
                    PassengerCostume.Extras(f, PassengerLook.For(id, type));
                    Object.DestroyImmediate(f.gameObject);
                }
        }

        static IEnumerator Hold(PassengerFigure f, IdleAction action, float seconds)
        {
            for (float t = 0f; t < seconds; t += Time.deltaTime) { f.Act(action, 1f + t, 30f, 1f); yield return null; }
        }

        [UnityTest] public IEnumerator A_Phone_Comes_Up_In_Front_And_Goes_Away_Again()
        {
            var f = Spawn("zed");
            PassengerCostume.Props(f);
            f.Set(PassengerPose.idle_hold_rail);
            yield return new WaitForSeconds(0.6f);
            // holding the rail the right arm is up on it: the left one is free
            var hand = f.Animator.GetBoneTransform(HumanBodyBones.LeftHand);
            var rail = f.Animator.GetBoneTransform(HumanBodyBones.RightHand);
            var held = rail.position;
            var head = f.Animator.GetBoneTransform(HumanBodyBones.Head);
            float height = hand.position.y, ahead = hand.position.z, chin = Vector3.Angle(Vector3.up, head.up);
            yield return Hold(f, IdleAction.Phone, 1f);
            Assert.AreEqual(IdleAction.Phone, f.Acting);
            Assert.Greater(hand.position.y - height, 0.12f, "the hand comes up");
            Assert.Greater(hand.position.z - ahead, 0.08f, "in front of them");
            Assert.Less(Vector3.Distance(rail.position, held), 0.05f, "the other hand stays on the rail");
            Assert.IsTrue(f.transform.GetComponentsInChildren<Renderer>().Any(r => r.name.StartsWith("prop_phone")), "a phone is in the hand");
            yield return Hold(f, IdleAction.None, 1f);
            Assert.AreEqual(IdleAction.None, f.Acting);
            Assert.Less(Mathf.Abs(hand.position.y - height), 0.08f, "and down again");
            Assert.IsFalse(f.transform.GetComponentsInChildren<Renderer>().Any(r => r.name.StartsWith("prop_phone")), "put away");
        }

        [UnityTest] public IEnumerator Somebody_With_Their_Hands_Full_Looks_About_Instead()
        {
            var clerk = Spawn("stan"); PassengerCostume.Props(clerk);                       // holds a clipboard
            var shopper = Spawn("chad", 1f);
            PassengerCostume.Extras(shopper, LookWith("chad", l => l.Carry == CarryWear.Tote)); PassengerCostume.Props(shopper);
            foreach (var f in new[] { clerk, shopper })
            {
                f.Set(PassengerPose.idle_hold_rail);
                yield return Hold(f, IdleAction.Phone, 0.8f);
                Assert.AreEqual(IdleAction.LookAround, f.Acting, f.name);
            }
        }

        [UnityTest] public IEnumerator Looking_Out_Of_A_Window_Turns_The_Head_To_That_Side()
        {
            var f = Spawn("carl");
            f.Set(PassengerPose.idle_hold_rail);
            yield return new WaitForSeconds(0.6f);
            var head = f.Animator.GetBoneTransform(HumanBodyBones.Head);
            var before = head.rotation;
            yield return Hold(f, IdleAction.LookOutWindow, 1f);
            Assert.Greater(Quaternion.Angle(before, head.rotation), 30f);
        }
    }
#endif
}
