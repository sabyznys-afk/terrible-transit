// What the riders feel: the motion of the bus for the crowd's balance, the lurch with its sign, and the cabin shell that leans with the
// drawn bus (DR-0032).
using UnityEngine;

namespace TerribleTransit.Game
{
    public sealed partial class DemoGame
    {
        readonly BusMotionTracker _riderMotion = new BusMotionTracker(); float _signedSpeed;

        /// <summary>The most a change of speed counts as in one physics step (m/s2): a crash is felt, a speed set to nothing is not 700 m/s2.</summary>
        const float MaxSpeedRate = 45f;

        /// <summary>The motion of the bus as the riders feel it.</summary>
        public BusMotion RiderMotion => _riderMotion.Motion;

        // a new bus, or the bus was put somewhere else: nothing that happened before counts
        void ResetRiderMotion()
        {
            _riderMotion.Reset(); _signedSpeed = 0f; Lurch = 0f;
            if (Crowd != null) { Crowd.Layout = CrewWorld?.Layout; Crowd.Motion = default(BusMotion); }
            Crowd?.Physics?.DrivenBy(_followShell ?? (_followShell = FollowShell));
        }
        System.Action<float> _followShell;

        // d(speed)/dt, with the sign of the speed: braking while backing up pushes the other way from braking forward
        void TrackLurch(float signedSpeed, float dt)
        {
            float rate = Mathf.Clamp((signedSpeed - _signedSpeed) / dt, -MaxSpeedRate, MaxSpeedRate);
            _signedSpeed = signedSpeed;
            Lurch = Mathf.Lerp(Lurch, rate, 0.2f);
        }

        // every physics step: the host reads the motion off the simulation's pose (one clean sample a step)
        void StepRiderPhysics(float dt)
        {
            if (Bus == null) return;
            if (!Replica) _riderMotion.Step(Bus.transform.position, Bus.transform.rotation, dt);
        }

        // after the step's other code, so after the bus has moved: the cabin shell goes where the picture is, lean of the springs
        // included (a client's drawn bus already leans)
        void FollowShell(float dt)
        {
            if (Bus == null || InDepot || Crowd?.Physics == null) return;
            if (!Replica) Crowd.Physics.Follow(Bus.transform.position, Bus.transform.rotation * _tilt, dt);
            else if (BusVisual != null) Crowd.Physics.Follow(BusVisual.position, BusVisual.rotation, dt);
        }

        CabinMonitor _monitor;
        bool _prewarmed;
        static readonly bool NoPrewarm = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-ttPerfNoPrewarm") >= 0;

        // what a first fall would otherwise set up in its own frame: one throwaway ragdoll and the cab screen's camera
        void PrewarmFalls()
        {
            if (_prewarmed || NoPrewarm || PassengerPrefabs == null || PassengerPrefabs.Length == 0) return;
            bool aboard = false;
            foreach (var r in Crowd.Riders) if (r.Aboard) { aboard = true; break; }
            if (!aboard || !FirstPerson || OnTitle || Station != TerribleTransit.Contracts.StationId.Driver) return;
            _prewarmed = true;
            SkeletonRagdoll.Prewarm(PassengerPrefabs[0], gameObject.scene);
            if (_monitor == null) _monitor = gameObject.AddComponent<CabinMonitor>();
            _monitor.Prewarm(Camera, BusVisual, CrewWorld.Layout);
        }
        /// <summary>The screen in the cab that shows who has fallen (tests and the demonstration run).</summary>
        public CabinMonitor CabinMonitor => _monitor;

        // every frame, before the springs tilt the picture: a client reads the motion off the bus it draws
        void ReadRiderMotion()
        {
            if (Replica) _riderMotion.Step(BusVisual.position, BusVisual.rotation, Time.deltaTime);
            if (Crowd != null) Crowd.Motion = _riderMotion.Motion;
            WatchTheCabin();
        }

        // the driver has their back to the passengers: while somebody is on the floor a screen in the cab shows them
        void WatchTheCabin()
        {
            if (Crowd == null || Camera == null || BusVisual == null) return;
            PrewarmFalls();
            bool atWheel = FirstPerson && !OnTitle && Station == TerribleTransit.Contracts.StationId.Driver && (Menu == null || !Menu.Open);
            Vector3? down = null;
            if (atWheel)
                foreach (var r in Crowd.Riders)
                    if (r.Aboard && r.Tumble != null && r.Tumble.Current != SkeletonRagdoll.Phase.Animated && r.Tumble.Pelvis != null)
                    { down = BusVisual.InverseTransformPoint(r.Tumble.Pelvis.position); break; }
            if (_monitor == null)
            {
                if (!down.HasValue) return;
                _monitor = gameObject.AddComponent<CabinMonitor>();
            }
            _monitor.Tick(Camera, BusVisual, CrewWorld.Layout, down, atWheel, Time.deltaTime);
        }
    }
}
