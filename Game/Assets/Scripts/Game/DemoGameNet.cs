using System;
using System.Collections.Generic;
using System.Linq;
using TerribleTransit.Contracts;
using TerribleTransit.Cosmetics;
using TerribleTransit.Levels;
using TerribleTransit.Passengers;
using TerribleTransit.Recovery;
using TerribleTransit.Sim;
using TerribleTransit.Stations;
using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>
    /// DR-0015: what a network shift shows and does beyond the bus, crew and passengers. The host fills the view's status and
    /// board parts and answers requests; a client draws the level, breakdowns, station plates, boards and other players' looks
    /// from what it is sent, and announces what the host announced.
    /// </summary>
    public sealed partial class DemoGame
    {
        /// <summary>Passengers the text board of the supervisor lists (ShiftHud.NeedsBoardText).</summary>
        const int TextBoardRows = 6;

        // ------------------------------------------------------------ host: filling the view

        /// <summary>The numbers of the station plates that the shift view does not carry anyway. The host's plates read them from here too.</summary>
        void FillReadouts(ShiftView v)
        {
            int stop = Shift.DockedStop >= 0 ? Shift.DockedStop : Shift.NextStop;
            v.DoorWaiting = stop >= 0 ? Shift.Waiting(stop).Count : 0;
            float wear = 0f; for (int i = 0; i < BusDamage.SystemCount; i++) wear += Shift.Damage.Wear((BusSystem)i);
            v.WearPct = Percent(wear / BusDamage.SystemCount / BusDamage.WearMax);
            v.NoisePct = Percent(Shift.Entertainer.NoiseLevel / EntertainerLogic.KaraokeNoise);
            float mood = 0f; int n = 0;
            foreach (var a in Shift.Sim.Agents) if (a.State != PassengerState.Alighted) { mood += a.Mood; n++; }
            v.MoodPct = Percent(n == 0 ? 1f : mood / n);
        }

        static int Percent(float v01) => Mathf.RoundToInt(Mathf.Clamp01(v01) * 100f);

        /// <summary>Host, just before the status message is sent.</summary>
        public void FillNetStatus()
        {
            if (Replica || Shift == null) return;
            var v = View;
            FillReadouts(v);
            FillNetIncidents(v);
            v.Broken = Shift.BrokenMask;
            v.HealthPct = Percent(BusHealth01);
            v.LevelFaults = _faultsDone.Count;
            v.RecoveryCount = RecoveryOrders; v.RecoveryStep = (byte)LastRecovery.Step; v.RecoveryReason = (byte)LastRecovery.Reason; v.RecoveryFine = Mathf.Max(0, (int)LastRecovery.Fine);
            v.SwapOpen = PlanActive;
            v.HotSeat = (byte)Planner.HotSeat;
            v.HotSeatLeft = (byte)Mathf.Clamp(Mathf.CeilToInt((float)Planner.HotSeatTimeLeft(PlanClock())), 0, 255);
            if (Run == null || ActiveContract != null) { v.LevelNumber = 0; v.Legs = 0; return; }
            var rules = Run.Rules; var stats = LevelStats();
            v.LevelNumber = rules.Spec.Number; v.Legs = rules.Legs.Count; v.Leg = Mathf.Min(Run.Leg, rules.Legs.Count - 1);
            v.LevelState = (byte)Run.Status; v.FailReason = (byte)Run.Reason;
            v.ElapsedSec = Run.ElapsedSec; v.LimitSec = rules.TimeLimitSec;
            v.LevelAngry = Run.Angry; v.MaxAngry = rules.MaxAngry; v.MissedStops = Run.MissedStops; v.MaxMissedStops = rules.MaxMissedStops;
            v.BrokenLeft = !LevelOver && Run.BrokenDownSec > 0f ? Mathf.Max(0, Mathf.CeilToInt(rules.BreakdownGraceSec - Run.BrokenDownSec)) : -1;
            v.ProgressPct = Percent(Run.Progress01);
            v.LevelDelivered = stats.Delivered; v.LevelFares = _earlierFares + Shift.Fares;
            v.Unlocked = LevelOver && Payout.Unlocked && rules.Spec.Number < LevelCount;
            v.FreeUnlocked = LevelOver && Payout.FreeModeJustUnlocked;
            v.DueSec = NextDueSec();
            v.InTimeStops = (byte)Mathf.Min(255, Punctual.InTime); v.TimedStops = (byte)Mathf.Min(255, Punctual.Timed);
        }

        /// <summary>Host, just before the board message is sent: Needs Board, crew fatigue and the navigator's list.</summary>
        public void FillNetBoard()
        {
            if (Replica || Shift == null) return;
            var rows = Shift.NeedsBoard();                              // by passenger id
            var send = new List<NeedsBoardRow>(rows.Take(TextBoardRows));
            var listed = new HashSet<int>(send.Select(r => r.PassengerId));
            var byId = rows.ToDictionary(r => r.PassengerId);
            foreach (var e in NeedsTriage.Rank(rows)) if (listed.Add(e.PassengerId)) send.Add(byId[e.PassengerId]);
            View.SetBoard(send);
            View.CrewTired.Clear(); View.CrewTired.AddRange(Shift.CrewFatigue());
            View.RestReady = Shift.Supervisor.RestCooldown <= 0f;
            float at = BusDistance; var map = Shift.ProjectOnMap(at); var nodes = Shift.Map.Nodes;
            View.MapPastEnd = map.PastEnd; View.MapNext = Mathf.Max(0, map.NextNode); View.MapMetres.Clear();
            for (int i = map.NextNode; !map.PastEnd && i >= 0 && i < nodes.Count && View.MapMetres.Count < ShiftView.MapRows; i++)
                View.MapMetres.Add(Mathf.Max(0, Mathf.RoundToInt(nodes[i].DistanceM - at)));
        }

        /// <summary>The station whose buttons this player's presses go to.</summary>
        public StationId? NetActionStation(PlayerId player) => ActionStationOf(player);

        // ------------------------------------------------------------ seats: swaps between players
        readonly SwapDesk _swaps = new SwapDesk();
        float _swapWantedUntil;

        /// <summary>Host: somebody left; their requests are void.</summary>
        public void ForgetSwaps(PlayerId player) => _swaps.Forget(player.Value);

        /// <summary>Seats can be traded right now (the planner runs on the host and at least two are aboard).</summary>
        public bool SwapPossible => Replica ? View.SwapOpen : PlanActive;

        /// <summary>This player pressed the key of a station somebody else mans. False when seats cannot be traded.</summary>
        bool AskForSeat(StationId wanted)
        {
            if (!SwapPossible) return false;
            if (Replica) Link.Send(CrewCommand.Swap, wanted); else RequestSwap(Me, wanted);
            return true;
        }

        /// <summary>This player pressed the key of their own station: agreeing to whoever asked for it.</summary>
        void AgreeToSwap(StationId own)
        {
            if (Replica) { if (Time.unscaledTime < _swapWantedUntil) { _swapWantedUntil = 0f; Link.Send(CrewCommand.Swap, own); } return; }
            if (PlanActive) { _swapWantedUntil = 0f; RequestSwap(Me, own); }       // answered: pings show again
        }

        /// <summary>
        /// Host: asker wants a station. A free one is walked to; during a Hot-Seat window a taken one is swapped at once; otherwise
        /// its holder is asked and the swap happens when they agree (see <see cref="SwapDesk"/>).
        /// </summary>
        public void RequestSwap(PlayerId asker, StationId wanted)
        {
            if (Replica || !PlanActive) return;
            double now = PlanClock();
            var holder = OperatorOf(wanted);
            if (holder == asker)
            {
                ulong waiting = _swaps.Agree(asker.Value, now);
                if (waiting != 0) Trade(new PlayerId(waiting), asker);
                return;
            }
            if (holder.IsNone) { GoToStationFor(asker, wanted); return; }
            if (Planner.IsHotSeatActive) { Trade(asker, holder); return; }
            var answer = _swaps.Ask(asker.Value, holder.Value, now);
            if (answer == SwapDesk.Answer.Swap) Trade(asker, holder);
            else if (answer == SwapDesk.Answer.Asked)
            {
                TellPlayer(asker, new NetNotice { Code = NetNoticeCode.SwapAsked, Player = holder.Value, Station = (byte)wanted });
                TellPlayer(holder, new NetNotice { Code = NetNoticeCode.SwapWanted, Player = asker.Value, Station = (byte)wanted });
            }
        }

        // asker takes holder's place and the other way round; a cooling-down seat is said to both
        void Trade(PlayerId asker, PlayerId holder)
        {
            var r = SwapSeats(asker, holder);
            if (r.IsOk || r.Code != ErrorCode.RateLimited) return;          // SwapSeats has already told the host's own player
            var wait = (byte)Mathf.Clamp(Mathf.CeilToInt((float)Math.Max(Planner.SwapCooldownLeft(asker, PlanClock()), Planner.SwapCooldownLeft(holder, PlanClock()))), 0, 255);
            foreach (var p in new[] { asker, holder }) if (p != Me) TellPlayer(p, new NetNotice { Code = NetNoticeCode.SwapCooldown, Seconds = wait });
        }

        void TellPlayer(PlayerId player, NetNotice notice)
        {
            if (player == Me) ShowNetNotice(notice); else Link?.Notify(player, notice);
        }

        void TellOthers(NetNotice notice)
        {
            if (Net?.Session == null) return;
            foreach (var p in Net.Session.Players) if (p.Id != Me) Link?.Notify(p.Id, notice);
        }

        // ------------------------------------------------------------ A11: pings reach the crew (no voice yet)
        void SendPing(TerribleTransit.UI.PingKind kind)
        {
            if (Link == null) return;                      // alone: the line on the own screen is all there is
            if (Replica) Link.SendPing(kind); else PingFrom(Me, kind);
        }

        /// <summary>Host: hand a player's ping to everybody else; the sender has its own line already.</summary>
        public void PingFrom(PlayerId sender, TerribleTransit.UI.PingKind kind)
        {
            if (Replica || Net?.Session == null) return;
            var notice = new NetNotice { Code = NetNoticeCode.Ping, Player = sender.Value, Seconds = (byte)kind };
            foreach (var p in Net.Session.Players) if (p.Id != sender) TellPlayer(p.Id, notice);
        }

        void TellStowed()
        {
            if (StowTip > 0 && Link != null) TellOthers(new NetNotice { Code = NetNoticeCode.StowedCases, Seconds = (byte)Mathf.Min(255, StowTip / LooseBags.TipPerCase) });
        }

        readonly ResultRepeat _sayResults = new ResultRepeat(2f);

        /// <summary>Host, every frame: while the results stand, a player who came back or looked in late hears the figure too.</summary>
        public void TickResults(float dt) { if (_sayResults.Due(ShiftStars > 0, dt)) { TellStowed(); SendReceipts(); } }

        // ------------------------------------------------------------ the crew's own rewards (DR-0011)
        readonly ShiftCrewRoll _crewRoll = new ShiftCrewRoll();
        ShiftReceipt? _receipt;
        string _netWallet = "";
        int _netVips;

        /// <summary>Host: somebody left; if the shift still runs they worked in it and are paid should they come back.</summary>
        public void NoteLeftShift(PlayerId player) => _crewRoll.Note(player.Value);

        /// <summary>Host, after its own booking: the verdict for everybody else's company.</summary>
        void IssueReceipt(ReceiptKind kind, bool passed, in ShiftStats stats)
        {
            _receipt = null;
            if (_quitting || Link == null || Net?.Session == null) return;
            var aboard = new List<ulong>();
            foreach (var p in Net.Session.Players) if (p.Connected) aboard.Add(p.Id.Value);
            _crewRoll.Judged(aboard);
            _receipt = new ShiftReceipt
            {
                ShiftId = _shiftId, Kind = kind, Passed = passed, Level = kind == ReceiptKind.Level ? (byte)Run.Rules.Spec.Number : (byte)0,
                Stars = (byte)ShiftStars, Crew = (byte)Mathf.Clamp(aboard.Count, 1, 8), Cash = ShiftCash,
                Bonus = (int)System.Math.Round(System.Math.Min(_bonus.For(ShiftCash), ShiftCash * EconomyConstants.ChaosBonusCap)),
                TimeSec = Run != null ? Run.ElapsedSec : 0f, Angry = Run != null ? Run.Angry : 0,
                Delivered = stats.Delivered, Lost = stats.LeftAngry, // at night no stop is missed for the stars, but a flawless shift needs every stop served once
                Missed = kind == ReceiptKind.Shift && Shift.Night != null ? Shift.NeverServed : stats.Missed, Vips = (byte)Mathf.Min(255, Vips)
            };
            SendReceipts();
        }

        void SendReceipts()
        {
            if (!(_receipt is ShiftReceipt receipt) || Link == null || Net?.Session == null) return;
            foreach (var p in Net.Session.Players)
            {
                if (p.Id == Me || !p.Connected) continue;
                receipt.Pay = _crewRoll.Worked(p.Id.Value);
                Link.SendReceipt(p.Id, receipt);
            }
        }

        /// <summary>Client: the host's verdict. Booked into this player's own company the first time it is heard.</summary>
        public void BookReceipt(in ShiftReceipt receipt)
        {
            if (!Replica) return;
            bool shortShift = receipt.Kind == ReceiptKind.Shift && !receipt.Passed;      // a short night: fares only
            if (receipt.Kind == ReceiptKind.Shift) _netCounted = receipt.Passed;
            double cash = Economy.Get(Currency.Cash);
            if (receipt.Book(Economy, Company, Progress))
            {
                NoteCash(receipt.Kind == ReceiptKind.Shift ? TerribleTransit.Economy.LedgerKind.Fare : TerribleTransit.Economy.LedgerKind.Level, cash);
                if (!shortShift) ReportClientFacts(receipt);
                SaveCompany();
            }
            if (!receipt.Pay) return;
            _netVips = receipt.Passed || shortShift ? receipt.Vips : 0;
            if (!ShopOpen) { ShowClientExtra(); return; }
            _netWallet = string.Format(_loc.T("game.result.wallet"), System.Math.Round(Economy.Get(Currency.Cash)), receipt.Bonus, Economy.StarsRolling.ToString("0.0")) + "\n" + RankLine();
            ShowClientExtra();
        }

        // client, a plain shift: the lines under the result (a level writes its own with WriteClientLevelHud)
        void ShowClientExtra()
        {
            if (ActiveLevel != 0) return;
            string stowed = _netStowed > 0 ? string.Format(_loc.T("game.result.stowed"), _netStowed, LooseBags.TipPerCase * _netStowed) : "";
            var lines = new List<string>();
            if (_netVips > 0) lines.Add(VipLine(_netVips));
            if (stowed.Length > 0) lines.Add(stowed);
            if (_netWallet.Length > 0) lines.Add(_netWallet);
            ShiftHud.Extra = string.Join("\n", lines);
        }

        // client: cases in the luggage bay over the whole level, as the host counted them for the results
        int _netStowed;

        string PlayerName(ulong player)
        {
            if (Net != null && Net.Session != null) foreach (var p in Net.Session.Players) if (p.Id.Value == player) return p.Name;
            return "P" + player;
        }

        /// <summary>A line meant for this player (from the host, or the host's own).</summary>
        public void ShowNetNotice(in NetNotice n)
        {
            if (n.Code == NetNoticeCode.StowedCases)       // a figure for the results, not a line
            {
                _netStowed = n.Seconds;
                ShowClientExtra();
                return;
            }
            if (n.Code == NetNoticeCode.Ping)
            {
                if (n.Seconds >= TerribleTransit.UI.PingWheelModel.Sectors) return;
                if (Time.unscaledTime < _swapWantedUntil) return;       // a seat swap waits for an answer
                Notice = PlayerName(n.Player) + ": " + _loc.T(TerribleTransit.UI.PingWheelModel.LabelKey((TerribleTransit.UI.PingKind)n.Seconds)); _noticeFor = NoticeSeconds;
                return;
            }
            if (n.Code == NetNoticeCode.ActionDone) { NotifyAction((StationId)n.Station); return; }      // no line: the tutorial hears of it
            var busKey = NetNotice.BusKey(n.Code);
            if (busKey != null) { Notice = _loc.T(busKey); _noticeFor = NoticeSeconds; return; }
            string role = ShiftHud.Keys[Array.IndexOf(ShiftHud.Order, (StationId)n.Station)];
            switch (n.Code)
            {
                case NetNoticeCode.ActionFailed:
                    Notice = _loc.T("hud.fail." + role); Audio?.PlayAction("sfx.station.crew.denied"); break;
                case NetNoticeCode.SwapAsked: Notice = string.Format(_loc.T("hud.swap.asked"), PlayerName(n.Player)); break;
                case NetNoticeCode.SwapWanted:
                    Notice = string.Format(_loc.T("hud.swap.wanted"), PlayerName(n.Player), _loc.T("hud.role." + role));
                    _swapWantedUntil = Time.unscaledTime + (float)SwapDesk.ExpirySeconds; _noticeFor = NoticeSeconds * 2f; return;
                case NetNoticeCode.SwapCooldown: Notice = string.Format(_loc.T("hud.hotseat.cooldown"), n.Seconds); break;
            }
            _noticeFor = NoticeSeconds;
        }

        // ------------------------------------------------------------ client: what the host announced
        ShiftView _announcedView;
        byte _netBroken, _netHotSeat, _netLevelState; int _netFaults, _netRecoveries, _netPeeves; bool _netLegKnown;

        /// <summary>Client: a status message has just been read into the view.</summary>
        public void OnNetStatus()
        {
            var v = View;
            ReadNetIncidents(v);
            if (!ReferenceEquals(v, _announcedView))
            {
                _announcedView = v;                              // joining, or a new leg: start quietly
                _netBroken = v.Broken; _netHotSeat = v.HotSeat; _netFaults = v.LevelFaults; _netRecoveries = v.RecoveryCount; _netPeeves = v.PeeveCount;
                _netLevelState = v.LevelState;
                return;
            }
            for (int i = 0; i < ShiftHud.SystemKeys.Length; i++)
                if ((v.Broken & (1 << i)) != 0 && (_netBroken & (1 << i)) == 0) Tell("game.break." + ShiftHud.SystemKeys[i], GameSound.RoadHit, TerribleTransit.Audio.AudioActionIds.BusFail(((BusSystem)i).ToString()));
            if ((_netBroken & ~v.Broken) != 0) Tell("game.break.fixed", GameSound.StopChime);
            _netBroken = v.Broken;
            if (v.LevelFaults > _netFaults) Tell("level.breakdown", GameSound.RoadHit);
            _netFaults = v.LevelFaults;
            var ended = LevelEndSound((LevelStatus)_netLevelState, (LevelStatus)v.LevelState, (LevelFailReason)v.FailReason);
            if (ended != null && v.LevelNumber > 0) Audio?.Play(v.LevelState == (byte)LevelStatus.Passed ? GameSound.StopChime : GameSound.Bump, ended);
            _netLevelState = v.LevelState;
            if (v.RecoveryCount > _netRecoveries)
            {
                var order = new RecoveryOrder { Step = (RecoveryStep)v.RecoveryStep, Reason = (RecoveryReason)v.RecoveryReason, Fine = v.RecoveryFine };
                Notice = string.Format(_loc.T(RecoveryKey(order)), v.RecoveryFine); _noticeFor = RecoveryNoticeSeconds;
            }
            _netRecoveries = v.RecoveryCount;
            if (v.PeeveCount != _netPeeves)
            {
                string key = "card." + ShiftView.ArchetypeName(v.PeeveArchetype) + ".peeve";
                Notice = _loc.T(key); _noticeFor = NoticeSeconds;
                Captions?.Captions.Push(key, Time.unscaledTimeAsDouble, null);
            }
            _netPeeves = v.PeeveCount;
            if (v.HotSeat != _netHotSeat)
            {
                if (v.HotSeat == (byte)HotSeatState.Active) { Notice = string.Format(_loc.T("hud.hotseat.running"), v.HotSeatLeft); _noticeFor = NoticeSeconds; }
                else if (v.HotSeat == (byte)HotSeatState.Completed) { Notice = _loc.T("hud.hotseat.done"); _noticeFor = NoticeSeconds; }
                else if (v.HotSeat == (byte)HotSeatState.Expired) { Notice = _loc.T("hud.hotseat.expired"); _noticeFor = NoticeSeconds; }
            }
            _netHotSeat = v.HotSeat;
        }

        /// <summary>The side board on a client, from the host's board message.</summary>
        string NetBoardText()
        {
            var station = Station;
            if (station == StationId.Entertainer) return _loc.T("game.help.entertainer_extra");
            if (!View.BoardReceived) return "";
            if (station == StationId.Supervisor)
            {
                bool docked = StationHudShown == StationId.Supervisor;
                var fatigue = new List<KeyValuePair<StationId, float>>(View.CrewTired);
                if (docked && fatigue.Count > 4) fatigue.RemoveRange(4, fatigue.Count - 4);
                return _loc.T("game.help.supervisor_extra") + "\n" + ShiftHud.NeedsBoardText(_loc, fatigue, View.RestReady, docked ? null : View.BoardRows());
            }
            if (station == StationId.Navigator)
            {
                var lines = new List<string> { _loc.T("hud.map.title") };
                if (View.MapPastEnd) lines.Add(_loc.T("game.route_end"));
                else for (int i = 0; i < View.MapMetres.Count; i++) lines.Add(string.Format(_loc.T("hud.map.node"), View.MapNext + i + 1, View.MapMetres[i]));
                return string.Join("\n", lines);
            }
            return "";
        }

        /// <summary>The stations this player holds, on any screen.</summary>
        void MyStations(List<StationId> into)
        {
            if (!Replica) { into.AddRange(HatsOf(Me)); return; }
            for (int i = 0; i < View.Operators.Length; i++) if (View.Operators[i] == Me.Value) into.Add((StationId)i);
        }

        /// <summary>The level lines and the judged result on a client: the same wording as the host's, from the host's numbers.</summary>
        void WriteClientLevelHud(ShiftHud hud)
        {
            var v = View;
            if (ActiveLevel == 0 || !v.StatusReceived || v.LevelNumber == 0) return;
            hud.HideSummary = true;
            hud.LevelLine = string.Format(_loc.T("level.hud.line"), v.LevelNumber, v.Leg + 1, v.Legs, Clock(v.LimitSec - v.ElapsedSec));
            hud.LevelLimits = string.Format(_loc.T("level.hud.limits"), v.LevelAngry, v.MaxAngry, v.MissedStops, v.MaxMissedStops);
            var state = (LevelStatus)v.LevelState;
            if (state == LevelStatus.Running)
            {
                WriteSchedule(hud, v.LevelNumber, v.ElapsedSec, v.DueSec);
                if (v.BrokenLeft >= 0) hud.LevelAlert = string.Format(_loc.T("level.hud.broken"), v.BrokenLeft);
                return;
            }
            bool passed = state == LevelStatus.Passed;
            var lines = new List<string>();
            if (!passed) lines.Add(_loc.T("level.fail." + ((LevelFailReason)v.FailReason).ToString().ToLowerInvariant()));
            lines.Add(string.Format(_loc.T("level.result.time"), Clock(v.ElapsedSec), Clock(v.LimitSec)));
            if (v.TimedStops > 0) lines.Add(string.Format(_loc.T("level.result.on_time"), v.InTimeStops, v.TimedStops));
            lines.Add(hud.LevelLimits);
            lines.Add(string.Format(_loc.T("game.summary.delivered"), v.LevelDelivered));
            lines.Add(string.Format(_loc.T("game.summary.fares"), v.LevelFares));
            if (passed)
            {
                lines.Add(string.Format(_loc.T("game.result.stars"), v.Stars));
                lines.Add(string.Format(_loc.T("game.result.parts"), v.PartServed, v.PartKept, v.PartCare, v.PartQuality));
            }
            else lines.Add(string.Format(_loc.T("level.result.driven"), v.ProgressPct));
            lines.Add(string.Format(_loc.T("game.result.cash"), v.CashEarned));
            if (_netVips > 0) lines.Add(VipLine(_netVips));
            if (_netWallet.Length > 0) lines.Add(_netWallet);
            if (passed && _netStowed > 0) lines.Add(string.Format(_loc.T("game.result.stowed"), _netStowed, LooseBags.TipPerCase * _netStowed));
            if (v.Unlocked) lines.Add(string.Format(_loc.T("level.result.unlocked"), v.LevelNumber + 1));
            if (v.FreeUnlocked) lines.Add(_loc.T("level.result.free"));
            lines.Add(_loc.T("level.result.wait_host"));
            hud.LevelTitle = string.Format(_loc.T(passed ? "level.result.passed" : "level.result.failed"), v.LevelNumber);
            hud.LevelResult = string.Join("\n", lines);
        }

        // ------------------------------------------------------------ A13: comparing with the host, and catching up

        /// <summary>Where this machine thinks the shift is, for the host to send or a client to compare.</summary>
        public SyncStamp NetStamp()
        {
            var v = View;
            if (!Replica)
            {
                // what a client can have received: the view put through the same encoders (they cut long lists)
                v = new ShiftView();
                v.DecodeScalars(View.EncodeScalars()); v.DecodeCrew(View.EncodeCrew()); v.DecodePassengers(View.EncodePassengers());
            }
            int level = Replica ? _netLevel : Run != null && ActiveContract == null ? Run.Rules.Spec.Number : 0;
            int leg = Replica ? _netLeg : level > 0 ? Mathf.Min(Run.Leg, Run.Rules.Legs.Count - 1) : 0;
            return new SyncStamp
            {
                Level = (byte)level, Leg = (byte)leg, Route = (byte)ShiftRoute, Bus = (byte)ShiftBus,
                Content = SyncStamp.ContentOf(v, Mathf.Min(Bags.All.Count, LooseBags.MaxReplicated)),
                Seed = OnScenario ? RouteSeed : 0, GraphHash = HashOf(Scenario?.GraphHash), RouteHash = HashOf(Scenario?.Planned.Hash)
            };
        }

        static ulong HashOf(string hex) => hex == null ? 0UL : ulong.Parse(hex, System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture);

        /// <summary>Client: the host drives another route than this game built from the same seed. An error, not something to resync.</summary>
        public bool RouteDiffers(in SyncStamp host)
        {
            if (!Replica || !host.OtherRoute(NetStamp())) return false;
            Net.Fail(_loc.T("nav.mismatch"));
            return true;
        }

        /// <summary>Client: the host is resending everything. On the wrong level, leg, line, bus or seed, the world is rebuilt first.</summary>
        public void OnNetResync(in SyncStamp host)
        {
            if (!Replica) return;
            _predictor = null;
            var mine = NetStamp();
            if (host.SameRoad(mine)) return;
            _netLevel = host.Level; _netLeg = host.Leg; _netLegKnown = true; _netDistance = 0f;
            _legChange = true;                     // the same shift, not a new attempt
            if (host.Seed != 0) RouteSeed = host.Seed;
            ApplySelection(host.Bus, host.Route);
            SpawnBus(LocalInput);
            _legChange = false;
        }

        public void NoteDesync(bool gaveUp) { Notice = _loc.T(gaveUp ? "net.desync_failed" : "net.desync_resync"); _noticeFor = NoticeSeconds; }

        // ------------------------------------------------------------ A04: the client driver's prediction

        /// <summary>Without word from the host for this long the client goes back to drawing what it is sent.</summary>
        const float AckStaleSeconds = 1f;
        DriverPredictor _predictor; BusDriveBehaviour _predictorFor; float _ackAt;
        uint _inputSent; float _sentThrottle, _sentBrake, _sentSteer;

        bool Predicting => Replica && _predictor != null && _predictor.Ready && _predictorFor == Bus && Station == StationId.Driver;

        /// <summary>The speed of the predicted bus, when this client has one.</summary>
        float? PredictedSpeedKph => Predicting ? _predictor.Bus.SpeedKph : (float?)null;

        /// <summary>Host: what to tell the player at the wheel about the input numbered sequence, driven on for heldSeconds. False when they do not drive.</summary>
        public bool TryDriverAck(PlayerId player, uint sequence, float heldSeconds, out DriverAck ack)
        {
            ack = default;
            if (Replica || Bus == null || Cockpit == null || Cockpit.Operator != player) return false;
            var controller = Bus.Controller; var bus = controller.Bus;
            ack = new DriverAck
            {
                Sequence = sequence, HeldSeconds = Mathf.Clamp(heldSeconds, 0f, 60f), Hold = Bus.Hold,
                GearBox = (byte)(controller.IsManual ? controller.Gear + 2 : 0), Power = Mathf.Clamp01(controller.Power), SteerBias = Mathf.Clamp(controller.SteerBias, -1f, 1f),
                BrakeFactor = Mathf.Clamp(bus.MaxBrakeMps2 / controller.Profile.MaxBrakeMps2, 0f, 2f), Bus = bus.Capture(), Handling = bus.Handling
            };
            return true;
        }

        /// <summary>Client: the input that has just gone to the host.</summary>
        public void OnNetInputSent(uint sequence, float throttle, float brake, float steer)
        {
            _inputSent = sequence; _sentThrottle = throttle; _sentBrake = brake; _sentSteer = steer;
            _predictor?.Sent(sequence, throttle, brake, steer);
        }

        /// <summary>Client at the wheel: the host's state of the bus and the input it has had.</summary>
        public void OnNetDriverAck(in DriverAck ack)
        {
            if (!Replica || Bus == null || Station != StationId.Driver) { _predictor = null; return; }
            if (_predictor == null || _predictorFor != Bus || _predictor.Bus.FreeRoaming != ack.Bus.Free)
            {
                var follower = new BusRouteFollower(_route, _profile.Type, _profile.Id) { AssistLevel = LaneAssist };
                var controller = new DrivingController(follower, _profile);
                follower.Sequential = OnScenario;
                if (ack.Bus.Free) { EnsureRoamWorld(); follower.EnableFreeRoam(RoamWorld, CrewWorld.Layout.halfLength, RoamHalfWidthM); }
                _predictor = new DriverPredictor(controller, _profile, SpeedLimitMps); _predictorFor = Bus;
                _predictor.Sent(_inputSent, _sentThrottle, _sentBrake, _sentSteer);
            }
            _predictor.Bus.Handling = BodyDamage.Handling(null);      // before the replay: the same bent bus as the host's
            if (_predictor.Reconcile(ack)) _ackAt = Time.unscaledTime;
        }

        void StepPrediction(float dt)
        {
            if (_predictor == null) return;
            if (_predictorFor != Bus || Station != StationId.Driver || Time.unscaledTime - _ackAt > AckStaleSeconds) { _predictor = null; return; }
            _predictor.Bus.Handling = BodyDamage.Handling(null);
            _predictor.Advance(dt);
        }

        bool TryPredictedPose(out Vector3 position, out Quaternion rotation)
        {
            position = default; rotation = Quaternion.identity;
            if (!Predicting) return false;
            float a = Mathf.Clamp01((Time.time - Time.fixedTime) / Time.fixedDeltaTime);
            var p = _predictor.Position(a);
            position = new Vector3(p.X, p.Y, p.Z); rotation = Quaternion.Euler(0f, _predictor.YawDegrees(a), 0f);
            return true;
        }

        // ------------------------------------------------------------ looks: what the others wear and do

        /// <summary>Everybody's looks; the first entry is the host's (the bus wears the host's decals). Filled by CrewLink.</summary>
        public readonly List<PlayerLook> Looks = new List<PlayerLook>();
        EmoteDefinition _lookEmote; float _lookEmoteTime; byte _lookEmoteSeq;

        sealed class Dressed
        {
            public readonly string[] Items = new string[CosmeticCatalog.SlotCount];
            public readonly List<GameObject> Objects = new List<GameObject>();
            public Transform Figure; public CrewFigures.Body Body;
            public int Seq = -1; public EmoteDefinition Emote; public float Time; public TextMesh Bubble;
        }
        readonly Dictionary<ulong, Dressed> _dressed = new Dictionary<ulong, Dressed>();

        /// <summary>This player's own look, as it is sent.</summary>
        public PlayerLook MyLook()
        {
            var look = PlayerLook.Empty(Me.Value);
            var catalog = CosmeticCatalog.Default;
            if (Loadout != null)
                for (int s = 0; s < CosmeticCatalog.SlotCount; s++) look.Slots[s] = LookWire.IndexOfItem(catalog, Loadout.Worn((CosmeticSlot)s)?.Id);
            look.Emote = LookWire.IndexOfEmote(catalog, _lookEmote?.Id); look.EmoteSeq = _lookEmoteSeq;
            return look;
        }

        /// <summary>The host's bus decal or ornament, on a client.</summary>
        string HostBusItem(CosmeticSlot slot) => Looks.Count > 0 ? LookWire.ItemId(CosmeticCatalog.Default, Looks[0], (int)slot) : null;

        /// <summary>Every frame after the crew was drawn: note the own emote, dress the others and play theirs.</summary>
        void TickNetLooks(float dt)
        {
            if (_emote != null && (!ReferenceEquals(_emote, _lookEmote) || _emoteTime < _lookEmoteTime)) { _lookEmote = _emote; _lookEmoteSeq++; }
            _lookEmoteTime = _emoteTime;
            if (Figures == null) return;
            if (Link == null) Looks.Clear();
            var gone = _dressed.Keys.Where(id => Looks.All(l => l.Player != id)).ToList();
            foreach (var id in gone) { Undress(_dressed[id]); _dressed.Remove(id); }
            foreach (var look in Looks)
            {
                if (look.Player == Me.Value) continue;
                if (!_dressed.TryGetValue(look.Player, out var d)) _dressed[look.Player] = d = new Dressed();
                var body = Figures.Of(new PlayerId(look.Player));
                var figure = body != null && body.Root != null && body.Figure != null ? body.Figure.transform : null;
                var catalog = CosmeticCatalog.Default;
                bool changed = !ReferenceEquals(figure, d.Figure);
                for (int s = 0; s < CosmeticCatalog.SlotCount; s++)
                {
                    var slot = (CosmeticSlot)s;
                    if (slot == CosmeticSlot.BusDecal || slot == CosmeticSlot.BusOrnament) continue;
                    if (LookWire.ItemId(catalog, look, s) != d.Items[s]) changed = true;
                }
                if (changed)
                {
                    Undress(d); d.Figure = figure; d.Body = body;
                    for (int s = 0; s < CosmeticCatalog.SlotCount; s++)
                    {
                        var slot = (CosmeticSlot)s;
                        if (slot == CosmeticSlot.BusDecal || slot == CosmeticSlot.BusOrnament) continue;
                        d.Items[s] = LookWire.ItemId(catalog, look, s);
                        if (d.Items[s] != null && figure != null) Dress(slot, d.Items[s], figure, body, d.Objects);
                    }
                }
                TickOthersEmote(d, look, dt);
            }
        }

        void TickOthersEmote(Dressed d, in PlayerLook look, float dt)
        {
            if (d.Seq != look.EmoteSeq)
            {
                bool first = d.Seq < 0;                  // what they did before we saw them is not replayed
                d.Seq = look.EmoteSeq; StopOthersEmote(d);
                if (!first && look.Emote < CosmeticCatalog.Default.Emotes.Count) { d.Emote = CosmeticCatalog.Default.Emotes[look.Emote]; d.Time = 0f; }
            }
            if (d.Emote == null) return;
            d.Time += dt;
            if (d.Time >= (float)d.Emote.Seconds) { StopOthersEmote(d); return; }
            if (d.Body == null || d.Figure == null) return;
            if (d.Bubble == null)
            {
                if (d.Emote.Id == "emote.cheer") d.Body.Figure.Play(PassengerPose.react_cheer, (float)d.Emote.Seconds - d.Time);
                d.Bubble = new GameObject("Emote").AddComponent<TextMesh>(); d.Bubble.transform.SetParent(d.Body.Root, false);
                d.Bubble.transform.localPosition = new Vector3(0f, 2.35f, 0f);
                d.Bubble.anchor = TextAnchor.MiddleCenter; d.Bubble.alignment = TextAlignment.Center;
                d.Bubble.fontSize = 64; d.Bubble.characterSize = 0.035f; d.Bubble.fontStyle = FontStyle.Bold;
                d.Bubble.font = UiFonts.Current; d.Bubble.GetComponent<MeshRenderer>().sharedMaterial = UiFonts.Current.material;
                d.Bubble.text = _loc.T(d.Emote.NameKey);
            }
            EmoteMotion.Sample(d.Emote.Id, d.Time, (float)d.Emote.Seconds, out var offset, out var euler);
            d.Figure.localPosition += offset; d.Figure.localRotation = Quaternion.Euler(euler);
            if (Camera != null) d.Bubble.transform.rotation = Camera.transform.rotation;
        }

        void StopOthersEmote(Dressed d)
        {
            if (d.Emote != null && d.Figure != null) d.Figure.localRotation = Quaternion.identity;
            if (d.Bubble != null) Destroy(d.Bubble.gameObject);
            d.Emote = null; d.Bubble = null;
        }

        void Undress(Dressed d)
        {
            StopOthersEmote(d);
            foreach (var o in d.Objects) if (o != null) Destroy(o);
            d.Objects.Clear(); Array.Clear(d.Items, 0, d.Items.Length); d.Figure = null; d.Body = null;
        }
    }
}
