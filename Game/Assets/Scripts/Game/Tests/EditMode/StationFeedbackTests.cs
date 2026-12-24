using System.IO;
using System.Linq;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Stations;

namespace TerribleTransit.Game.Tests
{
    /// <summary>A button that did nothing says why: the reason the station logic gives picks the line, and every line exists in every language.</summary>
    public class StationFeedbackTests
    {
        static readonly float[] Stops = { 100f, 300f, 500f };

        [Test] public void Success_Says_Nothing()
        {
            Assert.IsNull(StationFeedback.Key(StationId.DoorOperator, Result.Ok));
        }

        [Test] public void The_Reason_Picks_The_Line()
        {
            var shift = new DemoShift(Stops);
            Assert.AreEqual("hud.fail.bus_moving", StationFeedback.Key(StationId.DoorOperator, shift.DoorAction(10f)));
            Assert.AreEqual("hud.fail.mechanic", StationFeedback.Key(StationId.Mechanic, shift.MechanicAction(0f)), "nothing is wrong");
            Assert.AreEqual("hud.fail.supervisor", StationFeedback.Key(StationId.Supervisor, shift.Rule(true)), "no complaint");
            Assert.AreEqual("hud.fail.roof", StationFeedback.Key(StationId.RoofOperator, shift.StrapLuggage()), "nothing loose");
            Assert.AreEqual("hud.fail.rest_nobody", StationFeedback.Key(StationId.Supervisor, shift.RestCallAction()), "it used to say: no complaint to rule on");
            Assert.IsTrue(shift.PaAction().IsOk);
            Assert.AreEqual("hud.fail.pa_on_air", StationFeedback.Key(StationId.Entertainer, shift.GenreAction()));
            Assert.AreEqual("hud.fail.pa_cooldown", StationFeedback.Key(StationId.Entertainer, shift.PaAction()));
        }

        [Test] public void A_Repair_Refused_Because_The_Bus_Moves_Says_So()
        {
            var shift = new DemoShift(Stops);
            shift.Damage.Strain(TerribleTransit.Sim.BusSystem.Lights, 100f);
            Assert.AreEqual("hud.fail.bus_moving", StationFeedback.Key(StationId.Mechanic, shift.MechanicAction(10f)));
        }

        [Test] public void A_Disputed_Fare_Is_Not_Called_An_Empty_Queue()
        {
            var conductor = new ConductorLogic();
            conductor.Enqueue(new FareTicket { PassengerId = 1, Fare = 2, Disputes = true });
            Assert.AreEqual("hud.fail.dispute", StationFeedback.Key(StationId.Conductor, conductor.ServeNext().AsResult()));
            Assert.AreEqual("hud.fail.conductor", StationFeedback.Key(StationId.Conductor, new ConductorLogic().ServeNext().AsResult()));
        }

        [Test] public void Every_Line_Is_In_All_Eight_Languages()
        {
            var keys = new[] { "bus_moving", "door_stuck", "door_jammed", "dispute", "rack", "no_stamps", "pa_cooldown", "pa_on_air", "rest_nobody", "rest_cooldown" }
                .Select(k => "hud.fail." + k).Concat(ShiftHud.Keys.Select(k => "hud.fail." + k)).ToList();
            foreach (var language in new[] { "en", "cs", "de", "es", "fr", "pt-BR", "ru", "zh-Hans" })
            {
                var lines = File.ReadAllLines(Path.Combine("Assets", "UI", "Localization", "Tables", language + ".txt"));
                foreach (var key in keys)
                    Assert.IsTrue(lines.Any(l => l.StartsWith(key + " = ")), language + " lacks " + key);
            }
        }
    }
}
