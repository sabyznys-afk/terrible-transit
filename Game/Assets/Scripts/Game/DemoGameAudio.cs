using TerribleTransit.Audio;
using TerribleTransit.Contracts;
using TerribleTransit.Levels;
using TerribleTransit.Passengers;
using TerribleTransit.Sim;
using TerribleTransit.Stations;
using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>
    /// H02/H04: the action sounds the replicated view cannot tell (see <see cref="ActionCueReader"/> for the ones it can): the driver's
    /// speed, the start of a shift, the level's sky bed, and the passengers' escalations. All of it is candidate audio:
    /// nothing here is heard while the Settings switch is off.
    /// </summary>
    public sealed partial class DemoGame
    {
        bool _startPending; SpeedState _seenSpeed;
        int _skyOf = -1; string _skyName;      // the sky id is built when the sky changes, not every frame

        /// <summary>Every frame, before anything else in Update: the switch reaches the sound layer also at the title and in the depot.</summary>
        void SyncActionAudio()
        {
            if (Audio == null) return;
            Audio.SoundCandidates = SoundCandidates;
            if (Audio.PassengerAt == null) Audio.PassengerAt = id => Crowd != null && Crowd.Of(id) is PassengerCrowd.Rider r && r.Root != null ? r.Root.position : (Vector3?)null;
            SyncMusic();
            TickAtmosphere();
        }

        // H03: Update stops early in the depot, so the music (the garage theme) is ticked from here; on the road TickCandidateAudio runs later in Update.
        void SyncMusic()
        {
            if (_candidateMusic != null)
            {
                bool results = ShowingResults();
                MusicTheme? theme = null;
                if (results) theme = MusicTheme.Results;
                else if (!InDepot && ActiveLevel <= 0 && Lines != null && ShiftRoute < Lines.Count && Lines[ShiftRoute].Road != 0) theme = CandidateAudio.ThemeOfRoute(Lines[ShiftRoute].Id);
                _candidateMusic.ThemeOverride = theme;
                // the host's chaos comes from DemoGame.ComputeChaos; a client has no event plan, only the broken systems and angry riders it is shown
                _candidateMusic.ChaosFloor = Replica && !InDepot && View != null ? MusicScore.Chaos(0, View.Broken, View.Angry, View.Aboard) : 0f;
                _candidateMusic.KeepPlaying = results && Menu != null && Menu.Flow != null && Menu.Flow.Current == TerribleTransit.UI.Screen.Results;
            }
            if (Bus != null && InDepot) TickCandidateAudio(Time.deltaTime);
            Audio.ScoreSounding = MusicCandidates && _candidateMusic != null && _candidateMusic.Sounding;
        }

        bool ShowingResults()
        {
            if (InDepot) return false;
            if (Menu != null && Menu.Flow != null && Menu.Flow.Current == TerribleTransit.UI.Screen.Results) return true;
            // a client is told the judged result (DR-0015); without a level the finished shift is the result
            if (IsNetClient) return View != null && (_netLevel > 0 ? View.StatusReceived && View.LevelNumber > 0 && View.LevelState != (byte)LevelStatus.Running : View.Finished);
            return LevelOver || Run == null && Shift != null && Shift.Finished;
        }

        /// <summary>A client's stars arrive before the host's verdict does: on a level they are not heard until it is there.</summary>
        public static bool StarsAwaitVerdict(bool client, int level, bool statusReceived, LevelStatus state) =>
            client && level > 0 && (!statusReceived || state == LevelStatus.Running);

        /// <summary>The action sound of a level that has just been judged, else null.</summary>
        public static string LevelEndSound(LevelStatus was, LevelStatus now, LevelFailReason reason) =>
            was != LevelStatus.Running || now == LevelStatus.Running ? null
            : now == LevelStatus.Passed ? "sfx.level.pass" : TerribleTransit.Audio.AudioActionIds.LevelFail(reason.ToString());

        void TickActionAudio()
        {
            if (Audio == null || Bus == null) return;
            TickShiftSound();
            var heard = (LevelStatus)(View != null ? View.LevelState : 0);
            bool judged = View != null && View.StatusReceived;
            Audio.ShiftFailed = Replica ? judged && ActiveLevel > 0 && heard == LevelStatus.Failed : Run != null && Run.Status == LevelStatus.Failed;
            Audio.StarsPending = StarsAwaitVerdict(Replica, ActiveLevel, judged, heard);
            // switch off (the default): nothing is worked out, and switching it on later does not replay old moments
            if (!SoundCandidates) { _startPending = false; _seenSpeed = SpeedState.Ok; Audio.SetSky(null); return; }
            int level = ActiveLevel;
            LevelSky? sky = level > 0 ? LevelTable.Get(level).Sky : Run != null ? Run.Rules.Spec.Sky : (LevelSky?)null;
            if (sky.HasValue && (int)sky.Value != _skyOf) { _skyOf = (int)sky.Value; _skyName = AudioActionIds.Sky(sky.Value.ToString()); }
            Audio.SetSky(sky.HasValue ? _skyName : null);
            if (_startPending && (Menu == null || Menu.OnShiftScreen && !Menu.Open)) { _startPending = false; Audio.PlayAction("sfx.level.start"); }

            var presenter = Bus.GetComponent<DriverHudPresenter>();
            var speed = presenter != null && Station == StationId.Driver ? presenter.Model.SpeedState : SpeedState.Ok;
            if (speed != _seenSpeed && speed == SpeedState.Over) Audio.PlayAction("sfx.station.driver.speed_over");
            else if (speed != _seenSpeed && speed == SpeedState.Near && _seenSpeed == SpeedState.Ok) Audio.PlayAction("sfx.station.driver.speed_near");
            _seenSpeed = speed;
        }

        // the manual gearbox's lever: one clunk per real gear change, up or down, only for the local player's own manual box
        DrivingController _shiftCtl; int _shiftSeen;
        void TickShiftSound()
        {
            var c = Bus.Controller; if (c == null) return;
            if (!ReferenceEquals(c, _shiftCtl)) { _shiftCtl = c; _shiftSeen = c.ShiftCount; return; }
            int n = c.ShiftCount; if (n == _shiftSeen) return;
            bool more = n > _shiftSeen; _shiftSeen = n;
            if (!more || !SoundCandidates || !c.IsManual || Station != StationId.Driver) return;
            Audio.PlayAction(c.LastShiftDir > 0 ? "sfx.station.driver.shift_up" : "sfx.station.driver.shift_down");
        }

        void OnEscalatedSound(int id, EscalationAction action)
        {
            var at = Audio != null ? Audio.PassengerAt?.Invoke(id) : null;
            if (action == EscalationAction.Complain) Audio?.PlayAction("sfx.passenger.complain", at);
            else if (action == EscalationAction.BlockDoor) Audio?.PlayAction("sfx.passenger.block_door", at);
            else if (action == EscalationAction.LeaveEarly) Audio?.PlayAction("sfx.passenger.leave_early", at);
            else if (action == EscalationAction.CallSupervisor) Audio?.PlayAction("sfx.passenger.call_supervisor", at);
        }
    }
}
