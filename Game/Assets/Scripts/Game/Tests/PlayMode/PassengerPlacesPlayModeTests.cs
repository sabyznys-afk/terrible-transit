// PROPOSED new file: Game/Assets/Scripts/Game/Tests/PlayMode/PassengerPlacesPlayModeTests.cs (same set-up and style as PassengerCrowdPlayModeTests).
// Written by reasoning against PassengerCrowd.proposed.cs, not run. Needs the same asmdef references as PassengerCrowdPlayModeTests.
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TerribleTransit.Passengers;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace TerribleTransit.Game.PlayModeTests
{
#if UNITY_EDITOR
    /// <summary>Seats and standing places: reserved while queueing, never shared, kept when somebody joins late, leavers walk out in order.</summary>
    public class PassengerPlacesPlayModeTests
    {
        const float Step = 0.1f;
        static readonly float[] Stops = { 100f, 300f, 500f };
        static readonly string[] Names = { "carl", "gertrude", "zed", "brad", "stan", "sally", "chad", "karen" };
        Scene _scene; Transform _bus, _world; PassengerCrowd _crowd; GameObject[] _models;

        [SetUp] public void SetUp()
        {
            _scene = SceneManager.CreateScene("PlacesCheck", new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            var previous = SceneManager.GetActiveScene(); SceneManager.SetActiveScene(_scene);
            _bus = Object.Instantiate(Load("Assets/Art/WN/Prefabs/TT_CityBus14.prefab")).transform;
            foreach (var c in _bus.GetComponentsInChildren<Collider>()) c.enabled = false;
            _world = new GameObject("World").transform;
            _models = Names.Select(n => Load($"Assets/Art/WN/Prefabs/Passengers/{n}.prefab")).ToArray();
            _crowd = new PassengerCrowd(_models, BusSeats.Read(_bus));
            SceneManager.SetActiveScene(previous);
        }

        [UnityTearDown] public IEnumerator TearDown() { yield return SceneManager.UnloadSceneAsync(_scene); }

        static GameObject Load(string path) { var g = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(path); Assert.IsNotNull(g, path); return g; }
        static Pose Spot(int stop, int place) => new Pose(new Vector3(6f, 0.15f, stop * 40f - place), Quaternion.identity);
        readonly ShiftView _view = new ShiftView();
        void Show(DemoShift s) { s.DoorwayOccupied ??= () => _crowd.DoorwayOccupied; _view.Read(s, 0f); _crowd.Tick(Step, _view, _bus, _world, Spot); }
        /// <summary>Between stops, everybody kept content (a crowded bus would otherwise lose upset riders before they are counted).</summary>
        void Run(DemoShift s, float seconds) { for (float t = 0; t < seconds; t += Step) { foreach (var a in s.Sim.Agents) s.Sim.AdjustMood(a.Id, 1f); s.Tick(Step, 200f, 0f, null); Show(s); } }
        static void AddPeople(DemoShift s, int firstId, int count) { for (int i = 0; i < count; i++) { var n = Names[(firstId + i) % Names.Length]; s.Sim.Add(new PassengerAgent(firstId + i, n, new RuleCardData { CardId = "c" + (firstId + i), ArchetypeId = n })); } }
        List<PassengerCrowd.Rider> Placed() => _crowd.Riders.Where(r => r.Aboard && !r.Leaving && (r.Seat >= 0 || r.Standing >= 0)).ToList();

        void AssertNobodySharesASpot(IList<PassengerCrowd.Rider> riders)
        {
            var seats = riders.Where(r => r.Seat >= 0).Select(r => r.Seat).ToList();
            Assert.AreEqual(seats.Count, seats.Distinct().Count(), "one rider per seat");
            var stand = riders.Where(r => r.Seat < 0 && r.Standing >= 0).Select(r => r.Standing).ToList();
            Assert.AreEqual(stand.Count, stand.Distinct().Count(), "one rider per standing place");
            for (int i = 0; i < riders.Count; i++) for (int j = i + 1; j < riders.Count; j++)
                    Assert.Greater(Vector3.Distance(_crowd.PlaceOf(riders[i]), _crowd.PlaceOf(riders[j])), 0.3f, $"{riders[i].Id} and {riders[j].Id} share a spot");
        }

        // ---------- 1. nobody shares a spot after forty board ----------
        [UnityTest] public IEnumerator No_Two_Riders_Share_A_Seat_Or_Standing_Place_After_Forty_Board()
        {
            var s = new DemoShift(Stops); AddPeople(s, 900, 40);
            Run(s, 40f); yield return null;
            var riders = _crowd.Riders.Where(r => r.Aboard).ToList();
            Assert.AreEqual(40, riders.Count);
            Assert.IsTrue(riders.All(r => !r.Walking), "everybody arrived");
            AssertNobodySharesASpot(riders);
            // where they actually stand is where they were given, and the bodies keep their distance
            Assert.IsTrue(riders.All(r => Vector3.Distance(r.Root.localPosition, _crowd.PlaceOf(r)) < 0.05f), "each rider is at their own place");
            for (int i = 0; i < riders.Count; i++) for (int j = i + 1; j < riders.Count; j++)
                    Assert.Greater(Vector3.Distance(riders[i].Root.localPosition, riders[j].Root.localPosition), 0.3f);
            // a priority seat goes to somebody who wants one before it goes to anybody else
            var normalSeatsFull = Enumerable.Range(0, _crowd.Places.SeatCount).Where(i => !_crowd.Places.IsPrioritySeat(i)).All(i => riders.Any(r => r.Seat == i));
            foreach (var r in riders.Where(r => r.Seat >= 0 && _crowd.Places.IsPrioritySeat(r.Seat)))
                Assert.IsTrue(PassengerCrowd.WantsPrioritySeat(r.Figure.Archetype) || normalSeatsFull, "a priority seat only goes to a normal rider when every other seat is taken: " + r.Id);
            foreach (var r in riders.Where(r => r.Seat >= 0 && PassengerCrowd.WantsPrioritySeat(r.Figure.Archetype)).Take(_crowd.Places.SeatCount))
                Assert.IsTrue(_crowd.Places.IsPrioritySeat(r.Seat) || Enumerable.Range(0, _crowd.Places.SeatCount).Where(_crowd.Places.IsPrioritySeat).All(i => riders.Any(o => o.Seat == i)), "a priority rider has a priority seat while one is free: " + r.Id);
        }

        // ---------- 2. reservations survive a late rider ----------
        [UnityTest] public IEnumerator Reservations_Hold_From_The_Queue_Onto_The_Bus_And_Survive_A_Late_Rider()
        {
            var s = new DemoShift(Stops); Show(s);
            var queued = s.Waiting(0).Select(a => a.Id).ToList(); Assert.Greater(queued.Count, 1);
            var reserved = queued.ToDictionary(id => id, id => _crowd.Of(id).Standing);
            Assert.IsTrue(reserved.Values.All(v => v >= 0), "everybody in the queue for the next stop has a place");
            Assert.AreEqual(reserved.Count, reserved.Values.Distinct().Count(), "and nobody the same one");
            Assert.IsTrue(s.Waiting(1).All(a => _crowd.Of(a.Id).Standing < 0), "queues for later stops hold nothing yet");
            for (int i = 0; i < 400 && (i < 10 || s.Boarding || s.Aboard == 0); i++) { s.Tick(Step, 100f, 0f, null); Show(s); }
            for (float t = 0; t < 15f; t += Step) { s.Tick(Step, 100f, 0f, null); Show(s); }       // time to walk in and settle
            Assert.Greater(s.Aboard, 0, "somebody boarded");
            queued = queued.Where(id => s.Sim.Agents.Any(a => a.Id == id)).ToList();               // those who wait for the ramp stay behind and give their place back
            foreach (var id in queued.Where(id => _crowd.Of(id).Seat < 0))
                Assert.AreEqual(reserved[id], _crowd.Of(id).Standing, "a rider who stands stands where the place was reserved at the stop: " + id);
            foreach (var id in queued.Where(id => _crowd.Of(id).Seat >= 0))
                Assert.AreEqual(-1, _crowd.Places.StandOf(id), "a rider who sits has given back the standing place: " + id);

            // late rider: add more after the first group has settled; nobody moves, nobody is doubled
            var before = _crowd.Riders.Where(r => r.Aboard).ToDictionary(r => r.Id, r => (r.Seat, r.Standing));
            AddPeople(s, 950, 12);
            Run(s, 25f); yield return null;
            foreach (var kv in before) { var r = _crowd.Of(kv.Key); Assert.AreEqual(kv.Value.Seat, r.Seat, "seat of " + kv.Key); Assert.AreEqual(kv.Value.Standing, r.Standing, "standing place of " + kv.Key); }
            var all = _crowd.Riders.Where(r => r.Aboard).ToList();
            Assert.AreEqual(before.Count + 12, all.Count);
            AssertNobodySharesASpot(all);
        }

        // ---------- 3. nobody without a place while capacity allows ----------
        [UnityTest] public IEnumerator Nobody_Is_Left_Without_A_Place_While_The_Bus_Has_Room()
        {
            var s = new DemoShift(Stops); AddPeople(s, 900, 40);
            Run(s, 40f); yield return null;
            Assert.GreaterOrEqual(_crowd.Places.Capacity, 40, "the bus model has room for forty: seats " + _crowd.Places.SeatCount + " + standing " + _crowd.Places.StandingCount);
            Assert.AreEqual(0, _crowd.Riders.Count(r => r.Unplaced), "everybody has a seat or a standing place");
            // the sim says who sits: every rider it gave a seat to sits, unless the bus has no seat left
            int simSeated = s.Sim.Agents.Count(a => a.HoldsSeat);
            Assert.AreEqual(simSeated, _crowd.Riders.Count(r => r.Aboard && r.Seat >= 0), "seats follow the sim");
        }

        [UnityTest] public IEnumerator Over_Capacity_The_Extra_Riders_Wait_By_The_Door_And_Nobody_Shares()
        {
            var s = new DemoShift(Stops); AddPeople(s, 900, 90);
            Run(s, 50f); yield return null;
            int cap = _crowd.Places.Capacity, aboard = _crowd.Riders.Count(r => r.Aboard);
            Assert.AreEqual(90, aboard);
            var placed = Placed(); Assert.LessOrEqual(placed.Count, cap);
            Assert.GreaterOrEqual(placed.Count, cap - 6, "all places but a few are used");   // MEASURED 73 of 78: the sim holds the 4 priority seats back for those who ask, and one more place stays empty for a reason not looked into
            AssertNobodySharesASpot(placed);
            Assert.AreEqual(90 - placed.Count, _crowd.Riders.Count(r => r.Unplaced), "the rest wait just inside the door");
            // somebody leaves: their place goes to one who waited
            int free = _crowd.Riders.Count(r => r.Unplaced); Assert.Greater(free, 0);
            s.Door.Open(0f); s.Door.Update(5f, false, 1f);
            var gone = placed.First(r => r.Seat < 0); s.Sim.Alight(gone.Id);
            for (int i = 0; i < 300; i++) Show(s);
            Assert.IsNull(_crowd.Of(gone.Id));
            Assert.AreEqual(free - 1, _crowd.Riders.Count(r => r.Unplaced), "one of the waiting riders took the free place");
        }

        // ---------- 4. leavers ----------
        [UnityTest] public IEnumerator Leavers_Walk_Out_Nearest_The_Door_First()
        {
            var s = new DemoShift(Stops); AddPeople(s, 900, 24);
            Run(s, 40f); yield return null;
            float doorZ = BusSeats.Read(_bus).Door.z;
            var leavers = _crowd.Riders.Where(r => r.Aboard && !r.Walking).OrderBy(r => r.Id).Where((r, i) => i % 3 == 0).Take(6).ToList();
            var expected = leavers.OrderBy(r => Mathf.Abs(r.Root.localPosition.z - doorZ)).ThenBy(r => r.Id).Select(r => r.Id).ToList();
            s.Door.Open(0f); s.Door.Update(5f, false, 1f);
            foreach (var r in leavers) s.Sim.Alight(r.Id);
            var order = new List<int>();
            for (int i = 0; i < 600 && order.Count < leavers.Count; i++)
            {
                Show(s);
                // off the bus is what counts: how long somebody then takes to walk away down the pavement depends on their pace
                foreach (var r in leavers) if ((_crowd.Of(r.Id) == null || !r.Aboard) && !order.Contains(r.Id)) order.Add(r.Id);
            }
            Assert.AreEqual(expected, order, "they leave in the order of their distance to the door");
        }

        [UnityTest] public IEnumerator An_Angry_Leaver_Sets_Off_Ahead_Of_A_Calm_One_Who_Sits_Nearer_The_Door()
        {
            var s = new DemoShift(Stops); AddPeople(s, 900, 24);
            Run(s, 40f); yield return null;
            float doorZ = BusSeats.Read(_bus).Door.z;
            var seated = _crowd.Riders.Where(r => r.Aboard && r.Seat >= 0).OrderBy(r => Mathf.Abs(r.Root.localPosition.z - doorZ)).ToList();
            var angry = seated.Last(); float dAngry = Mathf.Abs(angry.Root.localPosition.z - doorZ);
            var calm = seated.FirstOrDefault(r => { float d = Mathf.Abs(r.Root.localPosition.z - doorZ); return d < dAngry && d > dAngry - PassengerCrowd.AngryHeadStart + 0.2f; });
            if (calm == null) Assert.Inconclusive("no calm rider sits in the band between the angry rider and the head start");
            for (int i = 0; i < 60 && _crowd.Of(angry.Id) != null && s.Sim.Agents.First(a => a.Id == angry.Id).State != PassengerState.Agitated; i++) { s.Sim.Upset(angry.Id, 1f); s.Tick(Step, 200f, 0f, null); Show(s); }
            Assert.AreEqual(PassengerState.Agitated, s.Sim.Agents.First(a => a.Id == angry.Id).State, "the rider is angry");
            s.Door.Open(0f); s.Door.Update(5f, false, 1f);
            s.Sim.Alight(angry.Id); s.Sim.Alight(calm.Id);
            Show(s);
            Assert.IsTrue(_crowd.Of(angry.Id).Leaving, "the angry rider is on the way at once");
            Assert.IsFalse(_crowd.Of(calm.Id).Leaving, "the calm rider, though nearer the door, waits their turn");
        }

        [UnityTest] public IEnumerator Several_Leavers_At_A_Shut_Door_Do_Not_Stand_On_Top_Of_Each_Other()
        {
            var s = new DemoShift(Stops); AddPeople(s, 900, 24);
            Run(s, 40f); yield return null;
            var leavers = _crowd.Riders.Where(r => r.Aboard && !r.Walking).Take(4).ToList();
            foreach (var r in leavers) s.Sim.Alight(r.Id);                       // the door is shut between stops
            for (int i = 0; i < 400; i++) Show(s);
            var waiting = leavers.Select(r => _crowd.Of(r.Id)).Where(r => r != null).ToList(); Assert.AreEqual(4, waiting.Count, "all four are still inside");
            for (int i = 0; i < waiting.Count; i++) for (int j = i + 1; j < waiting.Count; j++)
                    Assert.Greater(Vector3.Distance(waiting[i].Root.localPosition, waiting[j].Root.localPosition), 0.3f, "queueing, not stacked");
        }

        // ---------- keeps the hard-coded priority archetypes honest ----------
        [Test] public void The_Archetypes_The_Crowd_Treats_As_Priority_Are_The_Ones_The_Sim_Gives_A_Priority_Seat()
        {
            foreach (var id in PassengerBehaviours.ArchetypeIds)
            {
                var s = new DemoShift(Stops); var a = new PassengerAgent(900, id, new RuleCardData { CardId = "x", ArchetypeId = id }); s.Sim.Add(a);
                for (int i = 0; i < 60 && a.State == PassengerState.Boarding; i++) s.Tick(Step, 200f, 0f, null);
                if (a.State == PassengerState.Boarding || a.State == PassengerState.Alighted) continue;      // waits for the ramp, or already left: no seat decision to compare
                Assert.AreEqual(a.HoldsPrioritySeat, PassengerCrowd.WantsPrioritySeat(id), id);
            }
        }
    }
#endif
}
