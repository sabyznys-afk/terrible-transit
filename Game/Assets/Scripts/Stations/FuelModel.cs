using System;
using TerribleTransit.Contracts;

namespace TerribleTransit.Stations
{
    /// <summary>One bus's tank and appetite.</summary>
    public readonly struct FuelSpec
    {
        public readonly float TankLitres, Factor, EmptyKg;
        public FuelSpec(float tankLitres, float factor, float emptyKg) { TankLitres = tankLitres; Factor = factor; EmptyKg = emptyKg; }
    }

    /// <summary>
    /// The one place for the fuel numbers (DR-0033). All of them are MODELLED: none was measured from a real bus or from a playtest.
    /// Aim: a full tank lasts about five city shifts, and one shift costs about 5 to 15 percent of what a shift or an early level pays.
    /// Litres are game litres, money is the company's cash.
    /// </summary>
    public static class FuelTable
    {
        public const float PricePerLitre = 1.0f;

        // consumption: litres = seconds x (idle + distance + drag + engine load + acceleration), times the bus's factor
        public const float IdleLitresPerSec = 0.020f, LitresPerMetre = 0.006f, DragLitresPerSecPerMps3 = 0.000002f, LoadLitresPerSec = 0.010f;
        /// <summary>Speeding up burns this per (m/s)^2 gained, and more the harder it is done: times 1 + (a / Gentle)^2.</summary>
        public const float AccelLitres = 0.0028f, GentleAccelMps2 = 1.2f, MostAccelMps2 = 4f;
        public const float RiderKg = 70f;

        /// <summary>What a bus's tank holds before it has ever been driven for money, percent.</summary>
        public const float StartPercent = 45f;
        /// <summary>The warning comes below this, the engine starts to starve below that (percent of the tank).</summary>
        public const float LowPercent = 15f, StarvePercent = 8f;
        public const float PumpLitresPerSec = 8f;
        /// <summary>Roadside delivery: this share of the tank, this long after the call, for this fee; free when the company cannot pay it.</summary>
        public const float DeliveryShare = 0.15f, DeliverySeconds = 10f, AutoCallSeconds = 20f;
        public const int DeliveryFee = 40;

        public static FuelSpec Of(BusType type)
        {
            switch (type)
            {
                case BusType.Minibus: return new FuelSpec(70f, 0.6f, 4500f);
                case BusType.RegionalCoach: return new FuelSpec(150f, 1.1f, 12500f);
                case BusType.HighwayCoach: return new FuelSpec(200f, 1.2f, 14000f);
                case BusType.PartyBus: return new FuelSpec(120f, 1.15f, 12000f);
                default: return new FuelSpec(120f, 1f, 11000f);
            }
        }

        static float Weight(in FuelSpec bus, int riders) => (bus.EmptyKg + Math.Max(0, riders) * RiderKg) / bus.EmptyKg;

        /// <summary>Litres burned over dt seconds with the engine running.</summary>
        public static float Burn(in FuelSpec bus, float dt, float speedMps, float accelMps2, float throttle01, int riders)
        {
            if (!(dt > 0f)) return 0f;
            float v = Math.Min(50f, Math.Abs(speedMps)), a = accelMps2 > 0f ? Math.Min(MostAccelMps2, accelMps2) : 0f, weight = Weight(bus, riders);
            float harsh = a / GentleAccelMps2;
            float perSec = IdleLitresPerSec + v * LitresPerMetre * weight + DragLitresPerSecPerMps3 * v * v * v
                + LoadLitresPerSec * Math.Max(0f, Math.Min(1f, throttle01)) + AccelLitres * v * a * weight * (1f + harsh * harsh);
            return dt * perSec * bus.Factor;
        }

        /// <summary>Stop-and-go town driving, litres per km, for the range shown on the dash (modelled, not a measurement).</summary>
        public static float LitresPerKm(in FuelSpec bus, int riders) => (6f * Weight(bus, riders) + 7f) * bus.Factor;

        public static float RangeKm(in FuelSpec bus, float percent, int riders, float upgradeFactor = 1f) =>
            Math.Max(0f, percent) / 100f * bus.TankLitres / Math.Max(0.1f, LitresPerKm(bus, riders) * upgradeFactor);
    }

    /// <summary>
    /// The till of the pump: fuel is paid for one whole unit of money at a time, before it flows, so nothing is ever owed, the
    /// wallet never goes below zero and every unit paid ends up in the tank (all but the last drops when the tank is full).
    /// </summary>
    public sealed class FuelTill
    {
        public enum Halt { None, Full, NoMoney }
        const float Drop = 0.001f;
        float _credit;          // litres paid for and not yet in the tank
        /// <summary>This visit: litres poured and money taken.</summary>
        public float Litres { get; private set; }
        public int Cost { get; private set; }

        public void Reset() { Litres = 0f; Cost = 0; _credit = 0f; }

        /// <summary>Pour up to <paramref name="want"/> litres into a tank with <paramref name="room"/> litres free.</summary>
        public Halt Flow(float want, float room, IEconomyService money, float price, out float poured, out int charged)
        {
            poured = 0f; charged = 0;
            if (room <= Drop) return Halt.Full;
            want = Math.Max(0f, Math.Min(want, room));
            while (_credit < want && money.TrySpend(Currency.Cash, 1, "fuel").IsOk) { _credit += 1f / price; charged++; }
            poured = Math.Min(want, _credit);
            _credit -= poured; Litres += poured; Cost += charged;
            if (room - poured <= Drop) return Halt.Full;
            return poured < want - Drop ? Halt.NoMoney : Halt.None;
        }

        /// <summary>The pump was stopped: what is left of the last unit paid goes into the tank.</summary>
        public float Drain(float room)
        {
            float give = Math.Max(0f, Math.Min(_credit, room));
            _credit = 0f; Litres += give;
            return give;
        }
    }
}
