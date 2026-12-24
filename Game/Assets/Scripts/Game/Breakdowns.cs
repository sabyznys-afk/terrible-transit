using TerribleTransit.Contracts;
using TerribleTransit.Sim;
using TerribleTransit.Stations;

namespace TerribleTransit.Game
{
    /// <summary>
    /// B06: what wears the bus out during a shift. Driving abuse (hard braking, scraping the edge of the road, over-rev, stalls,
    /// an overheated engine), door cycles, and one breakdown planned from the shift seed (two on a long line), so that something
    /// fails in every shift. Pure and deterministic. All numbers are PROVISIONAL.
    /// </summary>
    public sealed class Breakdowns
    {
        public const float HardBrakeMps2 = 3.5f, HardBrakeWearPerSec = 6f, DoorCycleWear = 2f, ScrapeSeverity = 0.6f, ScrapeGapSec = 1.5f;
        public const float FirstFrom = 0.2f, FirstTo = 0.45f, SecondAt = 0.7f, LongRouteM = 1500f;

        readonly BusDamage _damage; readonly float[] _at; readonly BusSystem[] _system;
        int _next; float _scrapeWait; DoorState _door = DoorState.Closed;

        /// <summary>The planned breakdowns: where along the route (metres) and which system.</summary>
        public int Planned => _at.Length;
        public float At(int i) => _at[i];
        public BusSystem SystemOf(int i) => _system[i];

        /// <param name="planned">False in a level: its own planned breakdowns replace these; driving abuse still wears the bus.</param>
        public Breakdowns(BusDamage damage, ulong seed, float routeM, bool planned = true)
        {
            _damage = damage ?? throw new System.ArgumentNullException(nameof(damage));
            var rng = new DeterministicRng(seed ^ 0xB06B06UL);
            int count = !planned ? 0 : routeM > LongRouteM ? 2 : 1;
            _at = new float[count]; _system = new BusSystem[count];
            for (int i = 0; i < count; i++)
            {
                _system[i] = (BusSystem)System.Math.Min(BusDamage.SystemCount - 1, (int)(rng.NextFloat() * BusDamage.SystemCount));
                _at[i] = routeM * (i == 0 ? FirstFrom + (FirstTo - FirstFrom) * rng.NextFloat() : SecondAt);
            }
        }

        /// <summary>A08: a resumed shift starts here; breakdowns planned before it are not repeated (their wear is in the checkpoint).</summary>
        public void SkipTo(float distanceM) { while (_next < _at.Length && distanceM >= _at[_next]) _next++; }

        /// <summary>Call every host physics step. accelZ is the forward acceleration (negative when braking).</summary>
        public void Tick(float dt, float distanceM, float accelZ, bool scraping, int side, DoorState door)
        {
            if (!(dt > 0f)) return;
            while (_next < _at.Length && distanceM >= _at[_next]) { _damage.Strain(_system[_next], BusDamage.FailAt); _next++; }
            if (accelZ < -HardBrakeMps2) _damage.Strain(BusSystem.Brakes, HardBrakeWearPerSec * dt);
            _scrapeWait -= dt;
            if (scraping && _scrapeWait <= 0f) { _scrapeWait = ScrapeGapSec; _damage.Collision(ScrapeSeverity, side); }
            if (door == DoorState.Opening && _door != DoorState.Opening) _damage.Strain(BusSystem.Door, DoorCycleWear);
            _door = door;
        }
    }
}
