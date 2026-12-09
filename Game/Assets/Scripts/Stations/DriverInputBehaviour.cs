using TerribleTransit.Contracts;
using UnityEngine;

namespace TerribleTransit.Stations
{
    /// <summary>Scene host for DriverInputAdapter: polls the local player's input once per frame and feeds BusDriveBehaviour.PushInput while that player operates the DriverStation.</summary>
    public sealed class DriverInputBehaviour : MonoBehaviour
    {
        public DriverInputAdapter Adapter { get; private set; }
        public void Init(IInputService input, PlayerId localPlayer, DriverStation station, BusDriveBehaviour bus, DriverInputSettings settings = null)
        {
            Adapter = new DriverInputAdapter(input, localPlayer, station, bus.PushInput, bus.ClearInput, settings);
        }
        void Update() { Adapter?.Update(Time.deltaTime); }
    }
}
