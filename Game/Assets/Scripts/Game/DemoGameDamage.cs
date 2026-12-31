using TerribleTransit.Sim;
using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>How hurt the bus looks: the damage models of the bus art follow this health (BusDamageView, BusWreck).</summary>
    public sealed partial class DemoGame
    {
        /// <summary>
        /// Bus health for the picture and the level rules, 1 new .. 0 wrecked. Offline and on the host it is read from the shift's wear and failed systems, less what
        /// the body has lost in crashes; a client is
        /// sent the result in the status message (DR-0015) and only until the first one arrives estimates from the road hits.
        /// A new shift builds a new bus art, so the bus starts clean. The level rule BusDestroyed (B06, DR-0009) reads the
        /// same figure: a level fails when it reaches 0, which takes every system badly worn with no repair (UNPLAYED).
        /// </summary>
        public float BusHealth01 => Replica && View.StatusReceived ? View.HealthPct / 100f
            : Replica || Shift == null ? BusWreck.HealthFromHits(View != null ? View.RoadHits : 0)
            : BodyDamage.HealthAfter(BusWreck.Health01(Shift.Damage));

        /// <summary>Health without the body's losses: what the bus art's all-over damage states follow. A crash is drawn where it
        /// happened (BusDamageView), not as scratches everywhere.</summary>
        public float WearHealth01 => Replica || Shift == null ? Mathf.Clamp01(BusHealth01 + BodyDamage.Loss01) : BusWreck.Health01(Shift.Damage);
    }
}
