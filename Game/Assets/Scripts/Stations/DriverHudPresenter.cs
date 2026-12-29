using TerribleTransit.Contracts;
using UnityEngine;

namespace TerribleTransit.Stations
{
    /// <summary>Feeds DriverHudModel from the bus every frame and shows the view only while the local player operates the Driver station. Raises audio hooks on warning edges.</summary>
    public sealed class DriverHudPresenter : MonoBehaviour
    {
        public DriverHudModel Model { get; } = new DriverHudModel();
        public DriverHudView View; public BusDriveBehaviour Bus; public DriverStation Station; public PlayerId LocalPlayer; public IDriverAudioHooks Audio;
        /// <summary>True on a network client, where the bus is drawn and not simulated and the station's operator is not set here.</summary>
        public System.Func<bool> UseReplicated;
        /// <summary>On a client: the host's bus speed while the local player drives, null while they do not.</summary>
        public System.Func<float?> ReplicatedSpeedKph;
        /// <summary>The bus doors as this screen sees them, and the key that moves them.</summary>
        public System.Func<DoorState> Doors; public System.Func<string> DoorKey;
        /// <summary>A client is told the host's gearbox as one byte: 0 automatic, else the gear + 2.</summary>
        public System.Func<byte> ReplicatedGear;
        SpeedState _lastSpeed; bool _lastDegraded;

        void Update() => Refresh();

        /// <summary>One frame of the HUD (also called by tests).</summary>
        public void Refresh()
        {
            bool replica = UseReplicated != null && UseReplicated();
            float? seen = replica ? ReplicatedSpeedKph?.Invoke() : null;
            bool drives = replica ? seen.HasValue : Station != null && !LocalPlayer.IsNone && Station.Operator == LocalPlayer;
            bool show = drives && Bus != null && Bus.Controller != null;
            if (View != null) View.gameObject.SetActive(show);
            if (!show) return;
            // the client is not told whether the host fell back to Clunky Auto, so it shows no such warning
            if (replica)
            {
                Model.UpdateSeen(seen.Value, Bus.Controller.Bus.HandlingProfileId, Bus.SpeedLimitMps);
                byte box = ReplicatedGear?.Invoke() ?? 0; Model.UpdateGear(box > 0, box - 2, false, 0f);
            }
            else { Model.Update(Bus.Controller.Bus, Bus.Route, Bus.SpeedLimitMps, Bus.Controller.Degraded); Model.UpdateGear(Bus.Controller); }
            Model.UpdateDoor(Doors?.Invoke(), DoorKey?.Invoke());
            if (Model.SpeedState != _lastSpeed) { _lastSpeed = Model.SpeedState; Audio?.OnSpeedWarning(_lastSpeed == SpeedState.Over); }
            if (Model.DegradedInput != _lastDegraded) { _lastDegraded = Model.DegradedInput; Audio?.OnDegraded(_lastDegraded); }
            if (View != null) View.Render(Model);
        }
    }
}
