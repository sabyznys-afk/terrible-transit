using System;
using System.Collections.Generic;
using TerribleTransit.Contracts;
using TerribleTransit.Crew;
using TerribleTransit.Passengers;
using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>
    /// The trouble on board (<see cref="IncidentBoard"/>) in the running game. A crew member on foot walks up, presses the action button
    /// and stays until it is done. The host runs them; clients are told in the status message and their button works through the host.
    /// All numbers here are PROVISIONAL, not tuned by anybody playing.
    /// </summary>
    public sealed partial class DemoGame
    {
        /// <summary>How close a crew member has to stand (m, on the cabin floor).</summary>
        public const float IncidentReach = 1.4f;
        const float SoloPatience = 2f, NightHazard = 0.5f;

        /// <summary>Tests (and nothing else) say how rough the shift is; null: the level's own hazard in a played game, none otherwise.</summary>
        public float? IncidentHazard { get; set; }
        /// <summary>Where a passenger is on the cabin floor (bus-local). Default: where the crowd draws them.</summary>
        public Func<int, (bool ok, float x, float z)> PassengerPlace { get; set; }
        public IncidentBoard IncidentBoard { get; private set; }
        /// <summary>What is wrong right now, for the HUD. Empty when nothing is.</summary>
        public IReadOnlyList<IncidentLine> Incidents => _incidentLines;
        public int IncidentsSettled { get; private set; }

        readonly List<IncidentLine> _incidentLines = new List<IncidentLine>();
        readonly List<IncidentNews> _incidentNews = new List<IncidentNews>();
        readonly List<IncidentCandidate> _incidentCandidates = new List<IncidentCandidate>();
        readonly Dictionary<PlayerId, int> _attending = new Dictionary<PlayerId, int>();
        readonly List<PlayerId> _doneAttending = new List<PlayerId>();
        DemoShift _incidentShift;

        float Hazard => IncidentHazard ?? (!KeepProgress ? 0f : Run != null ? Run.Rules.Spec.HazardIntensity : Shift.Night != null ? NightHazard : 0f);

        public static string IncidentNameKey(IncidentKind kind) => "incident.name." + Word(kind);
        public static string IncidentActionKey(IncidentKind kind) => "incident.do." + Word(kind);
        static string Word(IncidentKind kind)
        {
            switch (kind)
            {
                case IncidentKind.LoudTalker: return "loud_talker";
                case IncidentKind.Dozing: return "dozing";
                case IncidentKind.Sick: return "sick";
                case IncidentKind.Argument: return "argument";
                case IncidentKind.TooMuch: return "too_much";
                case IncidentKind.Smoking: return "smoking";
                case IncidentKind.AisleBlock: return "aisle_block";
                default: return "needs_help";
            }
        }

        void StepIncidents(float dt)
        {
            if (Shift == null || Replica) return;
            if (!ReferenceEquals(_incidentShift, Shift))
            {
                _incidentShift = Shift; IncidentBoard = new IncidentBoard(unchecked((ulong)ShiftSeed));
                _attending.Clear(); _incidentLines.Clear(); IncidentsSettled = 0; _lastSettled = default;
            }
            IncidentBoard.PatienceScale = Roster != null && Roster.Players().Count > 1 ? 1f : SoloPatience;
            _incidentNews.Clear();

            for (int i = IncidentBoard.Open.Count - 1; i >= 0; i--)
                if (!Riding(IncidentBoard.Open[i].PassengerId)) IncidentBoard.Gone(IncidentBoard.Open[i].PassengerId, _incidentNews);

            float hazard = Hazard;
            if (hazard > 0f)
            {
                Shift.FillIncidentCandidates(_incidentCandidates);
                // whoever is in serious trouble has no small one on top
                if (NightIncident != null)
                    for (int i = _incidentCandidates.Count - 1; i >= 0; i--)
                        if (_incidentCandidates[i].Id == NightIncident.PassengerId) _incidentCandidates.RemoveAt(i);
                if (IncidentBoard.Plan(dt, hazard, _incidentCandidates) is Incident started)
                    Notify(string.Format(_loc.T("incident.started"), _loc.T(IncidentNameKey(started.Kind))));
            }

            _doneAttending.Clear();
            foreach (var pair in _attending)
            {
                if (CanAttend(pair.Key, pair.Value)) IncidentBoard.Work(pair.Value, ActionStationOf(pair.Key) ?? StationId.Driver, dt, _incidentNews);   // Driver: nobody's speciality
                else _doneAttending.Add(pair.Key);
            }
            foreach (var p in _doneAttending) _attending.Remove(p);

            IncidentBoard.Step(dt, _incidentNews);
            for (int i = 0; i < _incidentNews.Count; i++) Answer(_incidentNews[i]);

            _incidentLines.Clear();
            var open = IncidentBoard.Open;
            for (int i = 0; i < open.Count; i++)
                _incidentLines.Add(new IncidentLine(IncidentNameKey(open[i].Kind), IncidentActionKey(open[i].Kind),
                    IncidentBoard.SecondsLeft(open[i]), IncidentRules.For(open[i].Kind).Best, open[i].Overdue));

            StepNight(dt);      // DR-0034: the rare serious one has its own state machine
        }

        void Answer(in IncidentNews news)
        {
            if (news.Outcome == IncidentOutcome.Left) return;
            bool settled = news.Outcome == IncidentOutcome.Settled;
            if (settled) { IncidentsSettled++; _lastSettled = news.Kind; }
            Shift.ApplyIncident(news);
            Notify(string.Format(_loc.T(settled ? "incident.settled" : "incident.ignored"), _loc.T(IncidentNameKey(news.Kind))));
            if (news.Fine <= 0) return;
            // host only, once: the news of an ignored incident is raised once
            int fine = (int)Math.Min(Economy.Get(Currency.Cash), news.Fine);
            if (fine <= 0 || !Economy.TrySpend(Currency.Cash, fine, "incident:fine").IsOk) return;
            SaveCompany();
            Notify(string.Format(_loc.T("incident.fined"), _loc.T(IncidentNameKey(news.Kind)), fine));
        }

        IncidentKind _lastSettled;
        readonly Dictionary<int, bool> _told = new Dictionary<int, bool>(), _telling = new Dictionary<int, bool>();     // client: passenger -> urgent
        int _doneHeard = -1;

        // host: what the clients are to show
        void FillNetIncidents(ShiftView v)
        {
            v.IncidentSights.Clear();
            v.IncidentsDone = (byte)IncidentsSettled; v.LastDoneKind = _lastSettled;
            if (IncidentBoard == null) return;
            foreach (var i in IncidentBoard.Open)
                v.IncidentSights.Add(new IncidentSight { Kind = i.Kind, PassengerId = i.PassengerId, SecondsLeft = (byte)Mathf.Clamp(Mathf.CeilToInt(IncidentBoard.SecondsLeft(i)), 0, 255), Urgent = i.Overdue });
        }

        // client: the same lines as the host's, and the same news when something changes
        void ReadNetIncidents(ShiftView v)
        {
            _incidentLines.Clear(); _telling.Clear();
            foreach (var i in v.IncidentSights)
            {
                _incidentLines.Add(new IncidentLine(IncidentNameKey(i.Kind), IncidentActionKey(i.Kind), i.SecondsLeft, IncidentRules.For(i.Kind).Best, i.Urgent));
                bool known = _told.TryGetValue(i.PassengerId, out bool wasUrgent);
                if (!known) Notify(string.Format(_loc.T("incident.started"), _loc.T(IncidentNameKey(i.Kind))));
                else if (i.Urgent && !wasUrgent) Notify(string.Format(_loc.T("incident.ignored"), _loc.T(IncidentNameKey(i.Kind))));
                _telling[i.PassengerId] = i.Urgent;
            }
            _told.Clear(); foreach (var pair in _telling) _told[pair.Key] = pair.Value;
            // a new shift starts counting again from zero, which is not news
            if (_doneHeard >= 0 && v.IncidentsDone != (byte)_doneHeard && v.IncidentsDone != 0)
                Notify(string.Format(_loc.T("incident.settled"), _loc.T(IncidentNameKey(v.LastDoneKind))));
            _doneHeard = v.IncidentsDone;
        }

        bool Riding(int passengerId)
        {
            var agents = Shift.Sim.Agents;
            for (int i = 0; i < agents.Count; i++) if (agents[i].Id == passengerId) return agents[i].State != PassengerState.Alighted;
            return false;
        }

        (bool ok, float x, float z) WherePassenger(int id)
        {
            if (PassengerPlace != null) return PassengerPlace(id);
            var r = Crowd?.Of(id);
            if (r == null || !r.Aboard || r.Leaving || r.Root == null) return (false, 0f, 0f);
            var p = r.Root.localPosition;
            return (true, p.x, p.z);
        }

        // on foot in the cabin, not at the wheel, and close enough
        bool CanAttend(PlayerId player, int passengerId) => Distance(player, passengerId) <= IncidentReach;

        float Distance(PlayerId player, int passengerId)
        {
            if (StationOf(player) == StationId.Driver || Roster == null || !Roster.TryGet(player, out var body) || body.Level != CrewLevel.Cabin) return float.MaxValue;
            var at = WherePassenger(passengerId);
            if (!at.ok) return float.MaxValue;
            float dx = at.x - body.X, dz = at.z - body.Z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>The action button next to somebody in trouble: go on dealing with them while in reach. False: nobody is.</summary>
        bool AttendIncident(PlayerId player)
        {
            // DR-0034: beside the person in serious trouble the same button talks to them
            if (NightIncident != null && NightAct(player, NightAction.Calm).IsOk) return true;
            if (IncidentBoard == null || IncidentBoard.Open.Count == 0) return false;
            int? who = null; float nearest = IncidentReach;
            foreach (var i in IncidentBoard.Open)
            {
                float d = Distance(player, i.PassengerId);
                if (d <= nearest) { nearest = d; who = i.PassengerId; }
            }
            if (who == null) return false;
            _attending[player] = who.Value;
            if (player == Me) Notify(_loc.T("incident.attending"));
            return true;
        }
    }
}
