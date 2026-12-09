using TerribleTransit.Contracts;
using UnityEngine;

namespace TerribleTransit.Stations
{
    /// <summary>Feeds DriverHudModel from the bus every frame and shows the view only while the local player operates the Driver station. Raises audio hooks on warning edges.</summary>
    public sealed class DriverHudPresenter : MonoBehaviour
    {
        public DriverHudModel Model { get; } = new DriverHudModel();
        public DriverHudView View; public BusDriveBehaviour Bus; public DriverStation Station; public PlayerId LocalPlayer; public IDriverAudioHooks Audio;
        SpeedState _lastSpeed; bool _lastDegraded;

        void Update()
        {
            bool show = Station != null && !LocalPlayer.IsNone && Station.Operator == LocalPlayer && Bus != null && Bus.Controller != null;
            if (View != null) View.gameObject.SetActive(show);
            if (!show) return;
            Model.Update(Bus.Controller.Bus, Bus.Route, Bus.SpeedLimitMps, Bus.Controller.Degraded);
            if (Model.SpeedState != _lastSpeed) { _lastSpeed = Model.SpeedState; Audio?.OnSpeedWarning(_lastSpeed == SpeedState.Over); }
            if (Model.DegradedInput != _lastDegraded) { _lastDegraded = Model.DegradedInput; Audio?.OnDegraded(_lastDegraded); }
            if (View != null) View.Render(Model);
        }
    }
}
