using System;
using System.Collections.Generic;
using TerribleTransit.Contracts;

namespace TerribleTransit.Passengers
{
    // EX-P: getting on with a wheelchair, a pram, a bike or a stick: suitable bus, suitable stop, the ramp, the spaces and the priority seats.
    // Host-side and deterministic. Dimensions, times and capacities are PROVISIONAL, ASSUMED values, not a standard and not measured from the models.

    /// <summary>What a bus can carry. <see cref="For"/> gives the assumed fit-out of each type.</summary>
    public sealed class BusAccess
    {
        public bool HasRamp { get; set; }
        /// <summary>A powered ramp needs nobody; a fold-out one needs a crew member at it.</summary>
        public bool PoweredRamp { get; set; }
        public bool LowFloor { get; set; }
        public int WheelchairBays { get; set; }
        public int BikeSpaces { get; set; }
        public int LuggageSpaces { get; set; }

        public static BusAccess For(BusType type)
        {
            switch (type)
            {
                case BusType.CityBus: return new BusAccess { HasRamp = true, PoweredRamp = true, LowFloor = true, WheelchairBays = 1, LuggageSpaces = 3 };
                case BusType.Minibus: return new BusAccess { HasRamp = true, WheelchairBays = 1, LuggageSpaces = 1 };
                case BusType.RegionalCoach: return new BusAccess { HasRamp = true, WheelchairBays = 1, BikeSpaces = 2, LuggageSpaces = 12 };
                case BusType.HighwayCoach: return new BusAccess { HasRamp = true, WheelchairBays = 1, BikeSpaces = 4, LuggageSpaces = 20 };
                default: return new BusAccess { LuggageSpaces = 2 };          // party bus: steps only
            }
        }
    }

    /// <summary>The stop, and how the bus is standing at it.</summary>
    public struct StopAccess
    {
        /// <summary>A raised boarding kerb.</summary>
        public bool RaisedKerb;
        /// <summary>Horizontal gap between door sill and kerb, metres.</summary>
        public float GapM;
        /// <summary>No pavement to put a ramp on.</summary>
        public bool NoPavement;
        public static StopAccess Good => new StopAccess { RaisedKerb = true, GapM = 0.15f };
    }

    public enum AccessVerdict : byte { Ok, NeedsRamp, NeedsHelp, NoRamp, UnsuitableStop, TooFarFromKerb, BayFull, NoBikeSpace, BusTooFull }

    public static class AccessRules
    {
        /// <summary>Largest gap anyone steps or rolls across unaided, and the largest the ramp bridges.</summary>
        public const float StepFreeGapM = 0.25f, RampGapM = 0.9f;

        /// <summary>
        /// Can this rider get on here and now? NeedsRamp: yes, once it is out. NeedsHelp: yes, if a crew member lends a hand.
        /// <paramref name="spaces"/> may be null (spaces not tracked).
        /// </summary>
        public static AccessVerdict Check(RiderProfile rider, BusAccess bus, in StopAccess stop, SpaceLedger spaces, int aboard, int capacity, bool rampDeployed)
        {
            if (rider == null || bus == null) throw new ArgumentNullException(rider == null ? nameof(rider) : nameof(bus));
            if (capacity <= 0 || aboard + rider.Persons > capacity || (float)aboard / capacity > rider.BoardsUpToOccupancy) return AccessVerdict.BusTooFull;
            if (rider.Space == SpaceNeed.Bicycle && (bus.BikeSpaces <= 0 || (spaces != null && spaces.BikesFree <= 0))) return AccessVerdict.NoBikeSpace;
            if (rider.Space == SpaceNeed.Wheelchair && (bus.WheelchairBays <= 0 || (spaces != null && spaces.BaysFreeForWheelchair <= 0))) return AccessVerdict.BayFull;
            if (rider.Space == SpaceNeed.Pram && spaces != null && spaces.BaysFree <= 0) return AccessVerdict.BayFull;
            if (rider.StepFree == StepFreeNeed.None) return AccessVerdict.Ok;

            bool level = bus.LowFloor && stop.RaisedKerb && stop.GapM <= StepFreeGapM;
            if (level && rider.StepFree == StepFreeNeed.Assisted) return AccessVerdict.Ok;
            if (bus.HasRamp && !stop.NoPavement && stop.GapM <= RampGapM) return rampDeployed ? AccessVerdict.Ok : AccessVerdict.NeedsRamp;
            if (rider.StepFree == StepFreeNeed.Assisted) return stop.GapM <= RampGapM ? AccessVerdict.NeedsHelp : AccessVerdict.TooFarFromKerb;
            return !bus.HasRamp ? AccessVerdict.NoRamp : stop.NoPavement ? AccessVerdict.UnsuitableStop : AccessVerdict.TooFarFromKerb;
        }

        /// <summary>Line for a stranded rider or the crew prompt; null when nothing is wrong.</summary>
        public static string Key(AccessVerdict v) => v == AccessVerdict.Ok ? null : "passengers.access." + v.ToString().ToLowerInvariant();
    }

    public enum RampState : byte { Stowed, Deploying, Deployed, Stowing }

    /// <summary>
    /// The ramp as a thing that takes time. The crew asks for it, it moves while the bus stands, and the bus must not leave until it is in.
    /// Feed <see cref="WorldValue"/> into the world key bus.ramp_deployed, which the passenger simulation reads.
    /// </summary>
    public sealed class RampController
    {
        public const float PoweredSec = 6f, ManualSec = 10f, StillMps = 0.1f;
        readonly BusAccess _bus;
        public RampState State { get; private set; } = RampState.Stowed;
        /// <summary>0 = stowed, 1 = out.</summary>
        public float Extent { get; private set; }
        public bool Deployed => State == RampState.Deployed;
        public bool SafeToMove => State == RampState.Stowed;
        public float WorldValue => Deployed ? 1f : 0f;

        public RampController(BusAccess bus) { _bus = bus ?? throw new ArgumentNullException(nameof(bus)); }

        public Result Deploy(float speedMps)
        {
            if (!_bus.HasRamp) return Result.Fail(ErrorCode.Unsupported, "no ramp on this bus");
            if (!(Math.Abs(speedMps) <= StillMps)) return Result.Fail(ErrorCode.InvalidState, "bus is moving");
            if (State == RampState.Stowed || State == RampState.Stowing) State = RampState.Deploying;
            return Result.Ok;
        }

        public void Stow() { if (State == RampState.Deploying || State == RampState.Deployed) State = RampState.Stowing; }

        /// <param name="crewAtRamp">Somebody is working a fold-out ramp. A powered one ignores this.</param>
        public void Tick(float dt, bool crewAtRamp)
        {
            if (!(dt > 0f) || float.IsInfinity(dt) || (!_bus.PoweredRamp && !crewAtRamp)) return;
            float step = dt / (_bus.PoweredRamp ? PoweredSec : ManualSec);
            if (State == RampState.Deploying) { Extent = Math.Min(1f, Extent + step); if (Extent >= 1f) State = RampState.Deployed; }
            else if (State == RampState.Stowing) { Extent = Math.Max(0f, Extent - step); if (Extent <= 0f) State = RampState.Stowed; }
        }
    }

    /// <summary>
    /// Wheelchair bays, bike racks and luggage racks. Prams share the bays and give way to wheelchairs.
    /// Luggage past the rack is carried: allowed, and it takes standing room.
    /// </summary>
    public sealed class SpaceLedger
    {
        readonly int _bays, _bikes, _luggage;
        readonly List<int> _wheelchairs = new List<int>(), _prams = new List<int>(), _cycles = new List<int>(), _cases = new List<int>();

        public SpaceLedger(BusAccess bus) { if (bus == null) throw new ArgumentNullException(nameof(bus)); _bays = bus.WheelchairBays; _bikes = bus.BikeSpaces; _luggage = bus.LuggageSpaces; }

        public int BaysFree => Math.Max(0, _bays - _wheelchairs.Count - _prams.Count);
        /// <summary>Bays a wheelchair can have: a pram in one folds and moves.</summary>
        public int BaysFreeForWheelchair => Math.Max(0, _bays - _wheelchairs.Count);
        public int BikesFree => Math.Max(0, _bikes - _cycles.Count);
        /// <summary>Cases in the aisle for want of rack room.</summary>
        public int LooseLuggage => Math.Max(0, _cases.Count - _luggage);

        /// <summary>Claims the room a rider needs. displacedPram: the rider who now has to fold their pram, or -1.</summary>
        public Result Reserve(int riderId, SpaceNeed need, out int displacedPram)
        {
            displacedPram = -1;
            if (Holds(riderId)) return Result.Fail(ErrorCode.Duplicate, "rider " + riderId);
            switch (need)
            {
                case SpaceNeed.Wheelchair:
                    if (BaysFreeForWheelchair <= 0) return Result.Fail(ErrorCode.Denied, "no wheelchair bay");
                    if (BaysFree <= 0) { displacedPram = _prams[_prams.Count - 1]; _prams.RemoveAt(_prams.Count - 1); }
                    _wheelchairs.Add(riderId); break;
                case SpaceNeed.Pram: if (BaysFree <= 0) return Result.Fail(ErrorCode.Denied, "bay taken"); _prams.Add(riderId); break;
                case SpaceNeed.Bicycle: if (BikesFree <= 0) return Result.Fail(ErrorCode.Denied, "no bike space"); _cycles.Add(riderId); break;
                case SpaceNeed.Luggage: _cases.Add(riderId); break;
            }
            return Result.Ok;
        }

        bool Holds(int id) => _wheelchairs.Contains(id) || _prams.Contains(id) || _cycles.Contains(id) || _cases.Contains(id);

        /// <summary>The rider got off. Safe for anyone.</summary>
        public void Release(int riderId) { _wheelchairs.Remove(riderId); _prams.Remove(riderId); _cycles.Remove(riderId); _cases.Remove(riderId); }
    }

    public enum YieldOutcome : byte { NotNeeded, NoSeatToAskFor, Yielded, Refused }

    /// <summary>
    /// Priority seats: somebody entitled is left standing while somebody who is not sits in one.
    /// They may get up unasked (courtesy) or when the crew asks (twice as likely).
    /// </summary>
    public static class PrioritySeating
    {
        public const float ThanksMoodBoost = 0.2f, MovedMoodCost = 0.08f;         // PROVISIONAL

        public static YieldOutcome TryMakeRoom(PassengerSimulation sim, int riderId, bool crewAsks, DeterministicRng rng, out int occupantId)
        {
            occupantId = -1;
            if (sim == null || rng == null) return YieldOutcome.NotNeeded;
            PassengerAgent rider = null;
            foreach (var a in sim.Agents) if (a.Id == riderId) rider = a;
            if (rider == null || !Aboard(rider) || rider.HoldsPrioritySeat || !Entitled(rider)) return YieldOutcome.NotNeeded;

            PassengerAgent sitter = null;
            foreach (var a in sim.Agents)          // the most obliging of those with no claim to the seat
                if (a != rider && Aboard(a) && a.HoldsPrioritySeat && !Entitled(a) && (sitter == null || Courtesy(a) > Courtesy(sitter))) sitter = a;
            if (sitter == null) return YieldOutcome.NoSeatToAskFor;
            occupantId = sitter.Id;
            float chance = Courtesy(sitter) * (crewAsks ? 2f : 1f);
            if (rng.NextFloat() >= chance) return YieldOutcome.Refused;

            // the two swap places, so the simulation's seat counts still hold
            bool riderSat = rider.HoldsSeat; var riderSpot = rider.Spot;
            rider.HoldsSeat = rider.HoldsPrioritySeat = true; rider.Spot = SpotChoice.PrioritySeat; rider.SeatDenied = false;
            sitter.HoldsPrioritySeat = false; sitter.HoldsSeat = riderSat; sitter.Spot = riderSat ? riderSpot : SpotChoice.StandMid;
            if (rider.State == PassengerState.Standing) rider.State = PassengerState.Seated;
            if (sitter.State == PassengerState.Seated && !riderSat) sitter.State = PassengerState.Standing;
            sim.AdjustMood(rider.Id, ThanksMoodBoost); sim.AdjustMood(sitter.Id, -MovedMoodCost);
            return YieldOutcome.Yielded;
        }

        static bool Aboard(PassengerAgent a) => a.State != PassengerState.Alighted && a.State != PassengerState.Boarding;
        static bool Entitled(PassengerAgent a) => RiderBehaviour.TryProfile(a, out var p) ? p.PriorityEntitled : a.Behaviour.GetBoardingIntent(PassengerEnvironment.ForBoarding(true, 0, 0)).NeedsPrioritySeat;
        static float Courtesy(PassengerAgent a) => RiderBehaviour.TryProfile(a, out var p) ? p.Courtesy : 0.4f;
    }
}
