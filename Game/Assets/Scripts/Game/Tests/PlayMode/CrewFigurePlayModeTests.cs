using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Crew;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace TerribleTransit.Game.PlayModeTests
{
#if UNITY_EDITOR
    /// <summary>G03: how the crew figures move: the walk cycle keeps pace with the ground for every body, and nobody moonwalks.</summary>
    public class CrewFigurePlayModeTests
    {
        const float Dt = 0.05f, Speed = 1.6f, ClipMetresPerSecondPerHumanScale = 1.66f;
        static readonly string[] Names = { "crew_driver", "crew_navigator", "crew_conductor", "crew_door", "crew_mechanic", "crew_roof", "crew_entertainer", "crew_supervisor" };

        Scene _scene; Transform _bus; CrewFigures _figures; GameObject[] _models; readonly ShiftView _view = new ShiftView();

        [SetUp] public void SetUp()
        {
            _scene = SceneManager.CreateScene("CrewFigureCheck", new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            var previous = SceneManager.GetActiveScene(); SceneManager.SetActiveScene(_scene);
            _bus = new GameObject("Bus").transform;
            _models = Names.Select(n => UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Art/WN/Prefabs/Crew/{n}.prefab")).ToArray();
            var world = new CrewWorld(CrewLayoutJson.Parse(File.ReadAllText(Path.Combine(Application.dataPath, "Layout/city_bus_layout.json"))));
            _figures = new CrewFigures(_models[0], world, null, _models);
            SceneManager.SetActiveScene(previous);
            _view.Crew.Clear();
        }

        [UnityTearDown] public IEnumerator TearDown() { yield return SceneManager.UnloadSceneAsync(_scene); }

        /// <summary>All eight walk along the aisle, looking along <paramref name="yaw"/> and travelling <paramref name="metresPerSecond"/> along Z.</summary>
        void Walk(float yaw, float metresPerSecond, int ticks, bool moving = true, ulong me = 99, bool hideMine = false, float fromZ = -2f)
        {
            var previous = SceneManager.GetActiveScene(); SceneManager.SetActiveScene(_scene);
            for (int i = 0; i < ticks; i++)
            {
                _view.Crew.Clear();
                for (ulong p = 1; p <= 8; p++) _view.Crew.Add(new CrewSight { Player = p, X = 0f, Z = fromZ + metresPerSecond * Dt * i, Yaw = yaw, Moving = moving });
                _figures.Tick(Dt, _view, _bus, new PlayerId(me), hideMine, null);
            }
            SceneManager.SetActiveScene(previous);
        }

        CrewFigures.Body Of(ulong player) => _figures.Of(new PlayerId(player));
        static float Turn(CrewFigures.Body b) => Mathf.DeltaAngle(0f, b.Figure.transform.localEulerAngles.y);

        [UnityTest] public IEnumerator Walk_Playback_Matches_The_Ground_Speed_Of_Every_Body()
        {
            Walk(0f, Speed, 60);
            for (ulong p = 1; p <= 8; p++)
            {
                var b = Of(p); float clip = ClipMetresPerSecondPerHumanScale * b.Figure.Animator.humanScale * b.Figure.transform.lossyScale.y;
                Assert.AreEqual(PassengerPose.walk, b.Figure.Pose, "player " + p);
                Assert.AreEqual(Speed / clip, b.Figure.Animator.speed, 0.06f, $"player {p} {b.Figure.name}: feet cover the ground that the body does");
            }
            yield return null;
        }

        [UnityTest] public IEnumerator A_Slowed_Walker_Plays_A_Slower_Cycle()
        {
            Walk(0f, Speed, 60);
            float full = Of(2).Figure.Animator.speed;
            Walk(0f, Speed * 0.5f, 80, fromZ: -2f + Speed * Dt * 59);       // pushing through a crowd
            Assert.AreEqual(full * 0.5f, Of(2).Figure.Animator.speed, 0.08f);
            yield return null;
        }

        [UnityTest] public IEnumerator Others_See_A_Walker_Face_The_Way_They_Go_Instead_Of_Moonwalking()
        {
            Walk(180f, Speed, 40);                                          // looking back, travelling forward
            Assert.AreEqual(180f, Mathf.Abs(Turn(Of(3))), 10f, "the body turns to the way it travels");
            Walk(180f, 0f, 30, moving: false, fromZ: -2f + Speed * Dt * 39);
            Assert.AreEqual(0f, Turn(Of(3)), 5f, "and looks where the player looks again when they stop");
            yield return null;
        }

        [UnityTest] public IEnumerator Your_Own_First_Person_Body_Never_Turns_Away_From_The_View()
        {
            Walk(180f, Speed, 40, me: 3, hideMine: true);
            Assert.AreEqual(0f, Turn(Of(3)), 0.5f);
            Assert.AreEqual(180f, Mathf.Abs(Turn(Of(4))), 10f, "a team mate still turns");
            yield return null;
        }

        // bus-local heading of the drawn body
        float Heading(CrewFigures.Body b) => Mathf.DeltaAngle(0f, (Quaternion.Inverse(_bus.rotation) * b.Figure.transform.rotation).eulerAngles.y);

        [UnityTest] public IEnumerator Your_Own_Body_Faces_Where_You_Look_When_You_Walk_Backwards()
        {
            var previous = SceneManager.GetActiveScene(); SceneManager.SetActiveScene(_scene);
            for (int i = 0; i < 40; i++)
            {
                _view.Crew.Clear();
                _view.Crew.Add(new CrewSight { Player = 3, X = 0f, Z = -Speed * Dt * i, Yaw = 180f, Moving = true });      // S: moving aft
                _figures.Tick(Dt, _view, _bus, new PlayerId(3), true, null, 0f);                                             // still looking forward
            }
            SceneManager.SetActiveScene(previous);
            var b = Of(3);
            Assert.AreEqual(0f, Heading(b), 2f, "the body looks where you look, not where the feet go");
            Assert.Less(_bus.InverseTransformPoint(b.Figure.transform.position).z, _bus.InverseTransformPoint(b.Root.position).z, "and stays behind the eyes");
            yield return null;
        }

        [UnityTest] public IEnumerator A_Driver_Sits_Facing_The_Road_However_They_Walked_To_The_Seat()
        {
            var previous = SceneManager.GetActiveScene(); SceneManager.SetActiveScene(_scene);
            _view.Operators[(int)StationId.Driver] = 3;
            for (int i = 0; i < 40; i++)
            {
                _view.Crew.Clear();
                _view.Crew.Add(new CrewSight { Player = 3, X = 0f, Z = 0f, Yaw = 90f, Moving = false });      // the last step went sideways
                _figures.Tick(Dt, _view, _bus, new PlayerId(99), false, null);
            }
            SceneManager.SetActiveScene(previous);
            Assert.AreEqual(0f, Heading(Of(3)), 2f);
            yield return null;
        }

        [UnityTest] public IEnumerator The_Drivers_Own_Feet_Are_No_Lower_Than_A_Team_Mate_Sees_Them()
        {
            bool cull = PassengerFigure.CullOffscreen; PassengerFigure.CullOffscreen = false;
            try
            {
                _view.Operators[(int)StationId.Driver] = 3;
                var ankles = new float[2, 2];
                for (int own = 0; own < 2; own++)
                {
                    Walk(0f, 0f, 1, moving: false, me: 3, hideMine: own == 1);
                    var animator = Of(3).Figure.Animator; animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                    for (float until = Time.time + 0.7f; Time.time < until; ) { Walk(0f, 0f, 1, moving: false, me: 3, hideMine: own == 1); yield return null; }
                    ankles[own, 0] = _bus.InverseTransformPoint(animator.GetBoneTransform(HumanBodyBones.LeftFoot).position).y;
                    ankles[own, 1] = _bus.InverseTransformPoint(animator.GetBoneTransform(HumanBodyBones.RightFoot).position).y;
                }
                Assert.AreEqual(ankles[0, 0], ankles[1, 0], 0.03f, "left ankle");
                Assert.AreEqual(ankles[0, 1], ankles[1, 1], 0.03f, "right ankle");
            }
            finally { PassengerFigure.CullOffscreen = cull; }
        }

        /// <summary>Where the hand is DRAWN: the middle of the skin that hangs on the hand bone and its fingers. The pose shapes move
        /// the skin away from the skeleton, so the bone alone says nothing about what the player sees.</summary>
        static Vector3 DrawnHand(CrewFigures.Body b, HumanBodyBones which, Mesh bake)
        {
            var hand = b.Figure.Animator.GetBoneTransform(which); Vector3 sum = Vector3.zero; int n = 0;
            foreach (var skin in b.Figure.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var weights = skin.sharedMesh.boneWeights; if (weights.Length == 0 || !skin.name.StartsWith("body")) continue;      // not the clipboard in it
                skin.BakeMesh(bake, true); var verts = bake.vertices; var bones = skin.bones;
                for (int i = 0; i < verts.Length; i++)
                    if (bones[weights[i].boneIndex0].IsChildOf(hand)) { sum += skin.transform.position + skin.transform.rotation * verts[i]; n++; }
            }
            Assert.Greater(n, 0, b.Figure.name + " has skin on its " + which);
            return sum / n;
        }

        [UnityTest] public IEnumerator Every_Drivers_Drawn_Hands_Are_On_The_Grips_And_Leave_Them_With_The_Wheel()
        {
            bool cull = PassengerFigure.CullOffscreen; PassengerFigure.CullOffscreen = false;
            var bake = new Mesh(); var off = new System.Collections.Generic.List<string>();
            try
            {
                for (ulong driver = 1; driver <= 8; driver++)
                {
                    bool own = driver % 2 == 1;             // half seen through their own eyes, half by a team mate
                    _view.Operators[(int)StationId.Driver] = driver;
                    _figures.LeftGrip = _figures.RightGrip = null;
                    Walk(0f, 0f, 1, moving: false, me: driver, hideMine: own);
                    var b = Of(driver); var animator = b.Figure.Animator; animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                    Transform Upper(HumanBodyBones h) => animator.GetBoneTransform(h);
                    for (float until = Time.time + 0.7f; Time.time < until; ) { Walk(0f, 0f, 1, moving: false, me: driver, hideMine: own); yield return null; }
                    var left = Upper(HumanBodyBones.LeftUpperArm).position + _bus.TransformVector(new Vector3(-0.03f, -0.1f, 0.28f));
                    var right = Upper(HumanBodyBones.RightUpperArm).position + _bus.TransformVector(new Vector3(0.03f, -0.1f, 0.28f));
                    _figures.LeftGrip = left; _figures.RightGrip = right;
                    for (float until = Time.time + 0.5f; Time.time < until; ) { Walk(0f, 0f, 1, moving: false, me: driver, hideMine: own); yield return null; }
                    float l = Vector3.Distance(DrawnHand(b, HumanBodyBones.LeftHand, bake), left), r = Vector3.Distance(DrawnHand(b, HumanBodyBones.RightHand, bake), right);
                    if (l > 0.12f || r > 0.12f) off.Add($"{b.Figure.name} own={own} left {l:0.00} m right {r:0.00} m");
                    // up from the wheel: the skin is the pose's again
                    _view.Operators[(int)StationId.Driver] = 0;
                    Walk(0f, 0f, 2, moving: false, me: driver, hideMine: own); yield return null; yield return null;
                    Assert.IsFalse(b.Figure.GetComponentsInChildren<SkinnedMeshRenderer>(true).Any(k => k.sharedMesh.name.Contains("_grip")), b.Figure.name + " let go of the wheel");
                }
                Assert.IsEmpty(off, "drawn hands away from the grips: " + string.Join("; ", off));
            }
            finally { PassengerFigure.CullOffscreen = cull; Object.Destroy(bake); }
        }
    }
#endif
}
