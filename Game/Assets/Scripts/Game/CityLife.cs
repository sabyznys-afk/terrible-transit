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

        sealed class Seen { public GameObject Body; public PassengerFigure Figure; public int Model; }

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
                    Place(seen, route, at, m, 0.14f);
                    seen.Figure.Set(PassengerPose.walk); seen.Figure.Stride(m.Speed); seen.Figure.Tick(dt);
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
            if (spare.Count > 0) { seen = spare.Pop(); seen.Body.SetActive(true); }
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
                }
            }
            shown[number] = seen;
            return seen;
        }
    }
}
