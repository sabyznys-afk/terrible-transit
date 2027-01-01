using System;
using TerribleTransit.Contracts;
using TerribleTransit.Net;
using TerribleTransit.Recovery;
using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>
    /// A08 wiring: the host of a running shift sends a checkpoint to everybody (<see cref="CheckpointSender"/>); each client keeps
    /// the newest (<see cref="CheckpointMirror"/>). When the host is gone a client can finish the shift alone, or host a new
    /// lobby and finish it there. There is no host migration: the others join the new lobby by hand. The mirror lives in memory,
    /// so closing the game forgets it.
    /// </summary>
    public sealed partial class DemoGame
    {
        readonly CheckpointMirror _mirror = new CheckpointMirror();
        CheckpointSender _sender;
        ShiftCheckpoint _resume;
        bool _hostLost, _resumeAlone;

        /// <summary>The host was lost in the middle of a shift and a checkpoint of it is held.</summary>
        public bool CanResumeShift => _hostLost && _mirror.Latest != null;
        /// <summary>A lost shift starts with the next start of this lobby.</summary>
        public bool ResumePending => _resume != null;

        void WatchNet()
        {
            Net.Created += WatchSession;
            Net.Left += _ => { _resume = null; _resumeAlone = false; _sender = null; _netNight = false; };
        }

        void WatchSession(SessionService session)
        {
            CheckpointLink.Listen(session, _mirror);          // only ever fed on a client
            _sender = new CheckpointSender(session);
            session.HostLost += () => _hostLost = true;
            session.StateChanged += (was, now) =>
            {
                if (session.IsHost) return;
                if (now == SessionState.Lobby || now == SessionState.InShift || now == SessionState.Results) _hostLost = false;      // connected: the host lives
                // the shift ended the ordinary way, or a lobby is (re)entered: nothing of an old one is left to resume. A late joiner
                // passes through the lobby before its first checkpoint, and a rejoin into a running shift does not pass through it
                if (now == SessionState.Results || now == SessionState.Lobby) _mirror.Clear();
            };
        }

        // host, every frame: a checkpoint every few seconds, after each stop, and a last one that says the shift is over
        void TickCheckpoint(float dt)
        {
            var session = Net != null ? Net.Session : null;
            if (_sender == null || session == null || !session.IsHost || session.State != SessionState.InShift
                || Link == null || InDepot || Bus == null || Shift == null
                || _advanceLeg) return;      // between two legs the finished one is already counted and still on the bus
            // a night's stops open again, so a call counts too: the same number of closed stops is not the same night. A serious
            // incident that starts or ends is worth sending at once as well
            _sender.Tick(dt, Shift.DoneCount + (ShiftStars > 0 ? 1000 : 0) + (Shift.Night != null ? 10000 * Shift.Calls : 0) + 1000000 * NightMark, CaptureCheckpoint);
        }

        ShiftCheckpoint CaptureCheckpoint()
        {
            var bus = Bus.Controller.Bus;
            var c = new ShiftCheckpoint
            {
                ShiftId = _shiftId, Finished = ShiftStars > 0, Bus = ShiftBus, Route = ShiftRoute, Level = ActiveLevel, Leg = ActiveLeg,
                ChaosBonus = (float)_bonus.Fraction, RouteDistanceM = BusDistance, X = bus.Position.X, Z = bus.Position.Z, YawDegrees = bus.YawDegrees,
                EarlierStops = _earlierLegs.Stops, EarlierMissed = _earlierLegs.Missed, EarlierDelivered = _earlierLegs.Delivered,
                EarlierLeftAngry = _earlierLegs.LeftAngry, EarlierMistakes = _earlierLegs.Mistakes, EarlierFares = _earlierFares
            };
            if (Run != null)
            {
                c.ElapsedSec = Run.ElapsedSec; c.PriorAngry = Run.PriorAngry; c.PriorMissed = Run.PriorMissed;
                c.LegProgress01 = Mathf.Clamp01(Run.Progress01 * Run.Rules.Legs.Count - Run.Leg);
            }
            c.RouteSeed = OnScenario ? RouteSeed : 0; c.RouteHash = Scenario?.Planned.Hash ?? "";
            Shift.Capture(c);
            KeepNight(c);
            c.Body = BodyDamage.EncodeWire(TerribleTransit.Sim.BusBodyDamage.NoZone);
            c.EarlierStowed = _earlierStowed;
            c.EarlierVips = _earlierVips;
            foreach (var bag in Bags.All) if (bag.Stowed) c.StowedBags.Add(bag.Id);
            return c;
        }

        /// <summary>Take the held checkpoint for the next shift played alone. The caller restarts the shift.</summary>
        public bool ResumeAlone()
        {
            if (!CanResumeShift) return false;
            var checkpoint = _mirror.Latest;
            Net.Leave();
            Prepare(checkpoint);
            _resumeAlone = true;
            return true;
        }

        /// <summary>Host a new lobby; its first shift is the lost one.</summary>
        public bool ResumeAsHost(System.Net.IPAddress address, int port, string name)
        {
            if (!CanResumeShift) return false;
            var checkpoint = _mirror.Latest;
            if (!Net.Host(address, port, name)) return false;
            Prepare(checkpoint);
            if (Depot != null && Depot.Active) Depot.Screen.Say(Text("net.resume_pending"));
            return true;
        }

        void Prepare(ShiftCheckpoint c)
        {
            _resume = c; _netLevel = 0; SelectedContract = null; NightShift = c.Night;
            SelectedLevel = Mathf.Clamp(c.Level, 0, TerribleTransit.Levels.LevelTable.Count);
            if (c.RouteSeed != 0) RouteSeed = c.RouteSeed;
            ApplySelection(c.Bus, c.Route);
        }

        // whether the shift being built now is the resumed one
        bool Resuming => _resume != null && (Net == null || Net.Session == null ? _resumeAlone
            : Net.Session.IsHost && Net.Session.State == SessionState.InShift);

        // the lobby that resumes a shift starts that shift, whatever was picked there since
        bool ResumeShiftParams(ref ShiftStartParams p)
        {
            if (_resume == null) return false;
            SelectedLevel = Mathf.Clamp(_resume.Level, 0, TerribleTransit.Levels.LevelTable.Count);
            p.Stage = _resume.Night ? NightStage : SelectedLevel; p.RouteIndex = _resume.Route;
            p.Bus = DepotCatalog.AllBuses[Mathf.Clamp(_resume.Bus, 0, DepotCatalog.AllBuses.Count - 1)].Wire;
            if (_resume.RouteSeed != 0) p.ShiftSeed = _resume.RouteSeed;
            return true;
        }

        // inside PrepareLevel, before the leg's road is chosen: the clock and the legs already driven
        void ResumeLevel()
        {
            if (!Resuming || Run == null) return;
            var c = _resume;
            Run.Resume(c.Leg, c.ElapsedSec, c.PriorAngry, c.PriorMissed, c.LegProgress01);
            _earlierLegs = new ShiftStats { Stops = c.EarlierStops, Missed = c.EarlierMissed, Delivered = c.EarlierDelivered, LeftAngry = c.EarlierLeftAngry, Mistakes = c.EarlierMistakes };
            _earlierFares = c.EarlierFares;
            // the breakdowns that were due before the checkpoint are not dealt out again
            for (int i = 0; i < _plannedFaults.Count; i++)
                if (_plannedFaults[i].Leg < Run.Leg || _plannedFaults[i].Leg == Run.Leg && _plannedFaults[i].At01 <= c.LegProgress01) _faultsDone.Add(i);
        }

        // at the end of SpawnBus: the world is new, now put the shift back into it
        void ApplyResume()
        {
            if (!Resuming) return;
            var c = _resume; _resume = null; _resumeAlone = false;
            _mirror.Clear(); _hostLost = false;
            // the stops of a generated line only fit the very route they were served on
            if ((Scenario?.Planned.Hash ?? "") != c.RouteHash || !Shift.Restore(c)) { Announce("hud.resume_failed"); return; }
            ResumeBody(c.Body);
            _shiftId = c.ShiftId;                             // the reward is booked once, under the shift's own id
            RestoreNight(c);
            _earlierVips = c.EarlierVips; _earlierStowed = c.EarlierStowed; Bags.Restow(c.StowedBags);
            TrackVips(c.EarlierVips);                         // a former client never counted the legs already driven
            _bonus.Add("resume", c.ChaosBonus);
            if (_sender != null) _sender.Sequence = c.Sequence;
            Bus.Controller.Bus.ResumeAt(c.RouteDistanceM, c.X, c.Z, c.YawDegrees);
            _progress = c.RouteDistanceM;
            Events.SkipTo(c.RouteDistanceM); Wear.SkipTo(c.RouteDistanceM);
            _serviceShift = null;                             // a line's service starts again from where the bus now is
            Bus.SyncPose(); SnapBusVisuals();
            FillView(); PlaceCamera(true);
            Announce("hud.resumed"); _noticeFor = RecoveryNoticeSeconds;
            Menu?.Reshape();
        }
    }
}
