using System.IO;
using System.Runtime.CompilerServices;
using NUnit.Framework;
using TerribleTransit.CityGen;

namespace TerribleTransit.Game.EditModeTests
{
    /// <summary>EX-A: every bus, district, road and fixed-line stop the atmosphere can ask for has its file. Needs no engine.</summary>
    public class AtmosphereAudioTests
    {
        static bool Has(string name, [CallerFilePath] string here = null)
        {
            // .../Assets/Scripts/Game/Tests/EditMode/this file
            var assets = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here), "..", "..", "..", ".."));
            return File.Exists(Path.Combine(assets, "Audio", "Resources", "Atmosphere", name + ".wav"));
        }

        [Test]
        public void EveryDepotBusHasItsEngineAndDoors()
        {
            foreach (var bus in DepotCatalog.Buses)
            {
                Assert.IsTrue(Has("engine_" + bus.Id), bus.Id);
                foreach (var way in new[] { "open", "close" }) Assert.IsTrue(Has("door_" + way + "_" + AtmosphereAudio.DoorKind(bus.Id)), bus.Id + " " + way);
            }
        }

        [Test]
        public void EveryDistrictAndRoadHasALoop()
        {
            var plan = Masterplan.CreateDefault();
            foreach (var d in plan.Districts) Assert.IsTrue(Has("amb_" + AtmosphereAudio.DistrictKey(d.Name, d.Type)), d.Name);
            foreach (var id in DistrictIdentity.All.Values) Assert.IsTrue(plan.Districts.Exists(d => d.Name == id.District), id.District);
            foreach (DistrictType type in System.Enum.GetValues(typeof(DistrictType)))
            {
                Assert.IsTrue(Has("amb_" + AtmosphereAudio.DistrictKey("elsewhere", type)), type.ToString());
                Assert.IsTrue(Has("road_" + AtmosphereAudio.SurfaceKey(false, type)), type.ToString());
            }
            Assert.IsTrue(Has("road_" + AtmosphereAudio.SurfaceKey(true, DistrictType.Historic)));
        }

        [Test]
        public void EveryFixedLineStopHasItsAnnouncement()
        {
            foreach (var line in TransitLines.All)
            {
                Assert.IsTrue(Has("chime_" + line.Id), line.Id);
                foreach (var stop in line.Stops) Assert.IsTrue(Has(AtmosphereAudio.StopFile(stop.Name)), stop.Name);
            }
            foreach (var name in new[] { "chime_generic", "stop_generic_a", "stop_generic_b", "road_wet", "rain_roof", "pax_murmur", "pax_cough", "pax_rustle", "pax_phone", "pax_hum" })
                Assert.IsTrue(Has(name), name);
        }

        [Test]
        public void AStopIsFoundByItsPlaceAndOnlyNearIt()
        {
            var first = TransitLines.IndustrialNight.Stops[0];
            var line = AtmosphereAudio.NearestLineStop(first.Near.X + 5, first.Near.Z, AtmosphereAudio.StopMatchM, out var stop);
            Assert.AreEqual(first.Name, stop); Assert.AreEqual("n7", line.Id);
            Assert.IsNull(AtmosphereAudio.NearestLineStop(90000, 90000, AtmosphereAudio.StopMatchM, out stop)); Assert.IsNull(stop);
            Assert.AreEqual("stop_pod_loukami", AtmosphereAudio.StopFile("Pod Loukami"));
        }
    }
}
