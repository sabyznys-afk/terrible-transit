using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Economy;
using TerribleTransit.Save;
using TerribleTransit.Stations;

namespace TerribleTransit.Game.EditModeTests
{
    /// <summary>Fuel as numbers and books (DR-0033): what burns it, what it costs, and what is written down.</summary>
    public class FuelTests
    {
        static readonly FuelSpec City = FuelTable.Of(BusType.CityBus);

        // a modelled city shift: 16 times speed up to 10 m/s, cruise, brake and stand 10 s, about 1.8 km
        static float Shift(FuelSpec bus, float accel, int riders)
        {
            const float dt = 0.1f, top = 10f, brake = 1.5f, segment = 112f;
            float litres = 0f;
            for (int stop = 0; stop < 16; stop++)
            {
                float v = 0f, x = 0f;
                while (x < segment - 33f) { float a = v < top ? accel : 0f; v = System.Math.Min(top, v + a * dt); x += v * dt; litres += FuelTable.Burn(bus, dt, v, a, a > 0f ? 0.7f : 0.3f, riders); }
                while (v > 0f) { v -= brake * dt; litres += FuelTable.Burn(bus, dt, System.Math.Max(0f, v), -brake, 0f, riders); }
                for (float t = 0f; t < 10f; t += dt) litres += FuelTable.Burn(bus, dt, 0f, 0f, 0f, riders);
            }
            return litres;
        }

        [Test] public void Gentle_Driving_A_Light_Load_And_A_Small_Bus_Burn_Less()
        {
            float gentle = Shift(City, 1f, 10);
            Assert.Greater(Shift(City, 2.5f, 10), gentle * 1.15f, "driving hard costs measurably more");
            Assert.Greater(Shift(City, 1f, 30), gentle, "people weigh something");
            Assert.Less(Shift(FuelTable.Of(BusType.Minibus), 1f, 10), gentle);
            Assert.Greater(Shift(FuelTable.Of(BusType.HighwayCoach), 1f, 10), gentle);
            Assert.Greater(FuelTable.Burn(City, 10f, 0f, 0f, 0f, 0), 0f, "idling burns");
            Assert.AreEqual(0f, FuelTable.Burn(City, 0f, 10f, 1f, 1f, 10));
        }

        [Test] public void A_Tank_Lasts_Some_Shifts_And_A_Shift_Costs_A_Modest_Share_Of_The_Takings()
        {
            float litres = Shift(City, 1f, 13), cost = litres * FuelTable.PricePerLitre;
            Assert.Greater(City.TankLitres / litres, 3.5f, "shifts per tank");
            int takings = Progression.Stages[0].Income;
            Assert.That(cost / takings, Is.InRange(0.05f, 0.15f), "share of the first stage's shift pay (modelled)");
        }

        static CompanyEconomy Wallet(int cash) { var e = new CompanyEconomy(); e.Award("seed", Currency.Cash, cash); return e; }

        [Test] public void The_Pump_Stops_At_An_Empty_Wallet_And_Never_Goes_Below_It()
        {
            var money = Wallet(3); var till = new FuelTill();
            var halt = till.Flow(50f, 100f, money, 1f, out float poured, out int charged);
            Assert.AreEqual(FuelTill.Halt.NoMoney, halt);
            Assert.AreEqual(3, charged); Assert.AreEqual(3f, poured, 0.001f); Assert.AreEqual(0d, money.Get(Currency.Cash));
            till.Flow(50f, 97f, money, 1f, out poured, out charged);
            Assert.AreEqual(0, charged); Assert.AreEqual(0f, poured); Assert.AreEqual(0d, money.Get(Currency.Cash));
        }

        [Test] public void Every_Unit_Paid_Is_Poured_And_Nothing_Is_Charged_Twice()
        {
            var money = Wallet(100); var till = new FuelTill(); float tank = 0f; int paid = 0;
            for (int i = 0; i < 37; i++)
            {
                Assert.AreEqual(FuelTill.Halt.None, till.Flow(0.3f, 100f - tank, money, 1f, out float poured, out int charged));
                tank += poured; paid += charged;
                Assert.GreaterOrEqual(paid + 0.0001f, tank, "paid before it flows");
                Assert.Less(paid - tank, 1.0001f, "never more than the unit in hand ahead");
            }
            tank += till.Drain(100f - tank);
            Assert.AreEqual(paid, tank, 0.001f); Assert.AreEqual(100 - paid, money.Get(Currency.Cash)); Assert.AreEqual(paid, till.Cost);
            Assert.AreEqual(0f, till.Drain(100f), "drained once");
            Assert.AreEqual(FuelTill.Halt.Full, till.Flow(5f, 0f, money, 1f, out _, out int none)); Assert.AreEqual(0, none, "a full tank costs nothing");
        }

        [Test] public void Tanks_And_Ledger_Survive_A_Save()
        {
            var tanks = new FuelTanks(); tanks.Set("city", 45.5f); tanks.Set("mini", 140f); tanks.Set("bad:id", 3f);
            var ledger = new CompanyLedger(); ledger.Add(LedgerKind.Fare, 250); ledger.Add(LedgerKind.Fuel, -1, "f1"); ledger.Add(LedgerKind.Fuel, -1, "f1"); ledger.Add(LedgerKind.Fuel, -1, "f2"); ledger.Add(LedgerKind.Shop, 0);
            var file = new SaveDocument(1); file.Set("fuel", tanks.Write()); file.Set("ledger", ledger.Write());      // throws unless single-line
            Assert.IsTrue(FuelTanks.TryParse(file.Get("fuel"), out var t));
            Assert.AreEqual(45.5f, t.Get("city", 0f), 0.001f); Assert.AreEqual(100f, t.Get("mini", 0f)); Assert.AreEqual(7f, t.Get("bad:id", 7f));
            Assert.IsTrue(CompanyLedger.TryParse(file.Get("ledger"), out var l));
            Assert.AreEqual(3, l.Entries.Count, "one visit to the pump is one line");
            Assert.AreEqual(-2, l.Entries[1].Amount); Assert.AreEqual(LedgerKind.Fare, l.Entries[0].Kind);
            for (int i = 0; i < 100; i++) l.Add(LedgerKind.Fare, 1);
            Assert.AreEqual(CompanyLedger.Most, l.Entries.Count);
            Assert.IsFalse(FuelTanks.TryParse("1|city:abc", out _)); Assert.IsFalse(FuelTanks.TryParse("2|", out _)); Assert.IsFalse(CompanyLedger.TryParse("1|9:5:", out _)); Assert.IsFalse(CompanyLedger.TryParse(null, out _));
        }

        [Test] public void Metered_Fuel_Burns_Only_What_It_Is_Told_And_Starves_Near_Empty()
        {
            var m = new MechanicLogic { MeteredFuel = true, LowFuelAt = FuelTable.StarvePercent };
            m.SetFuel(50f);
            for (int i = 0; i < 100; i++) m.Update(0.1f, 10f, 1f, 1f);
            Assert.AreEqual(50f, m.Fuel, "the old rates are off");
            m.FuelFactor = 0.5f; m.Burn(10f); Assert.AreEqual(45f, m.Fuel, 0.001f, "the upgrade saves");
            float healthy = m.PowerFactor;
            m.SetFuel(4f); Assert.Less(m.PowerFactor, healthy); Assert.Greater(m.PowerFactor, 0.5f * healthy, "gently");
            m.SetFuel(0f); Assert.AreEqual(0f, m.PowerFactor);
            var free = new MechanicLogic(); free.Burn(10f); Assert.AreEqual(MechanicLogic.FuelTank, free.Fuel, "a free tank is not metered");
        }

        [Test] public void The_Fuel_Message_Round_Trips_And_Refuses_Rubbish()
        {
            var sent = new FuelState { Metered = true, Pumping = true, Nozzle = NozzleState.Inserted, Point = 2, Percent = 61.5f, TankLitres = 120f, Litres = 12f, Cost = 12, Money = 80, Event = FuelEvent.Low, EventSeq = 3 };
            for (int i = 0; i < FuelState.MostLines; i++) sent.Recent.Add(new LedgerEntry { Kind = LedgerKind.Fuel, Amount = -i });
            var bytes = sent.Encode();
            Assert.LessOrEqual(bytes.Length, NetExtras.BodyLimit);
            var got = new FuelState();
            Assert.IsTrue(got.Decode(bytes));
            Assert.AreEqual(NozzleState.Inserted, got.Nozzle); Assert.AreEqual(61.5f, got.Percent); Assert.AreEqual(80, got.Money); Assert.AreEqual(FuelState.MostLines, got.Recent.Count);
            var cut = new byte[bytes.Length - 1]; System.Array.Copy(bytes, cut, cut.Length);
            Assert.IsFalse(got.Decode(cut)); Assert.IsFalse(got.Decode(new byte[3])); Assert.AreEqual(80, got.Money, "unchanged");
        }
    }
}
