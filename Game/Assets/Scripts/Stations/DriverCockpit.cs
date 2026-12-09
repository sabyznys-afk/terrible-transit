using TerribleTransit.Contracts;
using UnityEngine;

namespace TerribleTransit.Stations
{
    /// <summary>Audio feedback hooks (interface only, no assets yet): a later audio task implements this and maps the events to IAudioService action ids.</summary>
    public interface IDriverAudioHooks
    {
        void OnSeated(PlayerId player);
        void OnLeft(PlayerId player);
        void OnSpeedWarning(bool over);
        void OnDegraded(bool degraded);
    }

    /// <summary>
    /// C10 cockpit: the Driver station's interact point. Owns a DriverStation, a seat anchor and a collider and wires them to the bus.
    /// A player within InteractRadius interacts to become operator (host-validated through StationCore: a second player gets Denied, double-hatting Conflict);
    /// Leave returns the station to Clunky Auto and clears any pending input. Built from code with Create (no serialized assets needed).
    /// </summary>
    public sealed class DriverCockpit : MonoBehaviour, IInteractable
    {
        public const float DefaultInteractRadius = 2.0f;   // PROVISIONAL, metres
        public DriverStation Station; public BusDriveBehaviour Bus; public Transform SeatAnchor; public Collider InteractCollider;
        public float InteractRadius = DefaultInteractRadius;
        public IDriverAudioHooks Audio { get; set; }

        public string PromptKey => Station.PromptKey;
        public PlayerId Operator => Station.Operator;
        public bool CanInteract(PlayerId player) => Station.CanInteract(player);
        public bool InRange(Vector3 worldPos) => (worldPos - transform.position).sqrMagnitude <= InteractRadius * InteractRadius;

        /// <summary>Position-checked interaction (what the player controller calls).</summary>
        public Result TryInteract(PlayerId player, Vector3 playerPosition) => InRange(playerPosition) ? Interact(player) : Result.Fail(ErrorCode.Denied, "out of range");

        public Result Interact(PlayerId player)
        {
            var before = Station.Operator; var r = Station.Interact(player);
            if (r.IsOk && before != player) Audio?.OnSeated(player);
            return r;
        }

        public Result Leave(PlayerId player)
        {
            if (player.IsNone || Station.Operator != player) return Result.Fail(ErrorCode.Denied, "not the operator");
            return Station.SetOperator(PlayerId.None);   // OperatorChanged handler clears input + audio
        }

        void HandleOperatorChanged(StationId id, PlayerId oldOp, PlayerId newOp)
        {
            if (Bus != null) Bus.ClearInput();
            if (newOp.IsNone && !oldOp.IsNone) Audio?.OnLeft(oldOp);
        }

        /// <summary>Build a cockpit under busRoot at a local position. The bus gets its Station wired so efficiency follows the operator.</summary>
        public static DriverCockpit Create(Transform busRoot, StationRegistry registry, BusDriveBehaviour bus, Vector3 localPosition = default)
        {
            var go = new GameObject("DriverCockpit"); if (busRoot != null) go.transform.SetParent(busRoot, false); go.transform.localPosition = localPosition;
            var c = go.AddComponent<DriverCockpit>();
            c.Station = go.AddComponent<DriverStation>(); c.Station.Init(registry); c.Bus = bus; if (bus != null) bus.Station = c.Station;
            var seat = new GameObject("SeatAnchor").transform; seat.SetParent(go.transform, false); seat.localPosition = new Vector3(0f, 0.4f, -0.3f); c.SeatAnchor = seat;
            var box = go.AddComponent<BoxCollider>(); box.size = new Vector3(0.8f, 1.0f, 0.8f); box.center = new Vector3(0f, 0.5f, 0f); c.InteractCollider = box;
            c.Station.OperatorChanged += c.HandleOperatorChanged;
            return c;
        }
    }
}
