using System;
using System.Collections.Generic;
using TerribleTransit.Contracts;
using TerribleTransit.Economy;
using TerribleTransit.Sim;
using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>
    /// Cleaning and inspection before a shift (DR-0035), on the service points of DR-0033. Passengers leave litter; wear of the
    /// bus's systems stays until somebody finds it and pays to have it fixed. Only a shift started from the depot looks after its
    /// bus, like bought fuel. The host owns the state; numbers are PROVISIONAL.
    /// </summary>
    public sealed partial class DemoGame
    {
        public const string ConditionField = "condition";
        public const byte LitterCode = 10, CheckCode = 20;         // 10..15 litter, 20..24 the systems
        const float PickSeconds = 0.8f, CheckSeconds = 1.6f;
        /// <summary>Metres from the start at which a bus that was not made ready counts as gone.</summary>
        const float LeftAtMetres = 12f;

        public BusConditions Conditions { get; private set; } = new BusConditions();
        public ConditionState Condition { get; private set; } = new ConditionState();

        bool _conditionFromDepot, _leftSaid;
        string _conditionBus;
        int _conditionSeen;
        bool _conditionHeard;
        Transform[] _litter;
        Transform _litterHome;

        // ------------------------------------------------------------ the shift's life

        // SpawnBus, before the old bus is thrown away: what this shift did to it goes into the books
        void ConditionBeforeRespawn()
        {
            if (_conditionBus == null || Shift == null || Replica) { _conditionBus = null; return; }
            var bus = Conditions.Of(_conditionBus);
            for (int i = 0; i < BusCondition.Systems; i++) bus.SetWear(i, WorkshopWear(bus.Wear(i), FleetWear((BusSystem)i, bus.Wear(i), Shift.Damage.Wear((BusSystem)i))));
            if (!_legChange) bus.LeaveLitter(Shift.Delivered + Shift.LeftAngry + Shift.Aboard);      // a further leg is the same shift
            _conditionBus = null;
            SaveCompany();
        }

        // SpawnBus, at the end
        void ConditionAfterSpawn()
        {
            var before = Condition;
            Condition = new ConditionState(); _leftSaid = false; _conditionSeen = 0; _conditionHeard = false;
            if (_conditionFromDepot && !DemoMode) ArmCondition();
            // a further leg of the same shift: what was checked stays checked
            if (_legChange && before.Active && Condition.Active) { Condition.Checked = before.Checked; _leftSaid = true; }
        }

        // BoardFromDepot
        void ConditionFromDepot()
        {
            _conditionFromDepot = true;
            if (!DemoMode) ArmCondition();
        }

        /// <summary>Back in the depot.</summary>
        public void LeaveConditionRun()
        {
            ConditionBeforeRespawn();
            _conditionFromDepot = false;
        }

        void ArmCondition()
        {
            if (_conditionBus != null || Shift == null) return;
            _conditionBus = DepotCatalog.AllBuses[ShiftBus].Id;
            var bus = Conditions.Of(_conditionBus);
            Condition.Active = true; Condition.Litter = bus.Litter; Condition.Checked = 0;
            for (int i = 0; i < BusCondition.Systems; i++)
            {
                var system = (BusSystem)i;
                Shift.Damage.Strain(system, bus.Wear(i) - Shift.Damage.Wear(system));
                Condition.Wear[i] = (byte)Mathf.Clamp(Mathf.RoundToInt(bus.Wear(i)), 0, 100);
            }
            Shift.Litter = bus.LitterCount;
        }

        // ------------------------------------------------------------ books

        void LoadConditionBooks() =>
            Conditions = BusConditions.TryParse(Storage.Get(ConditionField), out var c) ? c : new BusConditions();

        void AddConditionFields(Dictionary<string, string> fields) => fields[ConditionField] = Conditions.Write();

        // ------------------------------------------------------------ the service points

        /// <summary>Where a piece of litter lies, bus-local.</summary>
        public Vector3 LitterLocal(int spot)
        {
            var shape = CrewWorld.Layout;
            float along = -0.5f + 0.2f * spot;
            return new Vector3(spot % 2 == 0 ? 0.2f : -0.2f, shape.floorY, along * shape.halfLength);
        }

        /// <summary>Where a system is checked, bus-local. Outside points are on the walkable strip round the bus.</summary>
        public Vector3 CheckLocal(BusSystem system)
        {
            var shape = CrewWorld.Layout;
            float side = FuelWallX + 0.45f, end = shape.halfLength + CrewWorld.Tuning.WallThickness + 0.45f;
            switch (system)
            {
                case BusSystem.Tyres: return new Vector3(side, 0f, 0.42f * shape.halfLength);          // the front wheel on the kerb side
                case BusSystem.Door: return new Vector3(side, 0f, 0.82f * shape.halfLength);
                case BusSystem.Lights: return new Vector3(0f, 0f, end);                                // lamps and mirrors, at the nose
                case BusSystem.Engine: return new Vector3(0f, 0f, -end);                               // the hatch at the tail
                default: return new Vector3(0f, shape.floorY, shape.halfLength - 1.1f);                // brakes: the test from the front of the cabin
            }
        }

        void AddConditionPoints()
        {
            for (int i = 0; i < BusCondition.LitterSpots; i++)
            {
                int spot = i;
                AddServicePoint(new ServicePoint
                {
                    Code = (byte)(LitterCode + spot), Reach = 0.9f, HoldSeconds = PickSeconds,
                    At = () => LitterLocal(spot),
                    Prompt = _ => Condition.Active && (Condition.Litter & (1 << spot)) != 0 ? "service.litter.pick" : null,
                    Complete = _ => PickLitter(spot),
                });
            }
            for (int i = 0; i < BusCondition.Systems; i++)
            {
                int system = i;
                AddServicePoint(new ServicePoint
                {
                    Code = (byte)(CheckCode + system), Reach = 1f, HoldSeconds = CheckSeconds,
                    At = () => CheckLocal((BusSystem)system),
                    Prompt = _ => CheckPrompt(system),
                    Complete = _ => CheckOrFix(system),
                });
            }
        }

        string CheckPrompt(int system)
        {
            if (!Condition.Active) return null;
            if (!Condition.IsChecked(system)) return "service.check." + system;
            return Condition.Faulty(system) ? "service.fix." + system : null;
        }

        void PickLitter(int spot)
        {
            var bus = Conditions.Of(_conditionBus);
            Condition.Litter &= (byte)~(1 << spot); bus.Pick(spot);
            Shift.Litter = BusCondition.CountBits(Condition.Litter);
            RaiseCondition(ConditionEvent.Picked, 0);
            SaveCompany();
        }

        void CheckOrFix(int system)
        {
            if (!Condition.IsChecked(system))
            {
                Condition.Checked |= (byte)(1 << system);
                RaiseCondition(Condition.Faulty(system) ? ConditionEvent.FoundFault : ConditionEvent.CheckedOk, system);
                return;
            }
            if (!Condition.Faulty(system)) return;
            var bus = Conditions.Of(_conditionBus);
            int cost = WorkshopPrice(bus.FixCost(system));
            // no money is never a dead end: the bus still leaves, with the fault
            if (cost <= 0 || !Economy.TrySpend(Currency.Cash, cost, "bus-repair").IsOk) { RaiseCondition(ConditionEvent.NoMoney, system); return; }
            Ledger.Add(LedgerKind.Maintenance, -cost);
            bus.SetWear(system, 0f); Condition.Wear[system] = 0;
            Shift.Damage.Repair((BusSystem)system, 0f);
            RaiseCondition(ConditionEvent.Fixed, system);
            SaveCompany();
        }

        void RaiseCondition(ConditionEvent what, int system)
        {
            Condition.Event = what; Condition.EventSystem = (byte)system; Condition.EventSeq++;
        }

        // every physics step, host and offline
        void TickCondition()
        {
            if (Replica || !Condition.Active || _leftSaid || BusDistance < LeftAtMetres) return;
            _leftSaid = true;
            if (!Condition.Ready) RaiseCondition(ConditionEvent.LeftUnready, 0);
        }

        /// <summary>Client: the host's condition message.</summary>
        public bool OnNetCondition(byte[] body)
        {
            if (!Condition.Decode(body)) return false;
            if (!_conditionHeard) { _conditionHeard = true; _conditionSeen = Condition.EventSeq; }
            return true;
        }

        // ------------------------------------------------------------ what every screen draws

        // LateUpdate, in a shift
        void DrawCondition()
        {
            HearCondition();
            bool any = Condition.Active && Condition.Litter != 0;
            if (_litterHome == null)
            {
                if (!any) return;
                _litterHome = new GameObject("Litter").transform; _litterHome.SetParent(_world.transform, false);
                _litter = new Transform[BusCondition.LitterSpots];
                for (int i = 0; i < _litter.Length; i++)
                    _litter[i] = FuelPumpView.Box(_litterHome, "litter" + i, Vector3.zero, new Vector3(0.17f, 0.07f, 0.13f), RoadMaterial,
                        i % 3 == 0 ? new Color32(0xD9, 0xD4, 0xC3, 255) : i % 3 == 1 ? new Color32(0xB5, 0x4A, 0x2E, 255) : new Color32(0x4F, 0x7A, 0x3A, 255));
            }
            var frame = BusVisual;
            for (int i = 0; i < _litter.Length; i++)
            {
                bool lies = any && (Condition.Litter & (1 << i)) != 0;
                if (_litter[i].gameObject.activeSelf != lies) _litter[i].gameObject.SetActive(lies);
                if (lies) _litter[i].SetPositionAndRotation(frame.TransformPoint(LitterLocal(i) + new Vector3(0f, 0.04f, 0f)), frame.rotation * Quaternion.Euler(0f, 37f * i, 0f));
            }
        }

        void HearCondition()
        {
            if (Condition.EventSeq == _conditionSeen) return;
            _conditionSeen = Condition.EventSeq;
            string key = ConditionEventKey(Condition.Event);
            if (key == null) return;
            Notice = string.Format(_loc.T(key), _loc.T("service.system." + Condition.EventSystem),
                Condition.Wear[Condition.EventSystem], 5 - Condition.ChecksDone, BusCondition.CountBits(Condition.Litter));
            _noticeFor = RecoveryNoticeSeconds;
            Audio?.Play(Condition.Event == ConditionEvent.FoundFault || Condition.Event == ConditionEvent.NoMoney || Condition.Event == ConditionEvent.LeftUnready ? GameSound.Warning
                : Condition.Event == ConditionEvent.Picked ? GameSound.UiClick : GameSound.StopChime);
        }

        /// <summary>The line said when this happens: {0} the system, {1} its wear, {2} checks left, {3} litter left.</summary>
        public static string ConditionEventKey(ConditionEvent what)
        {
            switch (what)
            {
                case ConditionEvent.Picked: return "service.event.picked";
                case ConditionEvent.CheckedOk: return "service.event.ok";
                case ConditionEvent.FoundFault: return "service.event.fault";
                case ConditionEvent.Fixed: return "service.event.fixed";
                case ConditionEvent.NoMoney: return "service.event.no_money";
                case ConditionEvent.LeftUnready: return "service.event.left_unready";
                default: return null;
            }
        }

        /// <summary>The departure list for the panel, or null when there is nothing to show.</summary>
        string ReadinessText()
        {
            if (!Condition.Active || BusDistance >= LeftAtMetres) return null;
            var text = new System.Text.StringBuilder();
            text.AppendFormat(_loc.T("service.panel.litter"), BusCondition.CountBits(Condition.Litter));
            for (int i = 0; i < BusCondition.Systems; i++)
            {
                text.Append('\n').Append(_loc.T("service.system." + i)).Append(":  ");
                if (!Condition.IsChecked(i)) text.Append(_loc.T("service.panel.unchecked"));
                else if (Condition.Faulty(i)) text.AppendFormat(_loc.T("service.panel.worn"), Condition.Wear[i], WorkshopPrice(BusCondition.CostFor(Condition.Wear[i])));
                else text.Append(_loc.T("service.panel.ok"));
            }
            text.Append('\n').Append(_loc.T(Condition.Ready ? "service.panel.ready" : "service.panel.not_ready"));
            return text.ToString();
        }

        /// <summary>How ready the bus is, 0..1, for the panel's bar.</summary>
        float Readiness01
        {
            get
            {
                int done = Condition.ChecksDone - Condition.OpenFaults + BusCondition.LitterSpots - BusCondition.CountBits(Condition.Litter);
                return Mathf.Clamp01(done / (float)(BusCondition.Systems + BusCondition.LitterSpots));
            }
        }
    }
}
