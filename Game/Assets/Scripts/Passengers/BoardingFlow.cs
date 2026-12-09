using System;
using System.Collections.Generic;
using TerribleTransit.Contracts;

namespace TerribleTransit.Passengers
{
    public struct BoardingResult
    {
        public int Boarded, Seated, Standing, Refused, WaitingForRamp, PrioritySeated; public float DurationSec; public int FareTotal;
    }

    /// <summary>
    /// Discrete-time boarding model: passengers pass the door, then the conductor takes the fare, then take a seat or stand.
    /// Throughput of each stage scales with that station's efficiency (1.0 manned, 0.6 Clunky Auto). Deterministic. MODEL with ASSUMED times.
    /// </summary>
    public sealed class BoardingFlow
    {
        public const float DoorSecPerPassenger = 0.7f, FareSecPerPassenger = 0.8f, SeatSecPerPassenger = 0.3f, Dt = 0.1f, MaxSimSeconds = 600f;
        public int Seats { get; }
        public int FarePerPassenger { get; }
        public BoardingFlow(int seats, int farePerPassenger = 2)
        {
            if (seats < 0) throw new ArgumentOutOfRangeException(nameof(seats)); if (farePerPassenger < 0) throw new ArgumentOutOfRangeException(nameof(farePerPassenger));
            Seats = seats; FarePerPassenger = farePerPassenger;
        }

        public Result<BoardingResult> Run(int waiting, int capacity, float doorEfficiency, float conductorEfficiency)
        {
            if (waiting < 0 || capacity < 0) return Result<BoardingResult>.Fail(ErrorCode.InvalidArgument, "negative counts");
            if (!(doorEfficiency > 0f) || !(conductorEfficiency > 0f) || doorEfficiency > 1.5f || conductorEfficiency > 1.5f) return Result<BoardingResult>.Fail(ErrorCode.InvalidArgument, "efficiency must be in (0, 1.5]");
            int allowed = Math.Min(waiting, capacity); var r = new BoardingResult { Refused = waiting - allowed };
            float doorProgress = 0, fareProgress = 0, seatProgress = 0; int atDoor = allowed, atFare = 0, atSeat = 0; float t = 0;
            while (r.Boarded < allowed && t < MaxSimSeconds)
            {
                t += Dt;
                if (atDoor > 0) { doorProgress += Dt * doorEfficiency; if (doorProgress >= DoorSecPerPassenger) { doorProgress -= DoorSecPerPassenger; atDoor--; atFare++; } }
                if (atFare > 0) { fareProgress += Dt * conductorEfficiency; if (fareProgress >= FareSecPerPassenger) { fareProgress -= FareSecPerPassenger; atFare--; atSeat++; r.FareTotal += FarePerPassenger; } }
                if (atSeat > 0) { seatProgress += Dt; if (seatProgress >= SeatSecPerPassenger) { seatProgress -= SeatSecPerPassenger; atSeat--; r.Boarded++; if (r.Seated < Seats) r.Seated++; else r.Standing++; } }
            }
            r.DurationSec = t;
            return r.Boarded == allowed ? Result<BoardingResult>.Ok(r) : Result<BoardingResult>.Fail(ErrorCode.Timeout, "boarding did not finish");
        }

        /// <summary>
        /// D04: archetype-aware boarding. Orders the queue in place (stable) by arrival index minus each behaviour's JumpPositions (pushers move up, Sid-types drop back),
        /// holds back passengers who need the ramp while it is not deployed (WaitingForRamp, they do not count as Refused), cuts at capacity, times the rest with Run(),
        /// then assigns seats/standing in boarding order per behaviour (Seated/Standing/PrioritySeated are overwritten with those choices). Sets BoardIndex/Spot/HoldsSeat on agents.
        /// Agent State is not changed (this is a model of the door, PassengerSimulation owns state). prioritySeats is a subset of Seats. Deterministic given rng.
        /// </summary>
        public Result<BoardingResult> RunQueue(List<PassengerAgent> queue, int capacity, float doorEfficiency, float conductorEfficiency, bool rampDeployed, int prioritySeats, DeterministicRng rng)
        {
            if (queue == null || rng == null || capacity < 0 || prioritySeats < 0 || prioritySeats > Seats) return Result<BoardingResult>.Fail(ErrorCode.InvalidArgument, "bad queue arguments");
            for (int i = 0; i < queue.Count; i++) if (queue[i] == null) return Result<BoardingResult>.Fail(ErrorCode.InvalidArgument, "null passenger in queue");
            int normalFree = Seats - prioritySeats, prioFree = prioritySeats;
            var env = PassengerEnvironment.ForBoarding(rampDeployed, normalFree, prioFree);
            for (int i = 0; i < queue.Count; i++) { var a = queue[i]; a.QueueKey = i - PassengerEnvironment.Finite(a.Behaviour.GetBoardingIntent(env).JumpPositions); a.BoardIndex = -1; a.WaitingForRamp = false; a.HoldsSeat = a.HoldsPrioritySeat = a.SeatDenied = false; a.Spot = SpotChoice.None; }
            for (int i = 1; i < queue.Count; i++)                      // stable insertion sort, no allocation
            {
                var x = queue[i]; int j = i - 1;
                while (j >= 0 && queue[j].QueueKey > x.QueueKey) { queue[j + 1] = queue[j]; j--; }
                queue[j + 1] = x;
            }
            int eligible = 0, waiting = 0;
            for (int i = 0; i < queue.Count; i++)
            {
                var a = queue[i];
                if (a.Behaviour.GetBoardingIntent(env).NeedsRamp && !rampDeployed) { a.WaitingForRamp = true; waiting++; }
                else if (eligible < capacity) a.BoardIndex = eligible++;
            }
            var run = Run(eligible, eligible, doorEfficiency, conductorEfficiency);
            if (!run.IsOk) return run;
            var r = run.Value; r.WaitingForRamp = waiting; r.Refused = queue.Count - waiting - eligible; r.Seated = r.Standing = r.PrioritySeated = 0;
            for (int i = 0; i < queue.Count; i++)
            {
                var a = queue[i]; if (a.BoardIndex < 0) continue;
                var envNow = env.WithSeats(normalFree, prioFree);
                a.Spot = PassengerBehaviours.Resolve(a.Behaviour.ChooseSpot(envNow, rng), ref normalFree, ref prioFree, out bool seat, out bool prio);
                a.HoldsSeat = seat; a.HoldsPrioritySeat = prio;
                var intent = a.Behaviour.GetBoardingIntent(envNow); a.SeatDenied = (intent.NeedsSeat || intent.NeedsPrioritySeat) && !seat;
                if (seat) r.Seated++; else r.Standing++;
                if (prio) r.PrioritySeated++;
            }
            return Result<BoardingResult>.Ok(r);
        }
    }
}