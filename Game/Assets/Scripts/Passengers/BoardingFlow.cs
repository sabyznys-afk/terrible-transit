using System;
using TerribleTransit.Contracts;

namespace TerribleTransit.Passengers
{
    public struct BoardingResult
    {
        public int Boarded, Seated, Standing, Refused; public float DurationSec; public int FareTotal;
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
    }
}