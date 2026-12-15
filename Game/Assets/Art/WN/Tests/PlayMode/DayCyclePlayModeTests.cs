using NUnit.Framework;
using UnityEngine;

namespace TerribleTransit.WN.Tests
{
    /// <summary>The moving sun: where it stands over the day and how the look follows it.</summary>
    public class DayCyclePlayModeTests
    {
        static ToyboxWeather Rig()
        {
            var go = new GameObject("weather-test");
            go.SetActive(false);
            var weather = go.AddComponent<ToyboxWeather>();
            return weather;
        }

        static float Elevation(WeatherPreset p) => p.SunAngle.x;

        [Test]
        public void Sun_is_highest_at_noon_and_low_at_the_ends_of_the_day()
        {
            var w = Rig();
            try
            {
                var noon = w.DayLook(0.5f); var morning = w.DayLook(0.3f); var dusk = w.DayLook(0.74f);
                Assert.Greater(Elevation(noon), Elevation(morning));
                Assert.Greater(Elevation(morning), 10f);
                Assert.Less(Elevation(dusk), 20f);
            }
            finally { Object.DestroyImmediate(w.gameObject); }
        }

        [Test]
        public void Sun_heading_moves_through_the_day_and_the_look_turns_to_night()
        {
            var w = Rig();
            try
            {
                Assert.Greater(Mathf.Abs(Mathf.DeltaAngle(w.DayLook(0.3f).SunAngle.y, w.DayLook(0.7f).SunAngle.y)), 20f);
                Assert.AreEqual(0f, w.DayLook(0.5f).Night, 0.001f);
                Assert.AreEqual(1f, w.DayLook(0.0f).Night, 0.001f);
                Assert.AreEqual(1f, w.DayLook(0.95f).Night, 0.001f);
            }
            finally { Object.DestroyImmediate(w.gameObject); }
        }

        [Test]
        public void The_look_changes_smoothly_with_no_jump_across_the_whole_day()
        {
            var w = Rig();
            try
            {
                var last = w.DayLook(0f);
                for (var t = 0.002f; t <= 1.0001f; t += 0.002f)
                {
                    var now = w.DayLook(t);
                    Assert.Less(Mathf.Abs(now.SunIntensity - last.SunIntensity), 0.1f, "intensity jumped at " + t);
                    Assert.Less(Mathf.Abs(now.Night - last.Night), 0.1f, "night jumped at " + t);
                    Assert.Less(Mathf.Abs(Mathf.DeltaAngle(now.SunAngle.y, last.SunAngle.y)), 8f, "sun heading jumped at " + t);
                    last = now;
                }
            }
            finally { Object.DestroyImmediate(w.gameObject); }
        }

        [Test]
        public void Choosing_a_preset_stops_the_cycle()
        {
            var w = Rig();
            try
            {
                w.StartDay(120f, 0.3f);
                Assert.IsTrue(w.CycleOn);
                w.Apply("rain");
                Assert.IsFalse(w.CycleOn);
            }
            finally { Object.DestroyImmediate(w.gameObject); }
        }
    }
}
