using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using TerribleTransit.Contracts;
using TerribleTransit.Crew;
using TerribleTransit.Events;
using TerribleTransit.Levels;
using TerribleTransit.Passengers;
using TerribleTransit.Recovery;
using TerribleTransit.Sim;
using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>
    /// DR-0034: director events and the serious night incident in a network shift, and the incident on screen. The host runs both and
    /// sends the whole state (host tag 10); a client draws what it is told and asks for an answer through the host. Money and
    /// reputation are booked once, on the host.
    /// </summary>
    public sealed partial class DemoGame
    {
        const float SafeStopReachM = 25f, DoorHurtWear = 20f;
        const int KeptAboard = int.MaxValue / 2;

        NightPlanner _nightPlanner;
        NightIncident _night;
        byte _nightSerial;
        int _nightDestination;
        readonly List<NightReport> _nightReports = new List<NightReport>();
        readonly List<int> _aboardIds = new List<int>();
        readonly NightWire _nightOut = new NightWire(), _nightIn = new NightWire();
        readonly List<EventDone> _eventsDone = new List<EventDone>();
        readonly List<EventSight> _eventsShown = new List<EventSight>();
        readonly Dictionary<int, RunningEvent> _netEvents = new Dictionary<int, RunningEvent>();
        readonly List<int> _netGone = new List<int>();
        Dictionary<int, EventSpec> _specsByNumber;

        NightSight? _nightShown;
        int _reportsShown, _nightChoice;
        bool _nightHistory;
        readonly List<NightAction> _myActions = new List<NightAction>();
        IncidentHud _incidentHud;
        NightResponder _police, _ambulance;

        /// <summary>The incident card as it reads now; empty when it is not shown.</summary>
        public string IncidentCard => _incidentHud != null ? _incidentHud.Shown : "";

        /// <summary>Host: the serious incident that is going on, or null.</summary>
        public NightIncident NightIncident => _night != null && !_night.Over ? _night : null;
        /// <summary>What this screen shows of it, host and client alike.</summary>
        public NightSight? NightShown => _nightShown;
        /// <summary>Serious incidents of this shift that are over, for the report.</summary>
        public IReadOnlyList<NightReport> NightReports => Replica ? (IReadOnlyList<NightReport>)_nightIn.Reports : _nightReports;
        /// <summary>Director events running now, and the last ones that ended: the same list on the host and on a client.</summary>
        public IReadOnlyList<EventSight> EventsShown { get { FillEventsShown(); return _eventsShown; } }
        public IReadOnlyList<EventDone> EventsDone => _eventsDone;

        public bool IsNight => Shift?.Night != null || (Run != null ? Run.Rules.Spec.Sky == LevelSky.Night : Weather != null && Weather.Look.Night > 0.5f);

        /// <summary>How many crew the director plans for and whether somebody is alone with everything.</summary>
        public int CrewSize()
        {
            int n = Roster != null ? Roster.PlayerCount : 1;          // asked every physics step
            if (Link != null && Net?.Session != null)
            {
                int connected = 0;
                foreach (var p in Net.Session.Players) if (p.Connected) connected++;
                n = Math.Max(n, connected);
            }
            return Math.Max(1, n);
        }

        // a new bus: called with the other shift systems
        void NewNight()
        {
            _nightPlanner = null; _night = null; _nightShown = null; _nightChoice = 0; _reportsShown = 0; _nightHistory = true;
            _eventsDone.Clear(); _nightIn.Clear();
            // a client's effects go with the events they were for: the next shift counts its events from the same numbers
            foreach (var e in _netEvents.Values) { EndTell(e); EndPhaseEffects(e); }
            _netEvents.Clear();
            if (!_legChange) { _nightReports.Clear(); ShiftHud.Report = ""; }
            else _reportsShown = _nightReports.Count;
            _police?.Remove(); _ambulance?.Remove(); _police = _ambulance = null;
        }

        // ------------------------------------------------------------ host

        void StepNight(float dt)
        {
            if (Replica || Shift == null) return;
            if (_night == null)
            {
                if (!Shift.Finished && DirectorEvents && Hazard > 0f)
                {
                    _nightPlanner ??= new NightPlanner(unchecked((int)ShiftSeed), IsNight);
                    Aboard(_aboardIds);
                    var due = _nightPlanner.Step(dt, _aboardIds);
                    if (due != null) Begin(due);
                }
            }
            else if (!_night.Over)
            {
                if (Shift.Finished || !Riding(_night.PassengerId)) _night.Close();
                else _night.Step(dt, NightNow());
                if (_night.Over) ConcludeNight();
            }
            PresentNight(HostSight(), _nightReports);
        }

        NightSight? HostSight() => _night != null && !_night.Over ? NightSight.Of(_night, _nightSerial) : (NightSight?)null;

        /// <summary>Host: start one now (tests; the planner decides in a played game). False: not aboard, or one is already going on.</summary>
        public bool StartNightIncident(NightKind kind, NightScenario scenario, int passengerId)
        {
            if (Replica || Shift == null || NightIncident != null || !Riding(passengerId)) return false;
            Begin(new NightIncident(kind, scenario, passengerId));
            PresentNight(HostSight(), _nightReports);
            return true;
        }

        void Begin(NightIncident incident)
        {
            _night = incident; _nightSerial++;
            // they stay aboard until it is dealt with
            foreach (var a in Shift.Sim.Agents)
                if (a.Id == incident.PassengerId) { _nightDestination = a.Destination; a.Destination = KeptAboard; }
        }

        // ------------------------------------------------------------ the checkpoint

        // changes when an incident starts or ends
        int NightMark => _night == null ? 0 : _nightSerial * 2 + (_night.Over ? 1 : 0);

        // host: what went on goes into the checkpoint, and the passenger kept aboard for it is saved with the stop they meant to go to
        void KeepNight(ShiftCheckpoint c)
        {
            c.Trouble = Array.Empty<byte>();
            if (_night == null) return;
            if (!_night.Over)
                for (int i = 0; i < c.Passengers.Count; i++)
                {
                    var p = c.Passengers[i];
                    if (p.Id != _night.PassengerId) continue;
                    p.Bound = _nightDestination + 1; c.Passengers[i] = p;
                }
            var saved = _night.Save();
            var stream = new MemoryStream();
            using (var w = new BinaryWriter(stream))
            {
                w.Write(_nightSerial); w.Write((byte)saved.Length); w.Write(saved);
                int reports = Math.Min(_nightReports.Count, NightWire.MaxReports);
                w.Write((byte)reports);
                for (int i = _nightReports.Count - reports; i < _nightReports.Count; i++)
                {
                    var r = _nightReports[i];
                    w.Write((byte)r.Kind); w.Write((byte)r.Scenario); w.Write((byte)r.Ending); w.Write((byte)r.Outcome); w.Write(r.Money); w.Write(r.Reputation);
                }
            }
            c.Trouble = stream.ToArray();
        }

        // whoever finishes the shift takes it on where it was; one that had ended is not dealt out a second time
        void RestoreNight(ShiftCheckpoint c)
        {
            if (c.Trouble == null || c.Trouble.Length == 0) return;
            var reports = new List<NightReport>();
            byte serial; NightIncident incident;
            try
            {
                using (var r = new BinaryReader(new MemoryStream(c.Trouble)))
                {
                    serial = r.ReadByte();
                    if (!NightIncident.TryLoad(r.ReadBytes(r.ReadByte()), out incident)) return;
                    for (int i = r.ReadByte(); i > 0; i--)
                        reports.Add(new NightReport
                        {
                            Kind = (NightKind)r.ReadByte(), Scenario = (NightScenario)r.ReadByte(), Ending = (NightEnding)r.ReadByte(),
                            Outcome = (NightOutcome)r.ReadByte(), Money = r.ReadUInt16(), Reputation = r.ReadSByte()
                        });
                }
            }
            catch (IOException) { return; }
            _night = incident; _nightSerial = serial;
            _nightReports.Clear(); _nightReports.AddRange(reports); _reportsShown = reports.Count; ShiftHud.Report = ReportText(_nightReports);
            if (_night.Over) return;
            foreach (var a in Shift.Sim.Agents)
                if (a.Id == _night.PassengerId) { _nightDestination = a.Destination; a.Destination = KeptAboard; }
        }

        void Aboard(List<int> ids)
        {
            ids.Clear();
            foreach (var a in Shift.Sim.Agents)
            {
                if (a.State == PassengerState.Alighted || a.State == PassengerState.Boarding) continue;
                if (HasTrouble(a.Id)) continue;
                ids.Add(a.Id);
            }
        }

        bool HasTrouble(int passengerId)
        {
            if (IncidentBoard == null) return false;
            var open = IncidentBoard.Open;
            for (int i = 0; i < open.Count; i++) if (open[i].PassengerId == passengerId) return true;
            return false;
        }

        NightContext NightNow()
        {
            var acc = Bus.Controller.Bus.LocalAcceleration;
            bool stopped = Mathf.Abs(_speed) < 0.5f, atStop = stopped && Shift.DockedStop >= 0;
            for (int i = 0; stopped && !atStop && i < Shift.StopCount; i++) atStop = Mathf.Abs(BusDistance - Shift.StopDistance(i)) <= SafeStopReachM;
            return new NightContext { Stopped = stopped, AtStop = atStop, Jolt = Mathf.Sqrt(acc.X * acc.X + acc.Z * acc.Z) };
        }

        /// <summary>Host: a crew member answers. Role and place decide whether it is theirs to give.</summary>
        public Result NightAct(PlayerId player, NightAction action)
        {
            if (Replica || NightIncident == null) return Result.Fail(ErrorCode.InvalidState, "no incident");
            if (!NightIncident.MayDo(action, ActorFor(player, _night.PassengerId))) return Result.Fail(ErrorCode.Denied, "role");
            if (!_night.Do(action, NightNow())) return Result.Fail(ErrorCode.Denied, "not now");
            PresentNight(HostSight(), _nightReports);
            return Result.Ok;
        }

        /// <summary>Host: a client's answer, for the incident they saw.</summary>
        public void NightActFor(PlayerId player, byte serial, byte action)
        {
            if (serial == _nightSerial && action <= (byte)NightAction.Pay) NightAct(player, (NightAction)action);
        }

        void ConcludeNight()
        {
            var i = _night;
            foreach (var a in Shift.Sim.Agents)
                if (a.Id == i.PassengerId && a.Destination == KeptAboard) a.Destination = _nightDestination;
            int money = 0, reputation = i.ReputationChange;
            if ((i.Outcome & NightOutcome.MoneyLost) != 0)
            {
                money = (int)Math.Min(Economy.Get(Currency.Cash), NightIncident.RobberyCash);
                if (money <= 0 || !Economy.TrySpend(Currency.Cash, money, "incident:robbery").IsOk) money = 0;
            }
            if (reputation > 0) Economy.Award("rep:night:" + _shiftId + ":" + _nightSerial, Currency.Reputation, reputation);
            else if (reputation < 0)
            {
                // a bad night costs standing, never a rank already reached
                int loss = (int)Math.Max(0, Math.Min(-reputation, Economy.Get(Currency.Reputation) - Meta.Ranks.ReputationNeeded(Economy.Rank)));
                if (loss > 0 && !Economy.TrySpend(Currency.Reputation, loss, "incident:reputation").IsOk) loss = 0;
                reputation = -loss;
            }
            bool hurt = (i.Outcome & NightOutcome.PassengerHurt) != 0;
            if (hurt) Shift.IncidentsIgnored++;          // counts as a mistake of the shift
            float mood = hurt ? -0.15f : (i.Outcome & NightOutcome.Resolved) != 0 ? 0.05f : -0.05f;
            foreach (var a in Shift.Sim.Agents) Shift.Sim.AdjustMood(a.Id, mood);
            if ((i.Outcome & NightOutcome.VehicleDamaged) != 0 && BreakdownsOn) Shift.Damage.Strain(BusSystem.Door, DoorHurtWear);
            _nightReports.Add(new NightReport
            {
                Kind = i.Kind, Scenario = i.Scenario, Ending = i.Ending, Outcome = i.Outcome, Money = (ushort)money, Reputation = (sbyte)reputation
            });
            if (money > 0 || reputation != 0) SaveCompany();
        }

        /// <summary>Host: what clients are told (tag 10).</summary>
        public byte[] EncodeNight()
        {
            _nightOut.Clear();
            FillEventsShown();
            _nightOut.Events.AddRange(_eventsShown);
            _nightOut.Done.AddRange(_eventsDone);
            if (HostSight() is NightSight sight) { _nightOut.HasNight = true; _nightOut.Night = sight; }
            for (int i = Math.Max(0, _nightReports.Count - NightWire.MaxReports); i < _nightReports.Count; i++) _nightOut.Reports.Add(_nightReports[i]);
            return _nightOut.Encode();
        }

        void NoteEventDone(RunningEvent e)
        {
            _eventsDone.Add(new EventDone { Instance = e.InstanceId, Number = (byte)e.Spec.Number, Result = e.Result });
            if (_eventsDone.Count > NightWire.MaxDone) _eventsDone.RemoveAt(0);
        }

        void FillEventsShown()
        {
            _eventsShown.Clear();
            if (Replica) { _eventsShown.AddRange(_nightIn.Events); return; }
            if (Runner == null) return;
            foreach (var e in Runner.Running)
            {
                if (_eventsShown.Count >= NightWire.MaxEvents) break;
                _eventsShown.Add(new EventSight
                {
                    Number = (byte)e.Spec.Number, Instance = e.InstanceId, Active = e.Phase == EventPhase.Active,
                    SecondsLeft = (ushort)Mathf.Clamp(Mathf.CeilToInt(e.SecondsLeft), 0, ushort.MaxValue)
                });
            }
        }

        // ------------------------------------------------------------ client

        /// <summary>Client: the host's state of events and incidents has arrived.</summary>
        public void OnNetNight(byte[] body)
        {
            if (!Replica || !_nightIn.Decode(body)) return;
            if (_specsByNumber == null)
            {
                _specsByNumber = new Dictionary<int, EventSpec>();
                foreach (var s in EventCatalog.All()) _specsByNumber[s.Number] = s;
            }
            foreach (var sight in _nightIn.Events)
            {
                if (!_netEvents.TryGetValue(sight.Instance, out var e))
                {
                    if (!_specsByNumber.TryGetValue(sight.Number, out var spec)) continue;
                    _netEvents[sight.Instance] = e = new RunningEvent { InstanceId = sight.Instance, Spec = spec, Phase = EventPhase.Tell, Window = sight.SecondsLeft };
                    Tell(spec.TellKey, GameSound.RoadWarn, TerribleTransit.Audio.AudioActionIds.EventTell(spec.Id));
                    SpawnTell(e);
                }
                e.Age = 0f; e.Window = sight.SecondsLeft;
                if (sight.Active && e.Phase == EventPhase.Tell)
                {
                    e.Phase = EventPhase.Active;
                    SpawnActive(e); Audio?.PlayAction(TerribleTransit.Audio.AudioActionIds.EventActive(e.Spec.Id));
                }
            }
            foreach (var done in _nightIn.Done)
            {
                // only what this screen saw running: a late joiner is not told old news
                if (!_netEvents.TryGetValue(done.Instance, out var e)) continue;
                _netEvents.Remove(done.Instance);
                e.Result = done.Result; e.Phase = EventPhase.Ended;
                _eventsDone.Add(done);
                if (_eventsDone.Count > NightWire.MaxDone) _eventsDone.RemoveAt(0);
                EndTell(e); EndPhaseEffects(e);
                if (e.Result != EventResult.Resolved && e.Result != EventResult.Failed) continue;
                bool won = e.Result == EventResult.Resolved;
                Notify(string.Format(_loc.T(won ? EventSpec.ResolvedKey : EventSpec.FailedKey), _loc.T(e.Spec.NameKey)));
                Audio.Play(won ? GameSound.StopChime : GameSound.Bump, TerribleTransit.Audio.AudioActionIds.EventResult(won));
            }
            _netGone.Clear();
            foreach (var pair in _netEvents) if (!_nightIn.Events.Exists(s => s.Instance == pair.Key)) _netGone.Add(pair.Key);
            foreach (var id in _netGone) { EndTell(_netEvents[id]); EndPhaseEffects(_netEvents[id]); _netEvents.Remove(id); }

            // what had already ended when this screen first heard is history, not news
            if (_nightHistory) { _nightHistory = false; _reportsShown = _nightIn.Reports.Count; ShiftHud.Report = ReportText(_nightIn.Reports); }
            PresentNight(_nightIn.HasNight ? _nightIn.Night : (NightSight?)null, _nightIn.Reports);
        }

        void WriteNetEventLines()
        {
            foreach (var e in _netEvents.Values)
                ShiftHud.EventLines.Add(string.Format(_loc.T("evt.hud.running"), _loc.T(e.Spec.NameKey), Mathf.CeilToInt(e.SecondsLeft), _loc.T(e.Spec.TellKey)));
        }

        // ------------------------------------------------------------ both screens

        // the news is the difference from what was shown last
        void PresentNight(NightSight? now, IReadOnlyList<NightReport> reports)
        {
            var was = _nightShown; _nightShown = now;
            if (now is NightSight n)
            {
                bool fresh = !(was is NightSight w0) || w0.Serial != n.Serial;
                if (fresh) { _nightChoice = 0; Warn(string.Format(_loc.T("night.started"), _loc.T(NightNameKey(n.Kind))), GameSound.RoadWarn); }
                else
                {
                    var gained = n.Flags & ~((NightSight)was).Flags;
                    if ((gained & NightFlags.Dispatched) != 0) Warn(_loc.T(AdviceKey(n)));
                    if ((gained & NightFlags.Police) != 0) Warn(_loc.T("night.told.police"));
                    if ((gained & NightFlags.Ambulance) != 0) Warn(_loc.T("night.told.ambulance"));
                    if ((gained & NightFlags.Secured) != 0) Warn(_loc.T(n.Kind == NightKind.Robbery && (n.Flags & NightFlags.Paid) == 0 ? "night.told.secured_robbery" : "night.told.secured"));
                    if ((gained & NightFlags.Paid) != 0) Warn(_loc.T("night.told.paid"));
                    if ((gained & NightFlags.Fallen) != 0) { Warn(_loc.T("night.see.fallen"), GameSound.Bump); FallOver(n.PassengerId); }
                }
            }
            if (reports.Count != _reportsShown)
            {
                for (int i = Math.Max(0, _reportsShown); i < reports.Count; i++)
                {
                    var r = reports[i];
                    Warn(string.Format(_loc.T("night.report.line"), _loc.T(NightNameKey(r.Kind)), _loc.T(EndingKey(r.Ending))),
                        (r.Outcome & NightOutcome.Resolved) != 0 ? GameSound.StopChime : GameSound.Bump);
                    if (r.Ending == NightEnding.Harm && was is NightSight hit) FallOver(hit.PassengerId);
                    if (r.Ending == NightEnding.Police) Arrive(ref _police, false);
                    if (r.Ending == NightEnding.Ambulance) Arrive(ref _ambulance, true);
                }
                _reportsShown = reports.Count;
                ShiftHud.Report = ReportText(reports);
            }
            // the services are seen coming
            if (now is NightSight s)
            {
                if (s.PoliceLeft <= NightResponder.ApproachSeconds) Arrive(ref _police, false);
                if (s.AmbulanceLeft <= NightResponder.ApproachSeconds) Arrive(ref _ambulance, true);
            }
        }

        void Warn(string line, GameSound? sound = null)
        {
            Notify(line);
            if (sound.HasValue) Audio?.Play(sound.Value);
        }

        void FallOver(int passengerId) => Crowd?.Knock(passengerId, new Vector3(0.8f, 0f, 0.4f));

        void Arrive(ref NightResponder responder, bool ambulance)
        {
            if (BusVisual == null) return;
            if (responder == null) responder = NightResponder.Create(ambulance, BusVisual, ambulance ? -18f : -11f);
            responder.Stay();
        }

        // every frame: the police car and the ambulance drive up and flash
        void TickNightScene(float dt) { _police?.Tick(dt); _ambulance?.Tick(dt); }

        void HideNight() => _incidentHud?.Render("", "", -1f);

        // with the rest of the HUD text, ten times a second
        void UpdateNight()
        {
            // a level can be judged with somebody still in trouble
            if (!Replica && LevelOver && NightIncident != null) { _night.Close(); ConcludeNight(); PresentNight(null, _nightReports); }
            if (_incidentHud == null)
            {
                if (Incidents.Count == 0 && _nightShown == null) return;
                _incidentHud = IncidentHud.Create(transform);
            }
            _incidentHud.Render(_loc.T("night.panel"), IncidentText(out float level), level);
        }

        NightActor ActorFor(PlayerId player, int passengerId)
        {
            var station = player == Me ? Station : StationOf(player);
            bool driver = station == StationId.Driver;
            var who = new NightActor { Driver = driver, Radio = driver || station == StationId.Navigator || station == StationId.Supervisor || (Replica ? View.Crew.Count <= 1 : CrewSize() == 1) };
            if (driver) return who;
            float x, z; CrewLevel level;
            if (Replica)
            {
                if (!View.TryCrew(player.Value, out var sight)) return who;
                x = sight.X; z = sight.Z; level = sight.Level;
            }
            else
            {
                if (Roster == null || !Roster.TryGet(player, out var body)) return who;
                x = body.X; z = body.Z; level = body.Level;
            }
            if (level != CrewLevel.Cabin) return who;
            who.OnFoot = true;
            var at = WherePassenger(passengerId);
            if (at.ok) who.Near = (at.x - x) * (at.x - x) + (at.z - z) * (at.z - z) <= IncidentReach * IncidentReach;
            return who;
        }

        /// <summary>The answers open to the local player now, in the order the panel lists them.</summary>
        public IReadOnlyList<NightAction> MyNightActions()
        {
            _myActions.Clear();
            if (!(_nightShown is NightSight n)) return _myActions;
            var actor = ActorFor(Me, n.PassengerId);
            bool stopped = Mathf.Abs(Replica ? View.SpeedKph / 3.6f : _speed) < 0.5f;
            for (var a = NightAction.Calm; a <= NightAction.Pay; a++)
                if (NightIncident.Offered(n.Kind, n.Flags, n.Talking, n.Guarded, stopped, a) && NightIncident.MayDo(a, actor)) _myActions.Add(a);
            return _myActions;
        }

        /// <summary>The answer the "do it" key would give, or null.</summary>
        public NightAction? ChosenNightAction
        {
            get { var mine = MyNightActions(); return mine.Count == 0 ? (NightAction?)null : mine[_nightChoice % mine.Count]; }
        }

        public void ChooseNextNightAction() { var mine = MyNightActions(); _nightChoice = mine.Count == 0 ? 0 : (_nightChoice + 1) % mine.Count; }

        public void DoChosenNightAction()
        {
            if (!(ChosenNightAction is NightAction action) || !(_nightShown is NightSight n)) return;
            if (Replica) Link.SendNightAction(n.Serial, (byte)action);
            else NightAct(Me, action);
        }

        /// <summary>Every pad button is taken, so the D-pad answers an incident where it has no other job: away from the wheel and the doors.</summary>
        bool PadAnswers => _nightShown != null && Station != StationId.Driver && Station != StationId.DoorOperator && MyNightActions().Count > 0;

        void TickNightKeys(KeyBindings keys, bool pad)
        {
            if (_nightShown == null) return;
            if (keys.Down(KeyBindings.IncidentNext) || pad && GameKeys.Down(GameKeys.PadUp)) ChooseNextNightAction();
            if (keys.Down(KeyBindings.IncidentDo) || pad && GameKeys.Down(GameKeys.PadDown)) DoChosenNightAction();
        }

        readonly StringBuilder _incidentText = new StringBuilder();

        // level: how bad the serious incident is, or -1 when there is none
        string IncidentText(out float level)
        {
            level = -1f;
            var sb = _incidentText; sb.Length = 0;
            if (_nightShown is NightSight n)
            {
                level = n.Level / 255f;
                sb.Append("<b>").Append(_loc.T(NightNameKey(n.Kind))).Append("</b>\n").Append(_loc.T(SituationKey(n)));
                if (n.Talking) sb.Append('\n').Append(_loc.T("night.talking"));
                if (n.PoliceLeft != NightSight.NotComing) sb.Append('\n').Append(n.PoliceLeft == 0 ? _loc.T("night.police_waiting") : string.Format(_loc.T("night.police_eta"), n.PoliceLeft));
                if (n.AmbulanceLeft != NightSight.NotComing) sb.Append('\n').Append(n.AmbulanceLeft == 0 ? _loc.T("night.ambulance_waiting") : string.Format(_loc.T("night.ambulance_eta"), n.AmbulanceLeft));
                var mine = MyNightActions();
                var chosen = ChosenNightAction;
                bool stopped = Mathf.Abs(Replica ? View.SpeedKph / 3.6f : _speed) < 0.5f;
                for (var a = NightAction.Calm; a <= NightAction.Pay; a++)
                {
                    bool offered = NightIncident.Offered(n.Kind, n.Flags, n.Talking, n.Guarded, stopped, a);
                    if (!offered) continue;
                    if (_myActions.Contains(a)) sb.Append('\n').Append(a == chosen ? "<color=#ffd166>> " : "<color=#f4efe6>  ").Append(_loc.T(ActionKey(a))).Append("</color>");
                    else sb.Append("\n<color=#8b93a0>  ").Append(_loc.T(ActionKey(a))).Append(" (").Append(_loc.T(WhoKey(a))).Append(")</color>");
                }
                sb.Append('\n').Append(KeyText.Expand(_loc.T("night.keys")));
                // the pad's two, in the same order; their names are the same in every language
                if (PadAnswers) sb.Append(" (D-pad Up, D-pad Down)");
            }
            var lines = Incidents;
            for (int i = 0; i < lines.Count; i++)
            {
                if (sb.Length > 0) sb.Append('\n');
                sb.Append(lines[i].Urgent ? "<color=#ff6b5e>" : "<color=#f4efe6>")
                    .Append(string.Format(_loc.T("night.minor"), _loc.T(lines[i].NameKey), _loc.T(lines[i].ActionKey), Mathf.CeilToInt(lines[i].SecondsLeft))).Append("</color>");
            }
            if (lines.Count > 0) sb.Append('\n').Append(KeyText.Expand(_loc.T("night.minor_keys")));
            return sb.ToString();
        }

        string ReportText(IReadOnlyList<NightReport> reports)
        {
            if (reports.Count == 0) return "";
            var sb = new StringBuilder(_loc.T("night.report.title"));
            var tags = new List<string>();
            foreach (var r in reports)
            {
                sb.Append('\n').Append(string.Format(_loc.T("night.report.line"), _loc.T(NightNameKey(r.Kind)), _loc.T(EndingKey(r.Ending))));
                tags.Clear();
                if ((r.Outcome & NightOutcome.PassengerHurt) != 0) tags.Add(_loc.T("night.out.hurt"));
                if ((r.Outcome & NightOutcome.VehicleDamaged) != 0) tags.Add(_loc.T("night.out.damaged"));
                if ((r.Outcome & NightOutcome.PoliceCalled) != 0) tags.Add(_loc.T("night.out.police"));
                if ((r.Outcome & NightOutcome.AmbulanceCalled) != 0) tags.Add(_loc.T("night.out.ambulance"));
                if ((r.Outcome & NightOutcome.Delayed) != 0) tags.Add(_loc.T("night.out.delayed"));
                if (r.Money > 0) tags.Add(string.Format(_loc.T("night.out.money"), r.Money));
                if (r.Reputation != 0) tags.Add(string.Format(_loc.T("night.out.reputation"), r.Reputation.ToString("+0;-0")));
                if (tags.Count > 0) sb.Append('\n').Append(string.Join(", ", tags));
            }
            return sb.ToString();
        }

        public static string NightNameKey(NightKind kind)
        {
            switch (kind)
            {
                case NightKind.Aggressive: return "night.name.aggressive";
                case NightKind.Intoxicated: return "night.name.intoxicated";
                case NightKind.Robbery: return "night.name.robbery";
                default: return "night.name.medical";
            }
        }

        static string SituationKey(in NightSight n)
        {
            if ((n.Flags & NightFlags.Fallen) != 0) return "night.see.fallen";
            switch (n.Kind)
            {
                case NightKind.Aggressive: return n.Level < 128 ? "night.see.shouting" : n.Level < 191 ? "night.see.threatening" : "night.see.boiling";
                case NightKind.Robbery: return (n.Flags & NightFlags.Paid) != 0 ? "night.see.paid" : n.Level < 178 ? "night.see.robbery" : "night.see.robbery_hot";
                case NightKind.Medical: return n.Level < 153 ? "night.see.medical" : "night.see.medical_bad";
                default:
                    return n.Scenario == NightScenario.Confused ? "night.see.confused" : n.Scenario == NightScenario.Unsteady ? "night.see.unsteady"
                        : n.Scenario == NightScenario.Refusing ? "night.see.refusing" : n.Level < 153 ? "night.see.unwell" : "night.see.medical_bad";
            }
        }

        static string AdviceKey(in NightSight n)
        {
            if ((n.Flags & NightFlags.Fallen) != 0) return "night.advice.medical";
            switch (n.Kind)
            {
                case NightKind.Aggressive: return "night.advice.aggressive";
                case NightKind.Robbery: return "night.advice.robbery";
                case NightKind.Medical: return "night.advice.medical";
                default:
                    return n.Scenario == NightScenario.Confused ? "night.advice.confused" : n.Scenario == NightScenario.Unsteady ? "night.advice.unsteady"
                        : n.Scenario == NightScenario.Refusing ? "night.advice.refusing" : "night.advice.unwell";
            }
        }

        public static string ActionKey(NightAction action)
        {
            switch (action)
            {
                case NightAction.Calm: return "night.act.calm";
                case NightAction.Dispatch: return "night.act.dispatch";
                case NightAction.Police: return "night.act.police";
                case NightAction.Ambulance: return "night.act.ambulance";
                case NightAction.Secure: return "night.act.secure";
                case NightAction.Protect: return "night.act.protect";
                default: return "night.act.pay";
            }
        }

        static string WhoKey(NightAction action)
        {
            switch (action)
            {
                case NightAction.Calm:
                case NightAction.Pay: return "night.who.near";
                case NightAction.Secure: return "night.who.driver";
                case NightAction.Protect: return "night.who.foot";
                default: return "night.who.radio";
            }
        }

        public static string EndingKey(NightEnding ending)
        {
            switch (ending)
            {
                case NightEnding.Calmed: return "night.end.calmed";
                case NightEnding.Police: return "night.end.police";
                case NightEnding.Ambulance: return "night.end.ambulance";
                case NightEnding.Paid: return "night.end.paid";
                case NightEnding.Harm: return "night.end.harm";
                case NightEnding.Unanswered: return "night.end.unanswered";
                default: return "night.end.unfinished";
            }
        }
    }
}
