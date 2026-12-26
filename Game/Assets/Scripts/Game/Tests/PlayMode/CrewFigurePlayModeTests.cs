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
    }
#endif
}
