using System;
using System.Collections.Generic;
using TerribleTransit.Contracts;

namespace TerribleTransit.Passengers
{
    public enum NightKind : byte { Aggressive = 0, Intoxicated = 1, Robbery = 2, Medical = 3 }
    /// <summary>What is behind an intoxicated passenger. Most of them are no danger to anybody.</summary>
    public enum NightScenario : byte { None = 0, Confused = 1, Unsteady = 2, Unwell = 3, Refusing = 4 }
    public enum NightAction : byte { Calm = 0, Dispatch = 1, Police = 2, Ambulance = 3, Secure = 4, Protect = 5, Pay = 6 }
    public enum NightEnding : byte { None = 0, Calmed = 1, Police = 2, Ambulance = 3, Paid = 4, Harm = 5, Unanswered = 6, Unfinished = 7 }
    [Flags] public enum NightFlags : byte { None = 0, Dispatched = 1, Police = 2, Ambulance = 4, Secured = 8, Paid = 16, Fallen = 32 }
    [Flags] public enum NightOutcome : byte { None = 0, Resolved = 1, PassengerHurt = 2, VehicleDamaged = 4, PoliceCalled = 8, AmbulanceCalled = 16, Delayed = 32, MoneyLost = 64 }

    public struct NightContext
    {
        /// <summary>The bus stands.</summary>
        public bool Stopped;
        /// <summary>It stands at a stop, where the services find it sooner.</summary>
        public bool AtStop;
        /// <summary>What the riders feel, m/s2.</summary>
        public float Jolt;
    }

    /// <summary>Who is asking: it decides which answers are open to them.</summary>
    public struct NightActor
    {
        public bool Radio;      // driver, navigator or supervisor seat, or alone on the bus
        public bool Driver;
        public bool Near;       // on foot and within reach of the passenger
        public bool OnFoot;     // on the cabin floor
    }

    /// <summary>
    /// DR-0034: one serious thing on a night bus, a state machine the crew can read and answer. Nothing is rolled once it has started:
    /// how it ends follows from what the crew does, when, and how the bus is driven. Separate from <see cref="IncidentBoard"/>, so the
    /// level balance simulation never sees it. Words and violence stay verbal or off screen. All numbers are PROVISIONAL.
    /// </summary>
    public sealed class NightIncident
    {
        public const float TalkSeconds = 4f, GuardSeconds = 20f, EaseSeconds = 12f, PoliceSeconds = 30f, AmbulanceSeconds = 40f,
            PoliceCallsAmbulanceSeconds = 20f, DispatchSaves = 8f, AtStopSpeedup = 1.5f, DelayCountsSeconds = 20f, JoltFelt = 1.2f;
        public const int RobberyCash = 60, ReputationGood = 5, ReputationUnanswered = -5, ReputationHurt = -10;

        public NightKind Kind { get; }
        public NightScenario Scenario { get; }
        public int PassengerId { get; }
        /// <summary>0 settled, 1 it happens.</summary>
        public float Level { get; private set; }
        public float Age { get; private set; }
        /// <summary>Seconds the bus has stood while this was going on.</summary>
        public float Waited { get; private set; }
        public float TalkLeft { get; private set; }
        public float GuardLeft { get; private set; }
        /// <summary>Seconds until they are there; 0 they wait for the bus to stop; -1 not coming.</summary>
        public float PoliceLeft { get; private set; } = -1f;
        public float AmbulanceLeft { get; private set; } = -1f;
        public NightFlags Flags { get; private set; }
        public NightOutcome Outcome { get; private set; }
        public NightEnding Ending { get; private set; }
        public bool Over => Ending != NightEnding.None;
        /// <summary>Answers the crew has given.</summary>
        public int Responses { get; private set; }
        float _ease;

        public NightIncident(NightKind kind, NightScenario scenario, int passengerId)
        {
            Kind = kind; Scenario = kind != NightKind.Intoxicated ? NightScenario.None : scenario == NightScenario.None ? NightScenario.Confused : scenario;
            PassengerId = passengerId; Level = StartLevel(Kind, Scenario);
        }

        static float StartLevel(NightKind k, NightScenario s)
        {
            switch (k)
            {
                case NightKind.Aggressive: return 0.35f;
                case NightKind.Robbery: return 0.4f;
                case NightKind.Medical: return 0.3f;
                default: return s == NightScenario.Confused || s == NightScenario.Refusing ? 0.2f : 0.3f;
            }
        }

        // ------------------------------------------------------------ the checkpoint

        const byte SaveVersion = 1;

        /// <summary>Everything it needs to go on where it was, on whoever finishes the shift (the checkpoint, DR-0034).</summary>
        public byte[] Save()
        {
            var stream = new System.IO.MemoryStream();
            using (var w = new System.IO.BinaryWriter(stream))
            {
                w.Write(SaveVersion); w.Write((byte)Kind); w.Write((byte)Scenario); w.Write(PassengerId);
                w.Write(Level); w.Write(Age); w.Write(Waited); w.Write(TalkLeft); w.Write(GuardLeft); w.Write(PoliceLeft); w.Write(AmbulanceLeft); w.Write(_ease);
                w.Write((byte)Flags); w.Write((byte)Outcome); w.Write((byte)Ending); w.Write(Responses);
            }
            return stream.ToArray();
        }

        /// <summary>False, and no incident, when the bytes are not one saved by <see cref="Save"/>.</summary>
        public static bool TryLoad(byte[] data, out NightIncident incident)
        {
            incident = null;
            if (data == null) return false;
            try
            {
                using (var r = new System.IO.BinaryReader(new System.IO.MemoryStream(data)))
                {
                    if (r.ReadByte() != SaveVersion) return false;
                    byte kind = r.ReadByte(), scenario = r.ReadByte();
                    if (kind > (byte)NightKind.Medical || scenario > (byte)NightScenario.Refusing) return false;
                    var i = new NightIncident((NightKind)kind, (NightScenario)scenario, r.ReadInt32());
                    var n = new float[8];
                    for (int k = 0; k < n.Length; k++) { n[k] = r.ReadSingle(); if (float.IsNaN(n[k]) || float.IsInfinity(n[k])) return false; }
                    i.Level = n[0]; i.Age = n[1]; i.Waited = n[2]; i.TalkLeft = n[3]; i.GuardLeft = n[4]; i.PoliceLeft = n[5]; i.AmbulanceLeft = n[6]; i._ease = n[7];
                    byte flags = r.ReadByte(), outcome = r.ReadByte(), ending = r.ReadByte();
                    if (flags > 63 || outcome > 127 || ending > (byte)NightEnding.Unfinished) return false;
                    i.Flags = (NightFlags)flags; i.Outcome = (NightOutcome)outcome; i.Ending = (NightEnding)ending; i.Responses = r.ReadInt32();
                    if (r.BaseStream.Position != r.BaseStream.Length) return false;
                    incident = i;
                    return true;
                }
            }
            catch (System.IO.IOException) { return false; }
        }

        /// <summary>A body in trouble, not a temper: talking does not fix it.</summary>
        public static bool IsMedical(NightKind kind, NightScenario scenario, NightFlags flags) =>
            kind == NightKind.Medical || scenario == NightScenario.Unwell || (flags & NightFlags.Fallen) != 0;

        /// <summary>Whether an answer makes sense now, whoever gives it. The same rule on the host and on a client's screen.</summary>
        public static bool Offered(NightKind kind, NightFlags flags, bool talking, bool guarded, bool stopped, NightAction action)
        {
            switch (action)
            {
                case NightAction.Calm: return !talking;
                case NightAction.Dispatch: return (flags & NightFlags.Dispatched) == 0;
                case NightAction.Police: return (flags & NightFlags.Police) == 0;
                case NightAction.Ambulance: return (flags & NightFlags.Ambulance) == 0;
                case NightAction.Secure: return stopped && (flags & NightFlags.Secured) == 0;
                case NightAction.Protect: return !guarded;
                case NightAction.Pay: return kind == NightKind.Robbery && (flags & NightFlags.Paid) == 0;
                default: return false;
            }
        }

        /// <summary>Whether this crew member can be the one to do it.</summary>
        public static bool MayDo(NightAction action, in NightActor who)
        {
            switch (action)
            {
                case NightAction.Calm: return who.Near;
                case NightAction.Dispatch:
                case NightAction.Police:
                case NightAction.Ambulance: return who.Radio;
                case NightAction.Secure: return who.Driver;
                case NightAction.Protect: return who.OnFoot;
                case NightAction.Pay: return who.Near || who.Driver;
                default: return false;
            }
        }

        public bool Do(NightAction action, in NightContext c)
        {
            if (Over || !Offered(Kind, Flags, TalkLeft > 0f, GuardLeft > 0f, c.Stopped, action)) return false;
            Responses++;
            float saves = (Flags & NightFlags.Dispatched) != 0 ? DispatchSaves : 0f;
            switch (action)
            {
                case NightAction.Calm: TalkLeft = TalkSeconds; break;
                case NightAction.Dispatch:
                    Flags |= NightFlags.Dispatched;
                    if (PoliceLeft > 0f) PoliceLeft = Math.Max(0f, PoliceLeft - DispatchSaves);
                    if (AmbulanceLeft > 0f) AmbulanceLeft = Math.Max(0f, AmbulanceLeft - DispatchSaves);
                    break;
                case NightAction.Police: Flags |= NightFlags.Police; PoliceLeft = PoliceSeconds - saves; break;
                case NightAction.Ambulance: Flags |= NightFlags.Ambulance; AmbulanceLeft = AmbulanceSeconds - saves; break;
                case NightAction.Secure:
                    Flags |= NightFlags.Secured;
                    if (Kind == NightKind.Robbery && (Flags & NightFlags.Paid) == 0) Level = Math.Min(0.95f, Level + 0.25f);   // shut in with it
                    break;
                case NightAction.Protect: GuardLeft = GuardSeconds; break;
                case NightAction.Pay: Flags |= NightFlags.Paid; Level = 0.2f; break;
            }
            return true;
        }

        public void Step(float dt, in NightContext c)
        {
            if (Over || !(dt > 0f) || float.IsInfinity(dt)) return;
            Age += dt;
            if (c.Stopped) Waited += dt;
            bool medical = IsMedical(Kind, Scenario, Flags);

            if (TalkLeft > 0f)
            {
                TalkLeft -= dt;
                if (TalkLeft <= 0f) { TalkLeft = 0f; Talked(medical); }
            }
            else if ((Flags & NightFlags.Paid) == 0)
            {
                float rise = Rise();
                if (medical && !c.Stopped) rise += 0.004f;
                if (_ease > 0f) rise *= 0.5f;
                if ((Flags & NightFlags.Dispatched) != 0) rise *= 0.75f;
                if ((Flags & NightFlags.Secured) != 0 && Kind != NightKind.Robbery) rise *= 0.6f;
                Level += rise * dt;
            }
            if ((Flags & NightFlags.Paid) == 0 && !c.Stopped && c.Jolt > JoltFelt) Level += (c.Jolt - JoltFelt) * JoltRate() * dt;
            _ease = Math.Max(0f, _ease - dt);
            GuardLeft = Math.Max(0f, GuardLeft - dt);

            float hurry = c.AtStop ? AtStopSpeedup : 1f;
            if (PoliceLeft >= 0f)
            {
                PoliceLeft = Math.Max(0f, PoliceLeft - dt * hurry);
                if (PoliceLeft == 0f && c.Stopped) PoliceArrive();
            }
            if (!Over && AmbulanceLeft >= 0f)
            {
                AmbulanceLeft = Math.Max(0f, AmbulanceLeft - dt * hurry);
                if (AmbulanceLeft == 0f && c.Stopped) AmbulanceArrive();
            }
            if (Over) return;
            if ((Flags & NightFlags.Paid) != 0) { if (c.Stopped) End(NightEnding.Paid); return; }
            // somebody who would not leave agrees, and gets off when the bus stands
            if (!medical && Kind != NightKind.Robbery && Level <= 0.05f && (Scenario != NightScenario.Refusing || c.Stopped)) { End(NightEnding.Calmed); return; }
            if (Level >= 1f) Peak();
        }

        float Rise()
        {
            if ((Flags & NightFlags.Fallen) != 0) return 0.012f;
            switch (Kind)
            {
                case NightKind.Aggressive: return 0.012f;
                case NightKind.Robbery: return 0.010f;
                case NightKind.Medical: return 0.010f;
                default:
                    return Scenario == NightScenario.Unwell ? 0.012f : Scenario == NightScenario.Unsteady ? 0.008f : 0.006f;
            }
        }

        // rough driving: whoever is on their feet and unsteady feels it most
        float JoltRate()
        {
            if (Scenario == NightScenario.Unsteady && (Flags & NightFlags.Fallen) == 0) return GuardLeft > 0f ? 0f : 0.15f;
            if (Kind == NightKind.Robbery) return 0.08f;
            return IsMedical(Kind, Scenario, Flags) ? 0.03f : 0.02f;
        }

        void Talked(bool medical)
        {
            if (medical) { _ease = EaseSeconds; return; }
            float gain = Kind == NightKind.Aggressive ? 0.2f : Kind == NightKind.Robbery ? 0.15f
                : Scenario == NightScenario.Unsteady ? 0.3f : Scenario == NightScenario.Refusing ? 0.12f : 0.2f;
            // money is not talked away: it only buys time
            Level = Math.Max(Kind == NightKind.Robbery ? 0.2f : 0f, Level - gain);
        }

        void PoliceArrive()
        {
            PoliceLeft = -1f;
            if (!IsMedical(Kind, Scenario, Flags)) { End(NightEnding.Police); return; }
            // police do not treat anybody: they call for who does
            if ((Flags & NightFlags.Ambulance) == 0) { Flags |= NightFlags.Ambulance; AmbulanceLeft = PoliceCallsAmbulanceSeconds; }
        }

        void AmbulanceArrive()
        {
            AmbulanceLeft = -1f;
            if (IsMedical(Kind, Scenario, Flags) || Scenario == NightScenario.Confused || Scenario == NightScenario.Unsteady) End(NightEnding.Ambulance);
        }

        void Peak()
        {
            bool guarded = GuardLeft > 0f;
            if (IsMedical(Kind, Scenario, Flags)) { Outcome |= NightOutcome.PassengerHurt; End(NightEnding.Harm); return; }
            switch (Kind)
            {
                case NightKind.Aggressive:
                    if (!guarded) Outcome |= NightOutcome.PassengerHurt;
                    if ((Flags & NightFlags.Secured) == 0) Outcome |= NightOutcome.VehicleDamaged;
                    End(NightEnding.Harm); return;
                case NightKind.Robbery:
                    if (!guarded) Outcome |= NightOutcome.PassengerHurt;
                    Outcome |= NightOutcome.VehicleDamaged | NightOutcome.MoneyLost;
                    End(NightEnding.Harm); return;
            }
            if (Scenario == NightScenario.Unsteady)
            {
                if (guarded) { Level = 0.6f; return; }          // caught
                Flags |= NightFlags.Fallen; Outcome |= NightOutcome.PassengerHurt; Level = 0.5f; _ease = 0f;
                return;
            }
            if (Scenario == NightScenario.Refusing) Outcome |= NightOutcome.Delayed;
            End(NightEnding.Unanswered);
        }

        /// <summary>The shift is over or the passenger is gone before anything ended it.</summary>
        public void Close() { if (!Over) End(Responses == 0 ? NightEnding.Unanswered : NightEnding.Unfinished); }

        void End(NightEnding ending)
        {
            Ending = ending; TalkLeft = 0f;
            if (ending == NightEnding.Calmed || ending == NightEnding.Police || ending == NightEnding.Ambulance || ending == NightEnding.Paid) Outcome |= NightOutcome.Resolved;
            if (ending == NightEnding.Paid) Outcome |= NightOutcome.MoneyLost;
            if (Waited > DelayCountsSeconds) Outcome |= NightOutcome.Delayed;
            if ((Flags & NightFlags.Police) != 0) Outcome |= NightOutcome.PoliceCalled;
            if ((Flags & NightFlags.Ambulance) != 0) Outcome |= NightOutcome.AmbulanceCalled;
        }

        /// <summary>What the company's name gains or loses by how it ended.</summary>
        public int ReputationChange => !Over ? 0
            : (Outcome & NightOutcome.PassengerHurt) != 0 ? ReputationHurt
            : Ending == NightEnding.Unanswered ? ReputationUnanswered
            : (Outcome & NightOutcome.Resolved) != 0 && Ending != NightEnding.Paid ? ReputationGood : 0;
    }

    /// <summary>
    /// Whether this shift has a serious incident, which and when: decided once from the shift's seed. Night only, and at most one.
    /// </summary>
    public sealed class NightPlanner
    {
        public const float Chance = 0.5f, EarliestSeconds = 40f, LatestSeconds = 150f;       // PROVISIONAL
        public bool Planned { get; }
        public float At { get; }
        public NightKind Kind { get; }
        public NightScenario Scenario { get; }
        readonly ulong _who;
        float _age; bool _done;

        public NightPlanner(int shiftSeed, bool night)
        {
            var rng = DeterministicRng.FromShiftSeed(shiftSeed, "night-incidents");
            Planned = rng.NextFloat() < Chance && night;
            At = EarliestSeconds + (LatestSeconds - EarliestSeconds) * rng.NextFloat();
            float k = rng.NextFloat();
            Kind = k < 0.4f ? NightKind.Intoxicated : k < 0.7f ? NightKind.Aggressive : k < 0.9f ? NightKind.Medical : NightKind.Robbery;
            float s = rng.NextFloat();
            Scenario = Kind != NightKind.Intoxicated ? NightScenario.None
                : s < 0.35f ? NightScenario.Confused : s < 0.6f ? NightScenario.Unsteady : s < 0.75f ? NightScenario.Unwell : NightScenario.Refusing;
            _who = rng.NextUInt64();
        }

        /// <summary>The incident, the one time it is due and somebody is aboard; null otherwise.</summary>
        public NightIncident Step(float dt, IReadOnlyList<int> aboard)
        {
            if (!Planned || _done || !(dt > 0f)) return null;
            _age += dt;
            if (_age < At || aboard == null || aboard.Count == 0) return null;
            _done = true;
            return new NightIncident(Kind, Scenario, aboard[(int)(_who % (ulong)aboard.Count)]);
        }
    }
}
