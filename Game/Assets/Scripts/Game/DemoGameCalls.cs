using System.Text;
using TerribleTransit.Contracts;
using TerribleTransit.Events;
using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>
    /// The shift's decisions with the prompt that asks them (GameDecisions.cs has the glue). Nothing about them goes over the
    /// wire, so they are asked offline and by a host who is still alone: with a second player connected there are none, and a
    /// network client never sees a prompt. Keys: the incident keys (next option / do it), while no night incident is showing.
    /// </summary>
    public sealed partial class DemoGame
    {
        /// <summary>How long the outcome of a decision stays on the card, real seconds.</summary>
        public const float CallResultSeconds = 6f;

        /// <summary>A played game has decisions; automated runs ask for them.</summary>
        public bool DecisionsOn { get; set; }
        /// <summary>The option the prompt has highlighted.</summary>
        public int CallChoice { get; private set; }

        string _callResult = "";
        float _callResultUntil;
        // what the events came to over the whole shift, its level legs together: each leg's bus has its own ShiftHappenings
        int _eventMoney, _eventReputation, _eventSafety, _ignoredCalls;

        /// <summary>The decision waiting for an answer or being carried out, else null.</summary>
        public RunningDecision OpenCall => Happenings != null && !Replica && Happenings.Runner.Running.Count > 0 ? Happenings.Runner.Running[0] : null;

        bool CallsAllowed
        {
            get
            {
                if (!DecisionsOn || Replica) return false;
                if (Link == null || Net?.Session == null) return true;
                foreach (var p in Net.Session.Players) if (p.Connected && !p.IsHost) return false;
                return true;
            }
        }

        // NewShiftSystems, after Runner: a new shift, a new set of decisions
        void StartCalls()
        {
            Happenings = null; _callResult = ""; CallChoice = 0;
            if (!_legChange) _eventMoney = _eventReputation = _eventSafety = _ignoredCalls = 0;
            if (!DecisionsOn) return;
            NewHappenings();
            if (FixedLine != null && FixedLine.Night) { var c = Happenings.Context; c.Time = DayPart.Night; Happenings.Context = c; }
            Happenings.Ledger.Recorded += line => { _eventMoney += line.Money; _eventReputation += line.Reputation; _eventSafety += line.Safety; };
            Happenings.Runner.Offered += OnCallOffered;
            Happenings.Runner.Ended += OnCallEnded;
            if (_overlay == null) _overlay = TransitOverlay.Create(this);
        }

        // a serious night incident has the keys: no decision is offered and an open one waits with its time; work already chosen goes on
        bool CallWaits => _nightShown != null && (OpenCall == null || OpenCall.Phase == DecisionPhase.Offered);

        // TickDirector, after the station runner
        void TickCalls(float dt)
        {
            if (CallsAllowed) { if (!CallWaits && !JobsOwnKeys) TickHappenings(dt); }      // an open job panel has the keys too: a question waits for it
            else Happenings?.End();              // somebody joined: what was open is dropped without consequences
        }

        void OnCallOffered(RunningDecision call) { CallChoice = 0; _callResult = ""; Audio.Play(GameSound.RoadWarn); }

        void OnCallEnded(RunningDecision call)
        {
            if (call.Result == DecisionResult.Aborted) return;
            if (call.Result == DecisionResult.Ignored) _ignoredCalls++;
            string outcome = _loc.T("decision.result." + call.Result.ToString().ToLowerInvariant());
            _callResult = _loc.T(call.Spec.TitleKey)
                + (call.Option >= 0 ? "\n" + _loc.T(call.Spec.OptionKey(call.Option)) : "") + "\n" + outcome;
            _callResultUntil = Time.unscaledTime + CallResultSeconds;
            Audio.Play(call.Result == DecisionResult.Done ? GameSound.StopChime : GameSound.Bump);
        }

        /// <summary>Somebody else's seat decides, and somebody sits in it.</summary>
        bool CallIsOthers(RunningDecision call) => Station != call.Spec.Decider && !OperatorOf(call.Spec.Decider).IsNone;

        // the D-pad answers while a decision is open and no night incident is showing; the doors and the way back wait
        bool CallPadAnswers => _nightShown == null && OpenCall is RunningDecision call && call.Phase == DecisionPhase.Offered && !CallIsOthers(call);

        void TickCallKeys(KeyBindings keys, bool pad)
        {
            var call = OpenCall;
            if (_nightShown != null || call == null || call.Phase != DecisionPhase.Offered) return;
            if (keys.Down(KeyBindings.IncidentNext) || pad && GameKeys.Down(GameKeys.PadUp)) NextCallChoice();
            if (keys.Down(KeyBindings.IncidentDo) || pad && GameKeys.Down(GameKeys.PadDown)) AnswerCall();
        }

        /// <summary>Highlight the next option.</summary>
        public void NextCallChoice()
        {
            var call = OpenCall;
            if (call != null) CallChoice = (CallChoice + 1) % call.Spec.Options.Length;
        }

        /// <summary>Give the highlighted option, as whoever sits where this player sits.</summary>
        public Result AnswerCall() => ChooseDecision(CallChoice, Station);

        /// <summary>The prompt: the open decision with its options or its progress, else the last outcome, else empty.</summary>
        public string CallText()
        {
            var call = OpenCall;
            if (call == null) return Time.unscaledTime < _callResultUntil ? _callResult : "";
            if (call.Phase == DecisionPhase.Offered && _nightShown != null) return "";      // it comes back when the incident is over
            var text = new StringBuilder();
            text.Append(string.Format(_loc.T("calls.header"), Mathf.CeilToInt(call.SecondsLeft))).Append('\n');
            text.Append(_loc.T(call.Spec.TitleKey));
            if (call.Phase == DecisionPhase.Offered)
            {
                for (int i = 0; i < call.Spec.Options.Length; i++)
                    text.Append('\n').Append(i == CallChoice ? "> " : "   ").Append(i + 1).Append(". ").Append(_loc.T(call.Spec.OptionKey(i)));
                if (CallIsOthers(call)) text.Append('\n').Append(string.Format(_loc.T("calls.not_yours"), _loc.T("hud.role." + ShiftHud.Keys[System.Array.IndexOf(ShiftHud.Order, call.Spec.Decider)])));
                else text.Append('\n').Append(string.Format(_loc.T("calls.keys"),
                    KeyBindings.Active.Label(KeyBindings.IncidentNext), KeyBindings.Active.Label(KeyBindings.IncidentDo)));
                return text.ToString();
            }
            var option = call.Spec.Options[call.Option];
            text.Append('\n').Append(_loc.T(call.Spec.OptionKey(call.Option))).Append('\n');
            int done = Mathf.FloorToInt(call.Progress), need = Mathf.CeilToInt(option.Seconds);
            if (option.Work == DecisionWork.Hold) text.Append(string.Format(_loc.T("calls.hold"), done, need));
            else if (option.Work == DecisionWork.Crawl) text.Append(string.Format(_loc.T("calls.crawl"), Mathf.FloorToInt(option.Mps * 3.6f), done, need));
            return text.ToString();
        }
    }
}
