using System;
using System.Collections.Generic;
using TerribleTransit.Contracts;

namespace TerribleTransit.Stations
{
    /// <summary>Tracks which player operates which station. Shared by all stations of one bus. Pure C#, no UnityEngine.</summary>
    public sealed class StationRegistry
    {
        readonly Dictionary<PlayerId, StationId> _operating = new Dictionary<PlayerId, StationId>();
        public bool AllowDoubleHat { get; set; }

        public bool IsOperatingElsewhere(PlayerId p, StationId except) =>
            !p.IsNone && _operating.TryGetValue(p, out var s) && s != except;

        internal void Set(StationId station, PlayerId oldOp, PlayerId newOp)
        {
            if (!oldOp.IsNone && _operating.TryGetValue(oldOp, out var s) && s == station) _operating.Remove(oldOp);
            if (!newOp.IsNone) _operating[newOp] = station;
        }
    }

    /// <summary>Pure station state: operator, efficiency, host-side conflict rule. StationBase wraps it for Unity.</summary>
    public sealed class StationCore
    {
        readonly StationRegistry _registry;
        public StationId Id { get; }
        public PlayerId Operator { get; private set; }
        public bool IsManned => !Operator.IsNone;
        public float Efficiency => IsManned ? StationRules.ManualEfficiency : StationRules.ClunkyAutoEfficiency;
        public event Action<StationId, PlayerId, PlayerId> OperatorChanged;

        public StationCore(StationId id, StationRegistry registry)
        {
            Id = id; _registry = registry ?? throw new ArgumentNullException(nameof(registry));
        }

        /// <summary>None => Clunky Auto. Conflict if the player already operates another station and double-hat is not allowed.</summary>
        public Result SetOperator(PlayerId player)
        {
            if (player == Operator) return Result.Ok;
            if (!_registry.AllowDoubleHat && _registry.IsOperatingElsewhere(player, Id))
                return Result.Fail(ErrorCode.Conflict, "player already operates another station");
            var old = Operator;
            Operator = player;
            _registry.Set(Id, old, player);
            OperatorChanged?.Invoke(Id, old, player);
            return Result.Ok;
        }
    }
}