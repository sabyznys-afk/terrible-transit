using System;
using System.Collections.Generic;
using TerribleTransit.Contracts;
using TerribleTransit.Crew;
using TerribleTransit.Economy;
using TerribleTransit.Stations;
using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>
    /// Fuel that costs money, is burned, and is put in by hand (DR-0033). Numbers: <see cref="FuelTable"/> (all modelled).
    /// Only a shift started from the depot buys its fuel; the demo, automated runs, simulators and shifts that skip the depot keep
    /// the free full tank. The host owns the tank, the pump, the money and the ledger.
    /// </summary>
    public sealed partial class DemoGame
    {
        public const string FuelField = "fuel", LedgerField = "ledger";
        public const byte PumpCode = 1, InletCode = 2;
        /// <summary>The hose, measured flat from the pump; walking further hangs the nozzle back up.</summary>
        public const float HoseMetres = 5.5f;
        const float AtStartMetres = 8f, AtStopMetres = 14f, FuelSaveSeconds = 10f;

        public FuelTanks Tanks { get; private set; } = new FuelTanks();
        public CompanyLedger Ledger { get; private set; } = new CompanyLedger();
        public FuelState Fuel { get; private set; } = new FuelState();

        readonly FuelTill _till = new FuelTill();
        bool _fuelFromDepot;
        string _fuelBus, _pumpKey;
        readonly Vector3[] _pumpWorld = new Vector3[2];
        readonly Quaternion[] _pumpFacing = new Quaternion[2];
        bool _stopPump;
        float _stopPumpM, _emptyFor, _fuelSaveIn;
        bool _lowSaid, _emptySaid, _doorShutSaid;

        /// <summary>The nozzle is off the pump: the bus does not move.</summary>
        public bool NozzleOut => Fuel.Nozzle != NozzleState.Holstered;

        float FuelWallX => CrewWorld.Layout.halfWidth + CrewWorld.Tuning.WallThickness;
        /// <summary>The filler on the kerb side of the bus, near the back (bus-local).</summary>
        public Vector3 FuelInletLocal => new Vector3(FuelWallX, CrewWorld.Layout.floorY + 0.45f, -0.62f * CrewWorld.Layout.halfLength);
        // just past the outer edge of the walkable strip: within reach from it, never in anybody's way
        Vector3 PumpHomeLocal => new Vector3(FuelWallX + CrewWorld.Tuning.KerbDepth + 0.35f, 0f, FuelInletLocal.z + 1.6f);

        Transform FuelFrame => Replica || Bus == null ? BusVisual : Bus.transform;
        /// <summary>A pump (1 or 2) as the bus sees it now.</summary>
        public Vector3 FuelPumpLocal(int point) => FuelFrame.InverseTransformPoint(_pumpWorld[Mathf.Clamp(point, 1, 2) - 1]);
        public Vector3 FuelPumpWorld(int point) => _pumpWorld[Mathf.Clamp(point, 1, 2) - 1];
        int PumpShown => Fuel.Point == 2 ? 2 : 1;

        FuelSpec FuelSpecNow
        {
            get
            {
                var bus = DepotCatalog.AllBuses[ShiftBus];
                return bus.Fleet != null ? new FuelSpec(bus.Fleet.TankLitres, bus.Fleet.FuelFactor, bus.Fleet.EmptyKg) : FuelTable.Of(bus.Type);
            }
        }
        float UpgradeFuelFactor => Shift != null ? Shift.Mechanic.FuelFactor : 1f;

        // ------------------------------------------------------------ the shift's life

        // SpawnBus, before the old bus is thrown away: what was in its tank goes into the books
        void FuelBeforeRespawn()
        {
            if (_fuelBus != null) { SyncTank(); SaveCompany(); }
            _fuelBus = null;
        }

        // SpawnBus, at the end (also a new leg of a level, a restart, a client's own bus)
        void FuelAfterSpawn()
        {
            Fuel = new FuelState(); _till.Reset(); _pumpKey = null;
            _emptyFor = 0f; _fuelSaveIn = FuelSaveSeconds; _lowSaid = _emptySaid = _doorShutSaid = false; _fuelSeen = 0; _fuelHeard = false; _nozzleSeen = NozzleState.Holstered;
            RegisterServicePoints();
            _pumpWorld[0] = Bus.transform.TransformPoint(PumpHomeLocal); _pumpFacing[0] = Bus.transform.rotation;
            // the second pump stands at the middle stop of the line, where a bus stopped on the mark has it at the same place
            _stopPump = !Roaming && _stopDistances != null && _stopDistances.Count >= 3;
            if (_stopPump)
            {
                _stopPumpM = _stopDistances[_stopDistances.Count / 2];
                var home = PumpHomeLocal;
                _pumpWorld[1] = RouteScenery.Point(_route, _stopPumpM + home.z, RouteScenery.LaneOffsetM + home.x, 0.05f, out _pumpFacing[1]);
            }
            if (_fuelFromDepot && !DemoMode) ArmFuel();
        }

        void ArmFuel()
        {
            _fuelBus = DepotCatalog.AllBuses[ShiftBus].Id;
            var mechanic = Shift.Mechanic;
            mechanic.MeteredFuel = true; mechanic.LowFuelAt = FuelTable.StarvePercent;
            mechanic.SetFuel(Tanks.Get(_fuelBus, FuelTable.StartPercent));
            Fuel.Metered = true;
            _pumpKey = "f" + Guid.NewGuid().ToString("N").Substring(0, 12);
            FillFuelState(0f);
        }

        // BoardFromDepot: this is a played shift, fuel is bought from here on (restarts and legs included)
        void FuelFromDepot()
        {
            _fuelFromDepot = true;
            if (!DemoMode) ArmFuel();
        }

        /// <summary>Back in the depot: the tank is written down and the next shift says for itself whether it buys fuel.</summary>
        public void LeaveFuelRun()
        {
            FuelBeforeRespawn();
            _fuelFromDepot = false;
        }

        // ------------------------------------------------------------ books

        void SyncTank()
        {
            if (_fuelBus != null && Shift != null && !Replica) Tanks.Set(_fuelBus, Shift.Mechanic.Fuel);
        }

        void SaveFuel() { if (_fuelBus != null) SaveCompany(); }

        // LoadWallet
        void LoadFuelBooks()
        {
            Tanks = FuelTanks.TryParse(Storage.Get(FuelField), out var tanks) ? tanks : new FuelTanks();
            Ledger = CompanyLedger.TryParse(Storage.Get(LedgerField), out var ledger) ? ledger : new CompanyLedger();
        }

        // WalletFields: money, tank and ledger are written in one file, so they cannot disagree
        void AddFuelFields(Dictionary<string, string> fields)
        {
            SyncTank();
            fields[FuelField] = Tanks.Write();
            fields[LedgerField] = Ledger.Write();
        }

        /// <summary>Write what the cash did since <paramref name="cashBefore"/> into the ledger.</summary>
        void NoteCash(LedgerKind kind, double cashBefore, string key = "")
        {
            double change = Economy.Get(Currency.Cash) - cashBefore;
            Ledger.Add(kind, (int)Math.Round(change), key);
        }

        // ------------------------------------------------------------ the service points

        void AddFuelPoints()
        {
            AddServicePoint(new ServicePoint { Code = PumpCode, At = () => FuelPumpLocal(PumpShown), Prompt = PumpPrompt, Complete = UsePump });
            AddServicePoint(new ServicePoint { Code = InletCode, At = () => FuelInletLocal, Prompt = InletPrompt, Complete = UseInlet });
        }

        string PumpPrompt(PlayerId who)
        {
            if (!Fuel.Metered) return null;
            if (Fuel.Nozzle == NozzleState.Holstered) return Fuel.Point == 0 ? null : Fuel.Percent >= 99.5f ? "fuel.prompt.full" : "fuel.prompt.take";
            if (Fuel.Nozzle == NozzleState.Held) return Fuel.Holder == who.Value ? "fuel.prompt.hang_up" : null;
            return Fuel.Pumping ? "fuel.prompt.stop" : Fuel.Money < 1 ? "fuel.prompt.no_money" : Fuel.Percent >= 99.5f ? "fuel.prompt.full" : "fuel.prompt.start";
        }

        string InletPrompt(PlayerId who)
        {
            if (!Fuel.Metered) return null;
            if (Fuel.Nozzle == NozzleState.Held) return Fuel.Holder == who.Value ? "fuel.prompt.attach" : null;
            if (Fuel.Nozzle == NozzleState.Inserted) return Fuel.Pumping ? "fuel.prompt.stop" : "fuel.prompt.detach";
            return null;
        }

        void UsePump(PlayerId who)
        {
            switch (Fuel.Nozzle)
            {
                case NozzleState.Holstered:
                    if (Fuel.Point == 0 || Shift.Mechanic.Fuel >= 99.5f) return;
                    Fuel.Nozzle = NozzleState.Held; Fuel.Holder = who.Value;
                    break;
                case NozzleState.Held: HangUp(); break;
                default:
                    if (Fuel.Pumping) StopPump();
                    else if (Shift.Mechanic.Fuel >= 99.5f) Raise(FuelEvent.Full);
                    else if (Economy.Get(Currency.Cash) < 1) Raise(FuelEvent.NoMoney);
                    else Fuel.Pumping = true;
                    break;
            }
            FillFuelState(0f);
        }

        void UseInlet(PlayerId who)
        {
            if (Fuel.Nozzle == NozzleState.Held && Fuel.Holder == who.Value) { Fuel.Nozzle = NozzleState.Inserted; Fuel.Holder = 0; }
            else if (Fuel.Nozzle == NozzleState.Inserted)
            {
                if (Fuel.Pumping) StopPump();
                else { Fuel.Nozzle = NozzleState.Held; Fuel.Holder = who.Value; }
            }
            FillFuelState(0f);
        }

        void HangUp() { StopPump(); Fuel.Nozzle = NozzleState.Holstered; Fuel.Holder = 0; _doorShutSaid = false; }

        void StopPump()
        {
            if (!Fuel.Pumping) return;
            Fuel.Pumping = false;
            var spec = FuelSpecNow;
            float room = (100f - Shift.Mechanic.Fuel) / 100f * spec.TankLitres;
            Shift.Mechanic.SetFuel(Shift.Mechanic.Fuel + _till.Drain(room) / spec.TankLitres * 100f);
            SaveFuel();
        }

        /// <summary>Host: pay for and pour what the pump gives in dt seconds.</summary>
        void Pour(float dt)
        {
            var spec = FuelSpecNow;
            var mechanic = Shift.Mechanic;
            float room = (100f - mechanic.Fuel) / 100f * spec.TankLitres;
            var halt = _till.Flow(FuelTable.PumpLitresPerSec * dt, room, Economy, FuelPrice, out float poured, out int charged);
            mechanic.SetFuel(mechanic.Fuel + poured / spec.TankLitres * 100f);
            if (charged > 0) Ledger.Add(LedgerKind.Fuel, -charged, _pumpKey);
            if (halt == FuelTill.Halt.None) return;
            if (halt == FuelTill.Halt.Full) mechanic.SetFuel(100f);
            StopPump();
            Raise(halt == FuelTill.Halt.Full ? FuelEvent.Full : FuelEvent.NoMoney);
        }

        /// <summary>Host: the crew calls for a little fuel to the roadside. False when there is no need or it is on its way.</summary>
        public bool CallFuelDelivery()
        {
            if (Replica || !Fuel.Metered || !Shift.Mechanic.OutOfFuel || Fuel.DeliveryIn >= 0f) return false;
            Fuel.DeliveryIn = FuelTable.DeliverySeconds; _emptyFor = 0f;
            Raise(FuelEvent.Called);
            return true;
        }

        // StationActionFor: with an empty tank the driver's, the mechanic's and a free hand's button call for fuel
        bool FuelDeliveryFor(PlayerId player)
        {
            var station = ActionStationOf(player);
            return (station == null || station == StationId.Driver || station == StationId.Mechanic) && CallFuelDelivery();
        }

        void Deliver()
        {
            Fuel.DeliveryIn = -1f;
            Shift.Mechanic.SetFuel(Shift.Mechanic.Fuel + FuelTable.DeliveryShare * 100f);
            int fee = DeliveryFee;
            bool paid = Economy.TrySpend(Currency.Cash, fee, "roadside-fuel").IsOk;
            if (paid) Ledger.Add(LedgerKind.Delivery, -fee);
            Raise(paid ? FuelEvent.Delivered : FuelEvent.DeliveredFree);
            _lowSaid = false; _emptySaid = false;
            SaveFuel();
        }

        void Raise(FuelEvent what) { Fuel.Event = what; Fuel.EventSeq++; }

        // ------------------------------------------------------------ every physics step (host and offline)

        // whether the bus stands where this pump reaches it
        bool PumpReaches(int point)
        {
            var at = FuelPumpLocal(point); var inlet = FuelInletLocal;
            return at.x > FuelWallX && at.x < FuelWallX + CrewWorld.Tuning.KerbDepth + 1.2f && FlatDistance(at, inlet.x, inlet.z) <= HoseMetres - 1f;
        }

        void TickFuel(float dt, float speed)
        {
            TickServices(dt);              // held work at any service point, bought fuel or not
            if (!Fuel.Metered || Shift == null) return;
            var mechanic = Shift.Mechanic;
            var spec = FuelSpecNow;
            bool standing = Mathf.Abs(speed) < 0.3f, open = Shift.Door.State == DoorState.Open;

            // the engine is off while somebody is at the pump, and after the route
            if (!NozzleOut && !Shift.Finished && !mechanic.OutOfFuel)
                mechanic.Burn(FuelTable.Burn(spec, dt, speed, Lurch, Shift.Throttle01, Shift.Aboard) / spec.TankLitres * 100f);

            // which pump the bus stands at
            byte at = 0; bool pullUp = false;
            if (standing && open)
            {
                if (BusDistance < AtStartMetres && PumpReaches(1)) at = 1;
                else if (_stopPump && Mathf.Abs(BusDistance - _stopPumpM) <= AtStopMetres)
                {
                    if (PumpReaches(2)) at = 2; else pullUp = true;
                }
            }
            Fuel.PullUp = pullUp && !NozzleOut;
            if (!NozzleOut) Fuel.Point = at;

            // the nozzle goes back by itself when the hose would have to stretch or pass through the bus
            if (Fuel.Nozzle == NozzleState.Held)
            {
                var holder = new PlayerId(Fuel.Holder);
                bool held = Roster.TryGet(holder, out var body) && body.Level == CrewLevel.Cabin && CrewWorld.IsOutside(body) && body.X >= FuelWallX - 0.05f
                    && FlatDistance(FuelPumpLocal(PumpShown), body.X, body.Z) <= HoseMetres;
                if (!held) { HangUp(); Raise(FuelEvent.HoseBack); }
            }
            else if (Fuel.Nozzle == NozzleState.Inserted && !PumpReaches(PumpShown)) { HangUp(); Raise(FuelEvent.HoseBack); }

            if (NozzleOut && Shift.Door.State == DoorState.Closed) { if (!_doorShutSaid) { _doorShutSaid = true; Raise(FuelEvent.NozzleOut); } }
            else _doorShutSaid = false;

            if (Fuel.Pumping) Pour(dt);

            // running low, running dry, and the van that comes
            if (mechanic.Fuel > FuelTable.LowPercent) _lowSaid = false;
            else if (!_lowSaid) { _lowSaid = true; Raise(FuelEvent.Low); }
            if (!mechanic.OutOfFuel) { _emptySaid = false; _emptyFor = 0f; }
            else
            {
                if (!_emptySaid) { _emptySaid = true; Raise(FuelEvent.Empty); SaveFuel(); }
                if (Fuel.DeliveryIn < 0f && !Shift.Finished && (_emptyFor += dt) >= FuelTable.AutoCallSeconds) CallFuelDelivery();
            }
            if (Fuel.DeliveryIn >= 0f) { Fuel.DeliveryIn = Mathf.Max(0f, Fuel.DeliveryIn - dt); if (Fuel.DeliveryIn <= 0f) Deliver(); }

            FillFuelState(dt);
            if ((_fuelSaveIn -= dt) <= 0f) { _fuelSaveIn = FuelSaveSeconds; SaveFuel(); }
        }

        void FillFuelState(float dt)
        {
            var spec = FuelSpecNow;
            Fuel.Percent = Shift.Mechanic.Fuel; Fuel.TankLitres = spec.TankLitres;
            Fuel.Litres = _till.Litres; Fuel.Cost = _till.Cost;
            Fuel.Money = (int)Math.Min(int.MaxValue, Math.Floor(Economy.Get(Currency.Cash)));
            Fuel.RangeKm = FuelTable.RangeKm(spec, Fuel.Percent, Shift.Aboard, UpgradeFuelFactor);
            Fuel.ToStopM = _stopPump && BusDistance < _stopPumpM - DemoShift.DockDistanceM ? _stopPumpM - BusDistance : -1f;
            Fuel.Recent.Clear();
            var entries = Ledger.Entries;
            for (int i = Mathf.Max(0, entries.Count - FuelState.MostLines); i < entries.Count; i++) Fuel.Recent.Add(entries[i]);
        }

        /// <summary>Client: the host's fuel message.</summary>
        public bool OnNetFuel(byte[] body)
        {
            if (!Fuel.Decode(body)) return false;
            // joining a shift in progress starts quietly
            if (!_fuelHeard) { _fuelHeard = true; _fuelSeen = Fuel.EventSeq; _nozzleSeen = Fuel.Nozzle; }
            return true;
        }
    }
}
