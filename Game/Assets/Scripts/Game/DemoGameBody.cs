using TerribleTransit.Sim;

namespace TerribleTransit.Game
{
    /// <summary>
    /// Crash damage to the bus's body, part by part. The host reads where the outline met something and how fast
    /// (<see cref="BusImpact"/>), keeps the zones (<see cref="BusBodyDamage"/>), and bends the driving with them.
    /// </summary>
    public sealed partial class DemoGame
    {
        /// <summary>What has been struck on the bus on the road, zone by zone.</summary>
        public BusBodyDamage BodyDamage { get; } = new BusBodyDamage();

        BusImpact _impact = new BusImpact();
        readonly float[] _bodyBefore = new float[BusBodyDamage.ZoneCount];
        bool _bodyStays;

        // SpawnBus, before the old bus is thrown away
        void BodyBeforeRespawn()
        {
            _bodyStays = _legChange || Resuming;       // the same bus goes on
        }

        // SpawnBus, at the end
        void BodyAfterSpawn()
        {
            _impact = new BusImpact();
            if (!_bodyStays && !Replica) BodyDamage.RepairAll();      // a client's copy is the host's word
            if (!Replica) Bus.Controller.Bus.Handling = BodyDamage.Handling(null);
        }

        // host and offline, every physics step
        void TickBody(float dt, BusRouteFollower bus)
        {
            if (BreakdownsOn)
            {
                BodyDamage.CopyPoints(_bodyBefore);
                if (_impact.Step(dt, bus, BodyDamage) > 0f) BodyDamage.StrainSystems(Shift.Damage, _bodyBefore);
            }
            bus.Handling = BodyDamage.Handling(null);      // the systems' share goes in through power, brakes and steer bias
        }
    }
}
