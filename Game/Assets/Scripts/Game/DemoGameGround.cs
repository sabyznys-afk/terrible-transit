using System.Collections.Generic;
using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>
    /// People stand on the ground that is drawn: the city's <see cref="StreetGround"/> for waiting and leaving passengers and
    /// crew off the bus, the hall's floor for the crew in the depot.
    /// </summary>
    public sealed partial class DemoGame
    {
        /// <summary>The height of the generated city's ground; null with the plain street.</summary>
        public StreetGround Ground => _city != null ? _city.Ground : null;

        System.Func<Vector3, float> _streetY;
        System.Func<Vector3, float?> _hallFloor;
        readonly List<FigureRig> _hallCrew = new List<FigureRig>();

        // after the crowd's tick, so a passenger made this frame gets its planter while it still stands in its own pose
        void GroundPeople()
        {
            if (Ground == null) { Crowd.GroundY = null; return; }
            Crowd.GroundY = _streetY ?? (_streetY = at => Ground != null ? Ground.Height(at.x, at.z) : at.y);
            foreach (var rider in Crowd.Riders)
            {
                if (rider.Root == null || rider.Root.TryGetComponent<FootPlanter>(out _)) continue;
                var r = rider;      // aboard, the bus's floor is under them and the feet stay as the clip has them
                FootPlanter.On(r.Root.gameObject, at => !r.Aboard && Ground != null ? Ground.Height(at.x, at.z) : (float?)null);
            }
        }

        void GroundDepot()
        {
            Depot.GetComponentsInChildren(_hallCrew);
            foreach (var crew in _hallCrew)
                if (!crew.TryGetComponent<FootPlanter>(out _))
                    FootPlanter.On(crew.gameObject, _hallFloor ?? (_hallFloor = at => DepotHall.Floor));
        }
    }
}
