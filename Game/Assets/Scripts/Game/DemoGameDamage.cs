using TerribleTransit.Sim;

namespace TerribleTransit.Game
{
    /// <summary>How hurt the bus looks: the damage models of the bus art follow this health (BusDamageView, BusWreck).</summary>
    public sealed partial class DemoGame
    {
        /// <summary>
        /// Bus health for the picture, 1 new .. 0 wrecked. Offline and on the host it is read from the shift's wear and failed systems; a client is
        /// sent the result in the status message (DR-0015) and only until the first one arrives estimates from the road hits.
        /// A new shift builds a new bus art, so the bus starts clean. The level rule BusDestroyed is a separate input of the level run.
        /// </summary>
        public float BusHealth01 => Replica && View.StatusReceived ? View.HealthPct / 100f
            : Replica || Shift == null ? BusWreck.HealthFromHits(View != null ? View.RoadHits : 0) : BusWreck.Health01(Shift.Damage);
    }
}
