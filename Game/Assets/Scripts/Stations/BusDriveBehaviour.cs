using TerribleTransit.Contracts;
using TerribleTransit.Sim;
using UnityEngine;

namespace TerribleTransit.Stations
{
    /// <summary>
    /// Unity host for the driving stack: FixedUpdate ticks DrivingController (DriverLogic -> BusRouteFollower + HandlingProfile) and mirrors IBusState onto the transform.
    /// Driver input arrives through PushInput (network layer or local input); its age is tracked here so late packets degrade to Clunky Auto.
    /// </summary>
    public sealed class BusDriveBehaviour : MonoBehaviour
    {
        public DrivingController Controller { get; private set; }
        public float SpeedLimitMps = 30f; public float StationEfficiency = 1f;
        /// <summary>When set, the station's real efficiency (1.0 manned / 0.6 Clunky Auto) overrides StationEfficiency.</summary>
        public DriverStation Station;
        /// <summary>Interlock (doors open, parked): the bus is told to stand whatever the driver or Clunky Auto wants.</summary>
        public bool Hold;
        DriverCommand _cmd; bool _latchUp, _latchDown;   // shift pulses survive frames without a FixedUpdate and are consumed by exactly one tick

        public IRouteSource Route { get; private set; }

        public void Init(IRouteSource route, HandlingProfile profile)
        {
            Route = route;
            Controller = new DrivingController(new BusRouteFollower(route, profile.Type, profile.Id), profile); Apply();
        }

        public void PushInput(DriverInput input) { _latchUp |= input.ShiftUp; _latchDown |= input.ShiftDown; input.ShiftUp = _latchUp; input.ShiftDown = _latchDown; _cmd = new DriverCommand { Input = input, AgeSec = 0f, Valid = true }; }
        public void ClearInput() { _cmd = default; }

        void FixedUpdate()
        {
            if (Controller == null) return;
            _cmd.AgeSec += Time.fixedDeltaTime;
            Controller.KeepGear = Hold && Station != null && Station.IsManned;      // doors open: a seated driver keeps their gear
            if (Hold) { Controller.Tick(Time.fixedDeltaTime, default, 0f, StationRules.ClunkyAutoEfficiency); Apply(); return; }
            Controller.Tick(Time.fixedDeltaTime, _cmd, SpeedLimitMps, Station != null ? Station.Efficiency : StationEfficiency); _latchUp = _latchDown = false; _cmd.Input.ShiftUp = _cmd.Input.ShiftDown = false; Apply();
        }

        /// <summary>Put the transform where the simulation says the bus is (after it was moved outside a physics step).</summary>
        public void SyncPose() => Apply();

        void Apply()
        {
            var b = Controller.Bus; transform.SetPositionAndRotation(new Vector3(b.Position.X, b.Position.Y, b.Position.Z), Quaternion.Euler(0f, b.YawDegrees, 0f));
        }
    }
}