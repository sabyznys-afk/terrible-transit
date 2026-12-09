using System.Collections;
using NUnit.Framework;
using TerribleTransit.Contracts;
using UnityEngine;
using UnityEngine.TestTools;

namespace TerribleTransit.Stations.Tests
{
    public class StationPlayModeSmoke
    {
        [UnityTest] public IEnumerator EightStations_RunAFrame_AndAcceptOperators()
        {
            var registry = new StationRegistry(); var root = new GameObject("Bus");
            var stations = new StationBase[] { root.AddComponent<DriverStation>(), root.AddComponent<NavigatorStation>(), root.AddComponent<ConductorStation>(),
                root.AddComponent<DoorOperatorStation>(), root.AddComponent<MechanicStation>(), root.AddComponent<RoofOperatorStation>(),
                root.AddComponent<EntertainerStation>(), root.AddComponent<SupervisorStation>() };
            foreach (var s in stations) s.Init(registry);
            yield return null;   // one frame
            for (int i = 0; i < stations.Length; i++) Assert.IsTrue(stations[i].SetOperator(new PlayerId((ulong)(i + 1))).IsOk);
            foreach (var s in stations) { Assert.IsTrue(s.IsManned); Assert.AreEqual(StationRules.ManualEfficiency, s.Efficiency); }
            Object.Destroy(root);
            yield return null;
        }
    }
}