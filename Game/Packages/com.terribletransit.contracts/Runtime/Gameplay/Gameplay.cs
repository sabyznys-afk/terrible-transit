using System;
using System.Collections.Generic;

namespace TerribleTransit.Contracts
{
    public static class StationRules
    {
        public const float ManualEfficiency = 1.0f;
        public const float ClunkyAutoEfficiency = 0.6f;     // F-038; tolerance +-5 points in tests (C04)
    }

    /// <summary>One implementation per station (C10-C17). Operator None == Clunky Auto at 60 percent.</summary>
    public interface IStation
    {
        StationId Id { get; }
        bool IsManned { get; }
        PlayerId Operator { get; }
        float Efficiency { get; }
        Result SetOperator(PlayerId player);          // host-validated; None => Clunky Auto; Conflict if player already operates another station without double-hat permission
        void SetOperator(ulong playerId);             // v1.0 shim
        event Action<StationId, PlayerId, PlayerId> OperatorChanged;   // (station, old, new)
    }

    public interface IRuleCard
    {
        string Want { get; }
        string Peeve { get; }
        string Quirk { get; }
        bool IsSatisfied(IReadOnlyDictionary<string, float> worldState);
    }

    public interface IPassengerAgent
    {
        int Id { get; }
        string ArchetypeId { get; }
        IRuleCard Card { get; }
        float Mood { get; }             // 0..1
        float Boredom { get; }          // 0..1
        bool IsActive { get; }          // holds an ActivePassenger body (max 12)
    }
}
