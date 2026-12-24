using System.Collections.Generic;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Passengers;

namespace TerribleTransit.Game.EditModeTests
{
    /// <summary>D02: the refusing passenger jams the door once.</summary>
    public class DoorRefusalTests
    {
        static readonly Dictionary<string, float> Quiet = new Dictionary<string, float>();

        sealed class Blocker : PassengerBehaviour
        {
            public override string ArchetypeId => "blocker";
            public override EscalationAction Escalate(float mood, float t, in PassengerEnvironment env) => EscalationAction.BlockDoor;
        }

        sealed class NoRules : IRuleCard
        {
            public string Want => ""; public string Peeve => ""; public string Quirk => "";
            public bool IsSatisfied(IReadOnlyDictionary<string, float> world) => true;
        }

        static PassengerSimulation Aboard(params int[] ids)
        {
            var sim = new PassengerSimulation(new TerribleTransit.Sim.CheckedBodyBudget());
            foreach (int id in ids) Assert.IsTrue(sim.Add(new PassengerAgent(id, "blocker", new NoRules(), new Blocker())).IsOk);
            return sim;
        }

        static void Settle(PassengerSimulation sim, float seconds, System.Action<float> each = null)
        {
            for (float t = 0f; t < seconds; t += 0.1f) { each?.Invoke(0.1f); sim.Step(0.1f, Quiet); }
        }

        [Test] public void Nobody_Blocking_Means_No_Obstruction()
        {
            var sim = Aboard(1); Settle(sim, 5f);
            Assert.IsFalse(new DoorRefusal().Obstructs(sim.Agents));
        }

        [Test] public void Each_Blocker_Jams_The_Door_Once()
        {
            var sim = Aboard(1, 2); Settle(sim, 5f);
            sim.Upset(1, 1f); sim.Upset(2, 1f); Settle(sim, 0.5f);
            var rule = new DoorRefusal();
            Assert.IsTrue(rule.Obstructs(sim.Agents));
            Assert.IsTrue(rule.Obstructs(sim.Agents));
            Assert.IsFalse(rule.Obstructs(sim.Agents));
        }

        [Test] public void Having_Calmed_Down_They_Can_Do_It_Again()
        {
            var sim = Aboard(1); Settle(sim, 5f);
            sim.Upset(1, 1f); Settle(sim, 0.5f);
            var rule = new DoorRefusal();
            Assert.IsTrue(rule.Obstructs(sim.Agents));
            sim.AdjustMood(1, 1f); Settle(sim, 0.5f);
            Assert.IsFalse(rule.Obstructs(sim.Agents));
            sim.Upset(1, 1f); Settle(sim, 0.5f);
            Assert.IsTrue(rule.Obstructs(sim.Agents));
        }
    }
}
