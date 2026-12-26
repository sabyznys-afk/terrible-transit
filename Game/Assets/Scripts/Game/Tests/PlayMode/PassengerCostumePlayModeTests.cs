using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace TerribleTransit.Game.PlayModeTests
{
#if UNITY_EDITOR
    /// <summary>The sixteen stereotypes: all build, no two look alike, and a line-up picture for the owner.</summary>
    public class PassengerCostumePlayModeTests
    {
        Scene _scene;
        readonly List<PassengerCostume> _cast = new List<PassengerCostume>();

        [SetUp] public void SetUp()
        {
            _scene = SceneManager.CreateScene("CostumeCheck", new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            var previous = SceneManager.GetActiveScene(); SceneManager.SetActiveScene(_scene);
            _cast.Clear();
            var ids = TerribleTransit.Passengers.PassengerBehaviours.ArchetypeIds.OrderBy(s => s, System.StringComparer.Ordinal).ToList();
            for (int i = 0; i < ids.Count; i++)
            {
                var look = PassengerCostume.For(ids[i]); Assert.IsNotNull(look, "no look for " + ids[i]);
                var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Art/WN/Prefabs/Passengers/{look.Model}.prefab");
                Assert.IsNotNull(prefab, look.Model);
                var g = Object.Instantiate(prefab, new Vector3((i % 8 - 3.5f) * 1.25f, i < 8 ? 2.6f : 0f, 0f), Quaternion.identity);
                g.name = ids[i];
                var figure = g.GetComponent<PassengerFigure>(); figure.Dress(0);
                _cast.Add(PassengerCostume.Wear(figure, ids[i]));
            }
            SceneManager.SetActiveScene(previous);
        }

        [UnityTearDown] public IEnumerator TearDown() { yield return SceneManager.UnloadSceneAsync(_scene); }

        [Test] public void All_Sixteen_Build_With_At_Least_Two_Props_Or_Clothes_And_Share_One_Material()
        {
            Assert.AreEqual(16, _cast.Count);
            foreach (var c in _cast)
            {
                Assert.IsNotNull(c);
                Assert.GreaterOrEqual(c.Parts.Count, 2, c.Id);
                Assert.Greater(c.Renderers.Count, 0, c.Id);
                Assert.Less(c.Triangles, 3000, c.Id + " costume triangles");
                Assert.IsTrue(c.Renderers.All(r => r.GetComponent<MeshFilter>().sharedMesh.vertexCount > 0), c.Id);
                Assert.AreSame(c, PassengerCostume.Wear(c.GetComponent<PassengerFigure>(), c.Id), "worn once only");
            }
            Assert.AreEqual(1, _cast.SelectMany(c => c.Renderers).Select(r => r.sharedMaterial).Distinct().Count());
        }

        [Test] public void No_Two_Silhouettes_Are_The_Same()
        {
            string Outline(PassengerCostume c)
            {
                var b = c.CostumeBounds; float s = c.transform.localScale.y;
                return $"{c.GetComponent<PassengerFigure>().Archetype} {s:F2} {b.size.x * s:F2} {b.size.y * s:F2} {b.size.z * s:F2}";
            }
            Assert.AreEqual(16, _cast.Select(Outline).Distinct().Count(), "size of body and costume: " + string.Join(" | ", _cast.Select(c => c.Id + " " + Outline(c))));
            Assert.AreEqual(16, _cast.Select(c => string.Join(",", c.Parts.OrderBy(p => p, System.StringComparer.Ordinal))).Distinct().Count(), "part sets");
        }

        [Test] public void Every_Look_Has_A_Type_Name_In_The_English_Table()
        {
            var table = File.ReadAllText("Assets/UI/Localization/Tables/en.txt");
            foreach (var look in PassengerCostume.Looks) StringAssert.Contains("pax.type." + look.Id + " = ", table);
        }

        [UnityTest] public IEnumerator Rhondas_Legs_Step_While_The_Pair_Walk_And_Rest_When_They_Stop()
        {
            var pair = _cast.Single(c => c.Id == "ron_and_rhonda");
            var figure = pair.GetComponent<PassengerFigure>();
            figure.Animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            var left = pair.transform.Find("Companion/LegsStanding/LegLeft");
            var right = pair.transform.Find("Companion/LegsStanding/LegRight");
            Assert.IsNotNull(left, "her left leg is its own piece"); Assert.IsNotNull(right, "her right leg is its own piece");

            figure.Play(PassengerPose.walk, 30f);
            float swing = 0f;
            for (float t = 0f; t < 1.6f; t += Time.deltaTime)
            {
                yield return null;
                float l = Mathf.DeltaAngle(0f, left.localEulerAngles.x), r = Mathf.DeltaAngle(0f, right.localEulerAngles.x);
                swing = Mathf.Max(swing, Mathf.Abs(l));
                Assert.AreEqual(-l, r, 0.5f, "the legs swing opposite ways");
            }
            Assert.Greater(swing, 12f, "her legs move while the pair walk");

            figure.Play(PassengerPose.idle, 30f);
            yield return null; yield return null;
            Assert.Less(Quaternion.Angle(Quaternion.identity, left.localRotation), 0.5f, "she stands still when he does");
        }

        [UnityTest] public IEnumerator A_Line_Up_Picture_Is_Saved()
        {
            yield return null;
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) Assert.Ignore("no graphics device: no picture");
            var previous = SceneManager.GetActiveScene(); SceneManager.SetActiveScene(_scene);
            foreach (var c in _cast)
            {
                var a = c.GetComponent<Animator>(); a.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                var figure = c.GetComponent<PassengerFigure>();
                a.Play(figure.Clip(PassengerPose.idle), 0, 0f); a.Update(0f);
                c.transform.rotation = Quaternion.Euler(0f, -20f, 0f);
                var tag = new GameObject("Label").AddComponent<TextMesh>(); tag.text = c.Id; tag.anchor = TextAnchor.UpperCenter; tag.fontSize = 48; tag.characterSize = 0.03f; tag.color = Color.black;
                tag.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); tag.GetComponent<MeshRenderer>().sharedMaterial = tag.font.material;
                tag.transform.position = c.transform.position + new Vector3(0f, -0.08f, 0f);
                tag.transform.rotation = Quaternion.Euler(0f, 180f, 0f);   // the camera looks back along Z
            }
            var sun = new GameObject("Sun").AddComponent<Light>(); sun.type = LightType.Directional; sun.transform.rotation = Quaternion.Euler(35f, 160f, 0f);
            var cam = new GameObject("Cam").AddComponent<Camera>(); cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.72f, 0.80f, 0.90f);
            cam.orthographic = true; cam.orthographicSize = 2.9f;
            cam.transform.position = new Vector3(0f, 2.35f, 12f); cam.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            SceneManager.SetActiveScene(previous);
            yield return null; yield return null;
            var rt = new RenderTexture(1920, 1080, 24) { antiAliasing = 4 }; cam.targetTexture = rt; cam.Render();
            var old = RenderTexture.active; RenderTexture.active = rt;
            var tex = new Texture2D(1920, 1080, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0); tex.Apply();
            RenderTexture.active = old; cam.targetTexture = null;
            var dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "docs", "img", "passengers"));
            Directory.CreateDirectory(dir); File.WriteAllBytes(Path.Combine(dir, "lineup.png"), tex.EncodeToPNG());
            Object.Destroy(tex); rt.Release(); Object.Destroy(rt);
        }
    }
#endif
}
