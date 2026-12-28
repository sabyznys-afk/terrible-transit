using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Economy;
using TerribleTransit.Levels;
using TerribleTransit.Meta;

namespace TerribleTransit.Game.Tests
{
    /// <summary>The night shift in co-op, without a session: what a client marks and how its own company books the host's verdict.</summary>
    public class NightShiftCoopTests
    {
        const float Dt = 0.02f;
        static readonly float[] Stops = { 100f, 300f, 500f };

        sealed class At : IBusState
        {
            public Float3 Position { get; set; }
            public Float3 Velocity => default; public Float3 LocalAcceleration => default; public Float3 LocalVelocity => default;
            public float YawDegrees => 0f; public float SpeedKph => 0f;
            public BusType Type => BusType.CityBus; public string HandlingProfileId => "default";
            public uint Tick => 0; public int RouteChunk => 0; public float RouteT => 0f;
        }

        static DemoShift Night() => new DemoShift(Stops, night: new NightRules { Density = 1f, QuietMinSec = 10f, QuietMaxSec = 10f })
        {
            StopSpots = new[] { new Float3(0f, 0f, 100f), new Float3(0f, 0f, 300f), new Float3(0f, 0f, 500f) }
        };

        static void Stand(DemoShift shift, float z, float seconds = 30f)
        {
            var bus = new At { Position = new Float3(0f, 0f, z) };
            for (float t = 0f; t < seconds; t += Dt) shift.Tick(Dt, z, 0f, bus);
        }

        [Test] public void Stops_Never_Served_Are_Counted_And_A_Reopened_One_Is_Not_Among_Them()
        {
            var shift = Night();
            Assert.AreEqual(3, shift.NeverServed);
            Stand(shift, 100f);
            Assert.AreEqual(2, shift.NeverServed);
            Stand(shift, 5000f);                                    // away: the first stop opens again
            Assert.IsFalse(shift.Served(0));
            Assert.AreEqual(2, shift.NeverServed);
            Stand(shift, 300f); Stand(shift, 500f);
            Assert.AreEqual(0, shift.NeverServed);
        }

        [Test] public void A_Client_Marks_The_Stops_With_People_Waiting_And_The_One_To_Head_For()
        {
            var view = new ShiftView { NextStop = 2 };
            view.Passengers.Add(new PassengerSight { Id = 1, Stop = 1 });
            view.Passengers.Add(new PassengerSight { Id = 2, Stop = -1 });        // aboard
            Assert.IsFalse(DemoGame.MarkedFromView(view, 0));
            Assert.IsTrue(DemoGame.MarkedFromView(view, 1));
            Assert.IsTrue(DemoGame.MarkedFromView(view, 2));
        }

        [Test] public void A_Short_Nights_Receipt_Pays_The_Cash_Once_And_Books_No_Shift()
        {
            var wallet = new CompanyEconomy(); var company = new Company(); var levels = new LevelProgress();
            var receipt = new ShiftReceipt { ShiftId = "0123456789abcdef0123456789abcdef", Kind = ReceiptKind.Shift, Pay = true, Passed = false, Stars = 5, Cash = 40, Crew = 2 };
            Assert.IsTrue(ShiftReceipt.TryDecode(receipt.Encode(), out var heard), "the receipt message carries it as it is");
            Assert.IsTrue(heard.Book(wallet, company, levels));
            Assert.IsFalse(heard.Book(wallet, company, levels), "said again while the results stand");
            Assert.AreEqual(40d, wallet.Get(Currency.Cash), 1e-9);
            Assert.AreEqual(0d, wallet.Get(Currency.Reputation));
            Assert.AreEqual(0f, wallet.StarsRolling);
            Assert.AreEqual(0, company.Shifts);
            Assert.AreEqual(0, company.Cash);
        }
    }
}
