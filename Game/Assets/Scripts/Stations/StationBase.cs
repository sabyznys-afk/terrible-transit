using System;
using TerribleTransit.Contracts;
using UnityEngine;

namespace TerribleTransit.Stations
{
    /// <summary>Base for all 8 stations (C10-C17 derive from it). Implements IStation and IInteractable over StationCore.</summary>
    public abstract class StationBase : MonoBehaviour, IStation, IInteractable
    {
        StationCore _core;
        StationRegistry _registry;

        public abstract StationId Id { get; }
        public virtual string PromptKey => "station.interact." + Id.ToString().ToLowerInvariant();

        /// <summary>Call once after creating the component (the bus owns one shared registry).</summary>
        public void Init(StationRegistry registry) { _registry = registry; _core = new StationCore(Id, registry); }
        StationCore Core => _core ?? throw new InvalidOperationException("Station not initialised: call Init(registry)");

        public bool IsManned => Core.IsManned;
        public PlayerId Operator => Core.Operator;
        public float Efficiency => Core.Efficiency;
        public event Action<StationId, PlayerId, PlayerId> OperatorChanged
        {
            add { Core.OperatorChanged += value; }
            remove { Core.OperatorChanged -= value; }
        }

        public Result SetOperator(PlayerId player) => Core.SetOperator(player);
        public void SetOperator(ulong playerId) => Core.SetOperator(new PlayerId(playerId));   // v1.0 shim

        public virtual bool CanInteract(PlayerId player) => !player.IsNone && (Operator.IsNone || Operator == player);
        public virtual Result Interact(PlayerId player) =>
            CanInteract(player) ? SetOperator(player) : Result.Fail(ErrorCode.Denied, "station is manned by someone else");
    }
}