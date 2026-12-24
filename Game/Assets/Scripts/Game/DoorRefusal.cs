using System.Collections.Generic;
using TerribleTransit.Passengers;

namespace TerribleTransit.Game
{
    /// <summary>
    /// D02: a passenger who has escalated to blocking the door (<see cref="PassengerAgent.BlockingDoor"/>) stands in the way of the
    /// next close, which jams it. Once each, then they step aside, so a sulk can never hold the bus for good. If they calm down and
    /// lose their temper again they get another go.
    /// </summary>
    public sealed class DoorRefusal
    {
        readonly HashSet<int> _hadTheirJam = new HashSet<int>();

        /// <summary>Call while the door is closing: true when somebody gets in its way now.</summary>
        public bool Obstructs(IReadOnlyList<PassengerAgent> agents)
        {
            for (int i = 0; i < agents.Count; i++)
            {
                var a = agents[i];
                if (!a.BlockingDoor) _hadTheirJam.Remove(a.Id);
                else if (a.State != PassengerState.Alighted && _hadTheirJam.Add(a.Id)) return true;
            }
            return false;
        }
    }
}
