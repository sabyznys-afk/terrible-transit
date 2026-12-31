using System;
using TerribleTransit.Contracts;
using TerribleTransit.Levels;
using TerribleTransit.Passengers;
using TerribleTransit.Recovery;
using TerribleTransit.Stations;
using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>
    /// E09 wiring: the recovery watchdog watches the shift and its orders are carried out (host and offline; a client sees the
    /// released seats in the shift view but gets no notice, because the wire format is unchanged). All numbers live in
    /// <see cref="RecoveryTuning"/> and are PROVISIONAL.
    /// </summary>
    public sealed partial class DemoGame
    {
        /// <summary>On for a played game; automated runs ask for it, like the other live systems.</summary>
        public bool RecoveryOn { get; set; }
        /// <summary>One per shift (or level leg).</summary>
        public RecoveryWatchdog Watchdog { get; private set; }
        /// <summary>The last order carried out on this shift; Step is None before the first.</summary>
        public RecoveryOrder LastRecovery { get; private set; }
        public int RecoveryOrders { get; private set; }
        /// <summary>How long a recovery message stays (PROVISIONAL).</summary>
        public const float RecoveryNoticeSeconds = 8f;

        /// <summary>The message on the HUD right now; empty when there is none.</summary>
        public string HudNotice => _noticeFor > 0f ? Notice : "";

        void NewRecovery() { Watchdog = new RecoveryWatchdog(); LastRecovery = default; RecoveryOrders = 0; }

        void TickRecovery(float dt)
        {
            if (!RecoveryOn || Replica || Watchdog == null || LevelOver || StandingByChoice) return;
            float mood = 0f, tired = 0f; int aboard = Shift.Aboard;
            foreach (var a in Shift.Sim.Agents) if (a.State != PassengerState.Alighted) mood += a.Mood;
            foreach (StationId id in ShiftHud.Order) tired = Mathf.Max(tired, Shift.Fatigue(id));
            var input = new RecoveryInput
            {
                // free driving: real metres count, and a stop dealt with out of order is progress too
                Dt = dt, BusDistanceM = DrivenMetres, NextStop = Roaming && !Shift.Finished ? Shift.DoneCount : Shift.NextStop, Boarded = aboard + Shift.Delivered + Shift.LeftAngry,
                Finished = Shift.Finished, Parked = Parked, DriverManned = !Cockpit.Operator.IsNone, Docked = Shift.DockedStop >= 0,
                Night = Run != null ? Run.Rules.Spec.Sky == LevelSky.Night : Weather != null && Weather.Look.Night > 0.5f,
                ActiveEvents = Runner != null ? Runner.Running.Count : 0, AverageMood = aboard > 0 ? mood / aboard : 1f, MaxFatigue = tired
            };
            if (Watchdog.Tick(input, out var order)) CarryOut(order, dt);
        }

        /// <summary>
        /// Free driving: somebody sits at the wheel of a bus that could go and touches neither pedal. That is looking around, not
        /// being stuck: the watchdog's clock stands, so it neither takes the seat nor tows. A bus that cannot go is not excused.
        /// </summary>
        public bool StandingByChoice => LeftStanding || Roster != null && Roster.AnyOutside || NozzleOut || Roaming && Bus.Controller.StandsByChoice(!Cockpit.Operator.IsNone, BrokenDown || Shift.Damage.AnyFailed, Shift.Door);

        void CarryOut(in RecoveryOrder order, float dt)
        {
            LastRecovery = order; RecoveryOrders++;
            if (Director != null && Director.ShiftActive) Director.ForceRecovery(order.Kind, order.Reason.ToString());
            RecoveryActions.Apply(order, Shift.Mechanic, Shift.Damage, Shift.Door, Shift.Entertainer);
            if (order.Step == RecoveryStep.TowAndFine) { BodyDamage.RepairAll(); SaveCompany(); }      // the garage that towed it straightens it
            bool driverReleased = false;
            foreach (StationId id in ShiftHud.Order)
            {
                if (!RecoveryActions.ReleasesStation(order, id) || OperatorOf(id).IsNone) continue;
                driverReleased |= id == StationId.Driver;
                TakeStationFor(OperatorOf(id), null);
            }
            // after the seats: getting up from a standing bus parks it, and Clunky Auto has to be able to drive off
            if (driverReleased || order.Step == RecoveryStep.WalkOfShame || order.Step == RecoveryStep.TowAndFine) Parked = false;
            if (order.Reason == RecoveryReason.Fatigue) Shift.RestCallAction();
            int fine = (int)Math.Min(Economy.Get(Currency.Cash), order.Fine);
            if (fine > 0 && Economy.TrySpend(Currency.Cash, fine, "recovery").IsOk) { Ledger.Add(TerribleTransit.Economy.LedgerKind.Fine, -fine); SaveCompany(); }
            if (order.Step == RecoveryStep.TowToDepot)
            {
                Run?.Abandon();         // a tow never passes a level or a contract
                // every stop left counts as missed, and the shift is over
                if (Roaming) Shift.EndShift();
                Shift.Tick(dt, _stopDistances[_stopDistances.Count - 1] + 10f * DemoShift.DockDistanceM, 0f, null);
            }
            Notice = string.Format(_loc.T(RecoveryKey(order)), order.Fine); _noticeFor = RecoveryNoticeSeconds;
            Audio.Play(order.Fine > 0 ? GameSound.Bump : GameSound.StopChime, TerribleTransit.Audio.AudioActionIds.Recovery(order.Step.ToString()));
        }

        /// <summary>The message of an order.</summary>
        public static string RecoveryKey(in RecoveryOrder order)
        {
            switch (order.Step)
            {
                case RecoveryStep.WalkOfShame: return "recovery.scooter";
                case RecoveryStep.RestStop: return order.Reason == RecoveryReason.Fatigue ? "recovery.rest_tired" : "recovery.rest_stop";
                case RecoveryStep.TowAndFine: return "recovery.tow";
                case RecoveryStep.TowToDepot: return "recovery.depot";
                default: return "recovery.night_quiet";
            }
        }
    }
}
