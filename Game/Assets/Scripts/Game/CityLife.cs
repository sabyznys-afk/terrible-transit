using System.Collections.Generic;
using TerribleTransit.CityGen;
using TerribleTransit.Contracts;
using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>
    /// Where the people and cars in the street are (DR-0027): a pure function of their number and the time, so that nothing
    /// is simulated for what nobody can see.
    /// </summary>
    public static class CityLifePlan
    {
        public const float WalkerSpacingM = 14f, CarSpacingM = 95f, CarSpeedMps = 10f;
        /// <summary>Metres from the middle of the street: cars in the oncoming lane (left), walkers well back from the queue at the kerb.</summary>
        public const float CarX = -2.6f, WalkInnerX = 6.3f, WalkOuterX = 7.7f;

        public struct Mover { public float Start, X, Speed; public int Direction; }

        static float Unit(int number, int salt) => ((uint)((number + 1) * 2654435761u + salt * 40503u) >> 8) % 1000 / 1000f;

        public static int Walkers(float routeM) => Mathf.FloorToInt(routeM / WalkerSpacingM) * 2;
        public static int Cars(float routeM) => Mathf.FloorToInt(routeM / CarSpacingM);

        /// <summary>Even numbers walk on the right pavement, odd numbers on the left.</summary>
        public static Mover Walker(int number) => new Mover
        {
            Start = (number / 2) * WalkerSpacingM + (Unit(number, 1) - 0.5f) * WalkerSpacingM * 0.8f,
            X = (number % 2 == 0 ? 1f : -1f) * Mathf.Lerp(WalkInnerX, WalkOuterX, Unit(number, 2)),
            Speed = Mathf.Lerp(0.9f, 1.6f, Unit(number, 3)),
            Direction = Unit(number, 4) < 0.5f ? -1 : 1
        };

        /// <summary>All drive the same speed, so none ever runs into the one ahead.</summary>
        public static Mover Car(int number) => new Mover
        { Start = number * CarSpacingM + (Unit(number, 5) - 0.5f) * CarSpacingM * 0.5f, X = CarX, Speed = CarSpeedMps, Direction = -1 };

        public static float Along(in Mover m, float seconds, float routeM) => Mathf.Repeat(m.Start + m.Direction * m.Speed * seconds, routeM);
    }

    /// <summary>Draws the walkers and cars near the bus, reusing the figures that dropped out of sight. Pictures only: nothing collides.</summary>
    public sealed class CityLife : MonoBehaviour
    {
        public const float WalkersBehindM = 45f, WalkersAheadM = 85f, CarsBehindM = 60f, CarsAheadM = 180f;

        sealed class Seen { public GameObject Body; public PassengerFigure Figure; public int Model; public bool Placed; public float Speed; }

        /// <summary>How fast a walker turns, degrees per second; a move longer than JumpM in one frame is a new place, not a step.</summary>
        const float TurnDegreesPerSec = 240f, JumpM = 1.5f;
        CityWorld _city;                        // for its ground and pavement lanes; null without one
        System.Func<Vector3, float?> _underfoot;

        GameObject[] _people, _cars;
        readonly Dictionary<int, Seen> _walking = new Dictionary<int, Seen>(), _driving = new Dictionary<int, Seen>();
        readonly Stack<Seen> _idle = new Stack<Seen>(), _parked = new Stack<Seen>();
        float _seconds;
        int _made;

        public int WalkersShown => _walking.Count;
        public int CarsShown => _driving.Count;
        public int FiguresMade => _made;
        public IEnumerable<Transform> Walkers { get { foreach (var s in _walking.Values) yield return s.Body.transform; } }
        public IEnumerable<Transform> Cars { get { foreach (var s in _driving.Values) yield return s.Body.transform; } }

        public void Init(GameObject[] people, GameObject[] town)
        {
            _people = people;
            _city = GetComponentInParent<CityWorld>();
            if (_city != null) _underfoot = at => _city.Ground.Height(at.x, at.z);
            var cars = new List<GameObject>();
            foreach (var p in town ?? new GameObject[0])
                if (p != null && System.Array.IndexOf(PropProxies.CarModels, p.name) >= 0) cars.Add(p);
            _cars = cars.ToArray();
        }

        public void Tick(float dt, IRouteSource route, float busM)
        {
            float length = route.TotalLengthMeters;
            _seconds += dt;
            if (_people != null && _people.Length > 0)
                for (int i = 0, n = CityLifePlan.Walkers(length); i < n; i++)
                {
                    var m = CityLifePlan.Walker(i);
                    float at = CityLifePlan.Along(m, _seconds, length);
                    var seen = Keep(_walking, _idle, _people, i, at - busM, WalkersBehindM, WalkersAheadM, true);
                    if (seen == null) continue;
                    Walk(seen, route, at, m, dt);
                    seen.Figure.Set(PassengerPose.walk); seen.Figure.Stride(seen.Speed); seen.Figure.Tick(dt);
                }
            if (_cars.Length > 0)
                for (int i = 0, n = CityLifePlan.Cars(length); i < n; i++)
                {
                    var m = CityLifePlan.Car(i);
                    float at = CityLifePlan.Along(m, _seconds, length);
                    var seen = Keep(_driving, _parked, _cars, i, at - busM, CarsBehindM, CarsAheadM, false);
                    if (seen != null) Place(seen, route, at, m, 0.02f);
                }
        }

        static void Place(Seen seen, IRouteSource route, float at, in CityLifePlan.Mover m, float height)
        {
            var position = RouteScenery.Point(route, at, m.X, height, out var facing);
            if (m.Direction < 0) facing *= Quaternion.Euler(0f, 180f, 0f);
            seen.Body.transform.SetPositionAndRotation(position, facing);
        }

        // A walker's place: in the pavement's free lane, on the ground, facing and striding the way they really move.
        void Walk(Seen seen, IRouteSource route, float at, in CityLifePlan.Mover m, float dt)
        {
            var position = RouteScenery.Point(route, at, m.X, 0.14f, out var facing);
            var body = seen.Body.transform;
            if (_city != null)
            {
                var ground = _city.Ground;
                int side = m.X < 0f ? -1 : 1;
                ground.Project(position.x, position.z, out double along, out _);
                float x = side * _city.Lanes.Lateral(along, side, Mathf.InverseLerp(CityLifePlan.WalkInnerX, CityLifePlan.WalkOuterX, Mathf.Abs(m.X)));
                position = RouteScenery.Point(route, at, x, 0f, out facing);
                position.y = ground.Height(position.x, position.z);
            }
            if (m.Direction < 0) facing *= Quaternion.Euler(0f, 180f, 0f);
            var step = position - body.position; step.y = 0f;
            if (!seen.Placed || step.sqrMagnitude > JumpM * JumpM)
            {
                seen.Placed = true; seen.Speed = m.Speed;
                body.SetPositionAndRotation(position, facing);
                return;
            }
            if (dt <= 0f) return;
            position.y = StreetGround.Ease(body.position.y, position.y, dt);
            float moved = step.magnitude;
            seen.Speed = Mathf.Lerp(seen.Speed, moved / dt, 1f - Mathf.Exp(-10f * dt));
            var want = moved > 1e-4f ? Quaternion.LookRotation(step / moved) : facing;
            body.SetPositionAndRotation(position, Quaternion.RotateTowards(body.rotation, want, TurnDegreesPerSec * dt));
        }

        // the one for this number while it is near the bus, else nothing; a body that drops out waits for the next number
        Seen Keep(Dictionary<int, Seen> shown, Stack<Seen> spare, GameObject[] models, int number, float ahead, float behindM, float aheadM, bool person)
        {
            bool near = ahead > -behindM && ahead < aheadM;
            if (shown.TryGetValue(number, out var seen))
            {
                if (near) return seen;
                shown.Remove(number); seen.Body.SetActive(false); spare.Push(seen);
                return null;
            }
            if (!near) return null;
            if (spare.Count > 0) { seen = spare.Pop(); seen.Body.SetActive(true); seen.Placed = false; }
            else
            {
                int model = _made++ % models.Length;
                seen = new Seen { Body = RouteScenery.Spawn(models[model], Vector3.zero, Quaternion.identity, transform), Model = model };
                if (person)
                {
                    seen.Figure = seen.Body.GetComponent<PassengerFigure>();
                    int id = 70000 + _made;                                    // no passenger's number, so nobody's twin
                    seen.Figure.Dress(id);
                    PassengerVariation.For(id).Apply(seen.Figure, seen.Figure.Archetype);
                    if (_underfoot != null) FootPlanter.On(seen.Body, _underfoot);
                }
            }
            shown[number] = seen;
            return seen;
        }
    }
}
