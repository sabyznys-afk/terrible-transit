using System;
using System.Collections.Generic;
using TerribleTransit.Contracts;
using TerribleTransit.Crew;
using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>
    /// Something a crew member does on foot (or standing by it in the cabin) at a place on or in the bus: a pump, the fuel
    /// inlet, later a bit of litter, a dirty window, an inspection point. The player presses the use key near it.
    /// <para>The host is in charge: it checks the distance, times the hold and runs <see cref="Complete"/>. A client only asks
    /// (<c>CrewCommand.Service</c> with <see cref="Code"/>). <see cref="At"/> and <see cref="Prompt"/> must therefore answer on a
    /// client too, from state the client has.</para>
    /// </summary>
    public sealed class ServicePoint
    {
        /// <summary>Unique, goes over the wire. 1-9 are fuel.</summary>
        public byte Code;
        /// <summary>Metres, measured flat.</summary>
        public float Reach = 1.1f;
        /// <summary>0: done at the press. Else the player must stay in reach this long (walking off drops it, as in the depot).</summary>
        public float HoldSeconds;
        public CrewLevel Level = CrewLevel.Cabin;
        /// <summary>Where it is, bus-local (x right, z forward).</summary>
        public Func<Vector3> At;
        /// <summary>The localization key of what pressing would do for this player, or null when there is nothing to do.</summary>
        public Func<PlayerId, string> Prompt;
        /// <summary>Host only.</summary>
        public Action<PlayerId> Complete;
    }

    public sealed partial class DemoGame
    {
        struct ServiceJob { public byte Code; public float Left; }

        readonly List<ServicePoint> _services = new List<ServicePoint>();
        readonly Dictionary<ulong, ServiceJob> _serviceJobs = new Dictionary<ulong, ServiceJob>();
        readonly List<ulong> _jobKeys = new List<ulong>();

        public IReadOnlyList<ServicePoint> ServicePoints => _services;

        /// <summary>Put a point on this bus (one with the same code is replaced). The list is rebuilt with every bus.</summary>
        public void AddServicePoint(ServicePoint point)
        {
            _services.RemoveAll(p => p.Code == point.Code);
            _services.Add(point);
        }

        // called by SpawnBus; further kinds of work at the bus are added here
        void RegisterServicePoints()
        {
            _services.Clear(); _serviceJobs.Clear();
            AddFuelPoints();
            AddConditionPoints();
            AddWorldJobPoints();
        }

        ServicePoint ServiceWith(byte code) { foreach (var p in _services) if (p.Code == code) return p; return null; }

        // where this player's body is, from what this screen knows
        bool TryServiceBody(PlayerId who, out float x, out float z, out CrewLevel level)
        {
            x = z = 0f; level = CrewLevel.Cabin;
            if (!Replica)
            {
                if (Roster == null || !Roster.TryGet(who, out var s)) return false;
                x = s.X; z = s.Z; level = s.Level; return true;
            }
            if (!View.TryCrew(who.Value, out var c)) return false;
            x = c.X; z = c.Z; level = c.Level; return true;
        }

        static float FlatDistance(Vector3 at, float x, float z) => Mathf.Sqrt((at.x - x) * (at.x - x) + (at.z - z) * (at.z - z));

        bool InReachOf(PlayerId who, ServicePoint p, float slack) =>
            TryServiceBody(who, out float x, out float z, out var level) && level == p.Level && FlatDistance(p.At(), x, z) <= p.Reach + slack;

        /// <summary>The nearest point this player can do something at just now, or null.</summary>
        public ServicePoint ServicePointFor(PlayerId who, out string promptKey)
        {
            ServicePoint best = null; promptKey = null; float nearest = float.MaxValue;
            if (!TryServiceBody(who, out float x, out float z, out var level)) return null;
            foreach (var p in _services)
            {
                if (p.Level != level) continue;
                float d = FlatDistance(p.At(), x, z);
                if (d > p.Reach || d >= nearest) continue;
                var key = p.Prompt(who);
                if (key == null) continue;
                best = p; promptKey = key; nearest = d;
            }
            return best;
        }

        /// <summary>The use key: true when there was something here to do (a client asks the host).</summary>
        public bool UseServicePoint()
        {
            if (Station.HasValue) return false;
            var p = ServicePointFor(Me, out _);
            if (p == null) return false;
            if (Replica) Link.Send(CrewCommand.Service, (StationId)p.Code);
            else RequestService(Me, p.Code);
            return true;
        }

        /// <summary>Host: a player asks to use a point. Refused unless they stand by it and there is something to do.</summary>
        public bool RequestService(PlayerId who, byte code)
        {
            if (Replica) return false;
            var p = ServiceWith(code);
            if (p == null || StationOf(who).HasValue || !InReachOf(who, p, 0.15f) || p.Prompt(who) == null) return false;
            if (p.HoldSeconds <= 0f) { p.Complete(who); return true; }
            if (!_serviceJobs.TryGetValue(who.Value, out var job) || job.Code != code) _serviceJobs[who.Value] = new ServiceJob { Code = code, Left = p.HoldSeconds };
            return true;
        }

        /// <summary>How far this player's held job has come, 0..1, or -1 (host and offline).</summary>
        public float ServiceProgress(PlayerId who)
        {
            if (!_serviceJobs.TryGetValue(who.Value, out var job)) return -1f;
            var p = ServiceWith(job.Code);
            return p == null || p.HoldSeconds <= 0f ? -1f : Mathf.Clamp01(1f - job.Left / p.HoldSeconds);
        }

        void TickServices(float dt)
        {
            if (_serviceJobs.Count == 0) return;
            _jobKeys.Clear(); _jobKeys.AddRange(_serviceJobs.Keys);
            foreach (var key in _jobKeys)
            {
                var job = _serviceJobs[key]; var who = new PlayerId(key); var p = ServiceWith(job.Code);
                if (p == null || !InReachOf(who, p, 0.3f) || p.Prompt(who) == null) { _serviceJobs.Remove(key); continue; }
                job.Left -= dt;
                if (job.Left > 0f) { _serviceJobs[key] = job; continue; }
                _serviceJobs.Remove(key);
                p.Complete(who);
            }
        }
    }
}
