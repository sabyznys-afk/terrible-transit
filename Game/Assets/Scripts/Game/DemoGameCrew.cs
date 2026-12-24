using System;
using System.Collections.Generic;
using TerribleTransit.Contracts;
using TerribleTransit.Economy;
using TerribleTransit.Stations;
using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>
    /// A07 / C05, DR-0013: the station planner wired into crew assignment (host and offline only). Switched on by <see cref="CrewPlanning"/>
    /// (default: on in a played game, off in automated runs, like the other live systems) and acting only for a crew of two or more:
    /// one player alone keeps exactly what they have today. Players keep the station they hold when the table still has it, so a join or a
    /// leave moves as few people as possible; stationless players get the free hat groups; a double hat claims the second station too.
    /// Swaps and the Hot-Seat challenge are decided on the host (<see cref="SwapSeats"/>, <see cref="StartHotSeat"/>); the stamps are paid through
    /// CompanyEconomy.Award with the planner's unique reward ids. A client asks with CrewCommand.Swap and HotSeat (see RequestSwap); a Take on a
    /// seat somebody holds during a Hot-Seat window is read as a swap request too.
    /// </summary>
    public sealed partial class DemoGame
    {
        StationRegistry _registry;
        bool _restoringCrew;
        readonly List<PlayerId> _planOrder = new List<PlayerId>();      // join order
        readonly HashSet<ulong> _planOptOut = new HashSet<ulong>();     // players who let go of their seat themselves: left alone by the planner

        public AssignmentPlanner Planner { get; private set; } = new AssignmentPlanner();
        /// <summary>The planner decides stations for a crew of two or more (host and offline). Default: <see cref="KeepProgress"/>.</summary>
        public bool CrewPlanning { get; set; }
        /// <summary>Seconds for the swap cooldown and the Hot-Seat window; tests replace it.</summary>
        public Func<double> PlanClock { get; set; } = () => Time.timeAsDouble;

        bool PlanActive => CrewPlanning && !Replica && Roster != null && PlanCrew().Count >= StationMatrix.SupportedMinCrew;

        List<PlayerId> PlanCrew()
        {
            var list = new List<PlayerId>();
            foreach (var p in _planOrder) if (Roster.Has(p) && !_planOptOut.Contains(p.Value)) list.Add(p);
            foreach (var p in Roster.Players()) if (!list.Contains(p) && !_planOptOut.Contains(p.Value)) list.Add(p);      // aboard but never announced (the local player)
            return list;
        }

        void ResetPlanner() { Planner = new AssignmentPlanner(); _planOrder.Clear(); _planOptOut.Clear(); }

        /// <summary>The stations this player holds now, main station first.</summary>
        public List<StationId> HatsOf(PlayerId player)
        {
            var hats = new List<StationId>();
            if (player.IsNone || Cockpit == null) return hats;
            if (Cockpit.Operator == player) hats.Add(StationId.Driver);
            foreach (var id in StationMatrix.BusOrder) if (id != StationId.Driver && _others[id].Operator == player) hats.Add(id);
            if (hats.Count > 1 && Planner.InCrew(player)) { var main = Planner.StationsOf(player)[0]; if (hats.Remove(main)) hats.Insert(0, main); }
            return hats;
        }

        bool IsSecondaryHat(PlayerId player, StationId id)
        {
            var hats = HatsOf(player);
            return hats.Count > 1 && hats[0] != id;
        }

        /// <summary>The hat whose buttons this player's body can reach now; the main station when none is in reach.</summary>
        StationId? ActionStationOf(PlayerId player)
        {
            var hats = HatsOf(player);
            if (hats.Count == 0) return null;
            if (hats.Count == 1 || Roster == null || !Roster.TryGet(player, out var body)) return hats[0];
            foreach (var h in hats) if (CrewWorld.CanUseStation(body, h) || h == StationId.RoofOperator && body.Level == TerribleTransit.Crew.CrewLevel.Roof) return h;
            return hats[0];
        }

        void ReleaseAllHats(PlayerId player)
        {
            var hats = HatsOf(player);
            for (int i = hats.Count - 1; i >= 0; i--)
            {
                var id = hats[i];
                if (id == StationId.Driver) { Parked = Bus.Controller.Bus.SpeedKph / 3.6f < DemoShift.DockSpeedMps; Cockpit.Leave(player); }
                else _others[id].SetOperator(PlayerId.None);
            }
        }

        // a manual claim by a double-hatter lets go of the extra hats first
        void ReleaseExtraHats(PlayerId player)
        {
            if (!CrewPlanning) return;
            var hats = HatsOf(player);
            for (int i = hats.Count - 1; i >= 1; i--) if (hats[i] != StationId.Driver) _others[hats[i]].SetOperator(PlayerId.None);
        }

        /// <summary>Re-plans the crew after a join, a leave or an explicit station choice; moves only people whose plan differs from what they hold.</summary>
        public void Replan()
        {
            if (_restoringCrew || !PlanActive) return;
            var crew = PlanCrew();
            var preferred = new Dictionary<PlayerId, StationId>();
            foreach (var p in crew) { var hats = HatsOf(p); if (hats.Count > 0) preferred[p] = hats[0]; }
            var r = Planner.SetCrew(crew, preferred);
            if (!r.IsOk) return;
            ApplyPlan(crew);
        }

        void ApplyPlan(List<PlayerId> crew)
        {
            if (_registry != null) _registry.AllowDoubleHat = Planner.AnyDoubleHat;
            var changing = new List<PlayerId>();
            foreach (var p in crew)
            {
                var want = Planner.StationsOf(p); var have = HatsOf(p);
                bool same = want.Count == have.Count;
                for (int i = 0; same && i < want.Count; i++) if (want[i] != have[i]) same = false;
                if (!same) changing.Add(p);
            }
            foreach (var p in changing) ReleaseAllHats(p);
            foreach (var p in changing)
            {
                var want = Planner.StationsOf(p);
                if (want.Count == 0) continue;
                TakeStationFor(p, want[0]);                                           // the body walks to the main station at once
                for (int i = 1; i < want.Count; i++) if (want[i] != StationId.Driver) _others[want[i]].Interact(p);
            }
        }

        /// <summary>Host: two crew members trade seats (hat groups). Fails with RateLimited while one of them is cooling down, except in a Hot-Seat window.</summary>
        public Result SwapSeats(PlayerId a, PlayerId b)
        {
            if (!PlanActive) return Result.Fail(ErrorCode.InvalidState, "the planner is not running");
            var r = Planner.Swap(a, b, PlanClock());
            if (!r.IsOk)
            {
                if (r.Code == ErrorCode.RateLimited && (a == Me || b == Me)) { Notice = string.Format(_loc.T("hud.hotseat.cooldown"), Mathf.CeilToInt((float)Math.Max(Planner.SwapCooldownLeft(a, PlanClock()), Planner.SwapCooldownLeft(b, PlanClock())))); _noticeFor = NoticeSeconds; }
                return r;
            }
            ApplyPlan(PlanCrew());
            PayStamps();
            return Result.Ok;
        }

        /// <summary>Host: opens the Hot-Seat challenge (60 s of free swaps that pay Chaos Stamps).</summary>
        public Result StartHotSeat()
        {
            if (Replica) { Link.Send(CrewCommand.HotSeat); return Result.Ok; }       // asked; the host's status says what came of it
            if (!PlanActive) return Result.Fail(ErrorCode.InvalidState, "the planner is not running");
            var r = Planner.StartHotSeat(PlanClock());
            if (r.IsOk) { Notice = string.Format(_loc.T("hud.hotseat.running"), Mathf.CeilToInt((float)Planner.HotSeatTimeLeft(PlanClock()))); _noticeFor = NoticeSeconds; }
            return r;
        }

        public bool HotSeatMenuAvailable => Replica ? View.SwapOpen && View.HotSeat != (byte)HotSeatState.Active : PlanActive && !Planner.IsHotSeatActive;

        HotSeatState _seenHotSeat;

        /// <summary>Every physics step on the host: the planner's clock, and the stamps it earned go into the wallet.</summary>
        void TickPlanner()
        {
            if (!CrewPlanning || Replica || Roster == null) return;
            Planner.Tick(PlanClock());
            PayStamps();
            if (Planner.HotSeat != _seenHotSeat)
            {
                if (Planner.HotSeat == HotSeatState.Completed) { Notice = _loc.T("hud.hotseat.done"); _noticeFor = NoticeSeconds; }
                else if (Planner.HotSeat == HotSeatState.Expired) { Notice = _loc.T("hud.hotseat.expired"); _noticeFor = NoticeSeconds; }
                _seenHotSeat = Planner.HotSeat;
            }
        }

        void PayStamps()
        {
            var awards = Planner.TakeAwards();
            if (awards.Count == 0) return;
            foreach (var a in awards) Economy.Award(a.RewardId, Currency.ChaosStamps, a.Stamps);       // dedupes by reward id
            SaveCompany();
        }

        /// <summary>A Take on a seat somebody else holds, during a Hot-Seat window, swaps the two.</summary>
        bool TrySwapForHotSeat(PlayerId asker, StationId wanted)
        {
            if (!PlanActive || !Planner.IsHotSeatActive) return false;
            var holder = OperatorOf(wanted);
            if (holder.IsNone || holder == asker) return false;
            return SwapSeats(asker, holder).IsOk;
        }
    }
}
