using System.Text;
using TerribleTransit.Economy;
using TerribleTransit.Stations;
using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>What every screen draws of the fuel: pumps, hose, filler, use-key prompt, panel, dash gauge and messages.</summary>
    public sealed partial class DemoGame
    {
        const float PanelNearMetres = 3.5f, ServiceHudSeconds = 0.1f;

        FuelPumpView[] _pumps;
        Transform _pumpHome, _filler;
        int _fuelSeen;
        bool _fuelHeard;
        NozzleState _nozzleSeen;
        float _serviceHudIn;

        public ServiceHud ServiceHud { get; private set; }
        /// <summary>The pump standing at 1 (where the shift starts) or 2 (the fuel stop), once drawn.</summary>
        public FuelPumpView PumpView(int point) => _pumps != null && point >= 1 && point <= _pumps.Length ? _pumps[point - 1] : null;

        // made with the world they stand in, and thrown away with it
        void BuildFuelViews()
        {
            if (_pumpHome != null) return;
            _pumpHome = new GameObject("Fuel").transform; _pumpHome.SetParent(_world.transform, false);
            _pumps = new FuelPumpView[2];
            string sign = _loc.T("fuel.sign");
            _pumps[0] = new FuelPumpView(_pumpHome, RoadMaterial, _pumpWorld[0], _pumpFacing[0], sign);
            if (_stopPump) _pumps[1] = new FuelPumpView(_pumpHome, RoadMaterial, _pumpWorld[1], _pumpFacing[1], sign);
            _filler = FuelPumpView.Box(_pumpHome, "filler", Vector3.zero, new Vector3(0.05f, 0.2f, 0.2f), RoadMaterial, new Color32(0xFA, 0xA6, 0x14, 255));
        }

        // LateUpdate, in a shift
        void DrawFuel(float dt)
        {
            HearFuel();
            if (Audio != null) Audio.EngineDead = Fuel.Metered && Fuel.Percent <= 0f;
            FillFuelHud();
            // the prompt is for every service point, so it does not depend on fuel being bought
            _serviceHudIn -= Time.unscaledDeltaTime;
            if (_serviceHudIn <= 0f) { _serviceHudIn = ServiceHudSeconds; DrawServiceHud(); }
            if (!Fuel.Metered) { if (_pumpHome != null && _pumpHome.gameObject.activeSelf) _pumpHome.gameObject.SetActive(false); return; }
            BuildFuelViews();
            if (!_pumpHome.gameObject.activeSelf) _pumpHome.gameObject.SetActive(true);
            var bus = BusVisual; var shape = CrewWorld.Layout;
            _filler.SetPositionAndRotation(bus.TransformPoint(FuelInletLocal), bus.rotation);
            for (int i = 0; i < _pumps.Length; i++)
            {
                var pump = _pumps[i];
                if (pump == null) continue;
                Vector3 nozzle = pump.Holster; var turn = pump.Root.rotation;
                if (PumpShown == i + 1 && Fuel.Nozzle == NozzleState.Inserted) { nozzle = bus.TransformPoint(FuelInletLocal + new Vector3(0.14f, 0f, 0f)); turn = bus.rotation; }
                else if (PumpShown == i + 1 && Fuel.Nozzle == NozzleState.Held && View.TryCrew(Fuel.Holder, out var holder))
                {
                    var hand = new Vector3(holder.X, 1f, holder.Z) + Quaternion.Euler(0f, holder.Yaw, 0f) * new Vector3(0.22f, 0f, 0.34f);
                    nozzle = bus.TransformPoint(hand); turn = bus.rotation * Quaternion.Euler(0f, holder.Yaw + 90f, 0f);
                }
                pump.Step(nozzle, turn, bus, FuelWallX, shape.halfLength, HoseMetres, dt);
            }
        }

        // a change the host announced: the line on this screen and its sound
        void HearFuel()
        {
            if (Fuel.EventSeq != _fuelSeen)
            {
                _fuelSeen = Fuel.EventSeq;
                string key = FuelEventKey(Fuel.Event);
                if (key != null)
                {
                    Notice = string.Format(_loc.T(key), FuelTable.DeliveryFee); _noticeFor = RecoveryNoticeSeconds;
                    Audio?.Play(Fuel.Event == FuelEvent.Full || Fuel.Event == FuelEvent.Delivered || Fuel.Event == FuelEvent.DeliveredFree ? GameSound.StopChime
                        : Fuel.Event == FuelEvent.Called ? GameSound.UiClick : GameSound.Warning);
                }
            }
            if (Fuel.Nozzle != _nozzleSeen)
            {
                if (Fuel.Nozzle == NozzleState.Inserted) Audio?.Play(GameSound.Thud);
                else Audio?.PlayAction(Fuel.Nozzle == NozzleState.Held ? "sfx.station.crew.grab" : "sfx.station.crew.drop");
                _nozzleSeen = Fuel.Nozzle;
            }
        }

        /// <summary>The line said when this happens, or null.</summary>
        public static string FuelEventKey(FuelEvent what)
        {
            switch (what)
            {
                case FuelEvent.HoseBack: return "fuel.event.hose_back";
                case FuelEvent.Full: return "fuel.event.full";
                case FuelEvent.NoMoney: return "fuel.event.no_money";
                case FuelEvent.Low: return "fuel.event.low";
                case FuelEvent.Empty: return "fuel.event.empty";
                case FuelEvent.Called: return "fuel.event.called";
                case FuelEvent.Delivered: return "fuel.event.delivered";
                case FuelEvent.DeliveredFree: return "fuel.event.delivered_free";
                case FuelEvent.NozzleOut: return "fuel.event.nozzle_out";
                default: return null;
            }
        }

        static string LedgerKey(LedgerKind kind)
        {
            switch (kind)
            {
                case LedgerKind.Fare: return "ledger.fare";
                case LedgerKind.Level: return "ledger.level";
                case LedgerKind.Fuel: return "ledger.fuel";
                case LedgerKind.Delivery: return "ledger.delivery";
                case LedgerKind.Shop: return "ledger.shop";
                case LedgerKind.Maintenance: return "ledger.maintenance";
                default: return "ledger.fine";
            }
        }

        static string KeyLabel(string action) => "[" + KeyBindings.KeyName(KeyBindings.Active.Primary(action)) + "]  ";

        // the dash gauge and the warnings the shift HUD draws
        void FillFuelHud()
        {
            if (ShiftHud == null) return;
            if (!Fuel.Metered) { ShiftHud.FuelFill = -1f; ShiftHud.FuelLine = ShiftHud.FuelWarning = ""; return; }
            bool low = Fuel.Percent < FuelTable.LowPercent;
            ShiftHud.FuelFill = Mathf.Clamp01(Fuel.Percent / 100f); ShiftHud.FuelLow = low;
            ShiftHud.FuelLine = string.Format(_loc.T("fuel.hud.gauge"), Mathf.CeilToInt(Fuel.Percent), Fuel.RangeKm.ToString("0.0"));
            ShiftHud.FuelWarning =
                Fuel.DeliveryIn >= 0f ? string.Format(_loc.T("fuel.hud.delivery_in"), Mathf.CeilToInt(Fuel.DeliveryIn))
                : Fuel.Percent <= 0f ? KeyLabel(KeyBindings.StationAction) + string.Format(_loc.T("fuel.hud.empty"), FuelTable.DeliveryFee)
                : Fuel.PullUp ? _loc.T("fuel.hud.pull_up")
                : low ? string.Format(_loc.T("fuel.hud.low"), Fuel.RangeKm.ToString("0.0"))
                : Fuel.ToStopM >= 0f && Fuel.ToStopM <= 200f && Fuel.Percent < 60f ? string.Format(_loc.T("fuel.hud.stop_ahead"), Mathf.RoundToInt(Fuel.ToStopM / 10f) * 10)
                : "";
        }

        void DrawServiceHud()
        {
            if (ShiftHud != null) ShiftHud.Readiness = Condition.Active ? _loc.T(Condition.Ready ? "service.panel.ready" : "service.panel.not_ready") : "";
            bool quiet = InDepot || OnTitle || LevelOver || Menu != null && Menu.Open;
            string prompt = null;
            if (!quiet && !Station.HasValue)
            {
                if (ServicePointFor(Me, out var key) != null)
                {
                    float done = ServiceProgress(Me);
                    prompt = KeyLabel(KeyBindings.Seat) + _loc.T(key) + (done >= 0f ? "  " + Mathf.RoundToInt(100f * done) + " %" : "");
                }
            }
            bool near = false;
            if (!quiet && TryServiceBody(Me, out float x, out float z, out _))
            {
                bool atPump = Fuel.Point != 0 && FlatDistance(FuelPumpLocal(PumpShown), x, z) <= PanelNearMetres;
                near = atPump || (NozzleOut && (Fuel.Holder == Me.Value || Fuel.Pumping || FlatDistance(FuelInletLocal, x, z) <= PanelNearMetres));
            }
            // the first shift's tutorial offer stands in the same corner for its few seconds
            string ready = !quiet && !near && !Station.HasValue && !(_tutorialHud != null && _tutorialHud.Canvas.enabled) ? ReadinessText() : null;
            if (TidyHud && !DetailsShown && prompt == null) ready = null;        // the inspection sheet comes up at a service point
            // made on first need, in the world of this bus (gone with it)
            if (ServiceHud == null || ServiceHud.Canvas == null)
            {
                if (prompt == null && !near && ready == null) return;
                ServiceHud = ServiceHud.Create(_world.transform);
                ApplyScaleToHudCanvas(ServiceHud.Canvas);
            }
            ServiceHud.ShowPrompt(prompt);
            if (!near)
            {
                if (ready == null) ServiceHud.HidePanel();
                else ServiceHud.ShowPanel(_loc.T("service.panel.title"), Readiness01, !Condition.Ready, ready);
                return;
            }
            var text = new StringBuilder();
            text.AppendFormat(_loc.T("fuel.panel.tank"), Mathf.RoundToInt(Fuel.Percent / 100f * Fuel.TankLitres), Mathf.RoundToInt(Fuel.TankLitres), Mathf.FloorToInt(Fuel.Percent)).Append('\n');
            text.AppendFormat(_loc.T("fuel.panel.visit"), Fuel.Litres.ToString("0.0"), Fuel.Cost).Append('\n');
            text.AppendFormat(_loc.T("fuel.panel.price"), FuelTable.PricePerLitre.ToString("0.00")).Append('\n');
            text.AppendFormat(_loc.T("fuel.panel.money"), Fuel.Money).Append('\n');
            text.AppendFormat(_loc.T("fuel.panel.range"), Fuel.RangeKm.ToString("0.0"));
            if (Fuel.Recent.Count > 0)
            {
                text.Append('\n').Append(_loc.T("fuel.panel.ledger"));
                for (int i = Fuel.Recent.Count - 1; i >= 0; i--)
                    text.Append('\n').Append(_loc.T(LedgerKey(Fuel.Recent[i].Kind))).Append(Fuel.Recent[i].Amount > 0 ? "  +" : "  ").Append(Fuel.Recent[i].Amount);
            }
            ServiceHud.ShowPanel(_loc.T("fuel.panel.title"), Fuel.Percent / 100f, Fuel.Percent < FuelTable.LowPercent, text.ToString());
        }
    }
}
