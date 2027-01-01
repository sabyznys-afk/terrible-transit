using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>What the bus shows of what its driver does: indicators, wipers, the gear and the parking brake on the screen.</summary>
    public sealed partial class DemoGame
    {
        // The front-wheel angle of the bus this machine simulates, or predicts for its own player at the wheel; null on a replica
        // that only watches, where the angle is worked out from how the bus turns.
        float? SimWheelDeg => Bus == null || Bus.Controller == null ? null
            : !Replica ? Bus.Controller.Bus.SteerAngleDeg
            : Predicting ? _predictor.Bus.SteerAngleDeg : (float?)null;

        /// <summary>Once a frame, after the bus art has been posed.</summary>
        void ShowCab()
        {
            var signals = BusArt.Signals;
            signals.Tick(BusArt.SteerShownDeg, Weather != null ? Weather.Look.Rain : 0f, Time.deltaTime, BusArt.LightsOut);
            BusArt.Dash?.Status(View.GearBox == 0, View.GearBox - 2, Roaming && Bus.Controller.Bus.Reversing, Parked,
                signals.Lit ? signals.Side : 0);
        }
    }
}
