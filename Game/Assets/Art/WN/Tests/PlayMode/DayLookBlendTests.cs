using System;
using NUnit.Framework;
using UnityEngine;

namespace TerribleTransit.WN.Tests
{
    /// <summary>The explicit day blend gives exactly what blending every float and colour field by reflection gave.</summary>
    public class DayLookBlendTests
    {
        static float Elevation(float time) => 58f * Mathf.Sin((time - 0.25f) * 2f * Mathf.PI);

        // the old method: look up the three looks, blend every float and Color field
        static WeatherPreset Oracle(WeatherPreset[] presets, float time)
        {
            WeatherPreset P(string n) => Array.Find(presets, p => p.Name == n) ?? presets[0];
            var sunny = P("sunny"); var gold = P("golden_hour"); var night = P("night");
            var e = Elevation(time); WeatherPreset a, b; float k;
            if (e <= -6f) { a = night; b = night; k = 0f; }
            else if (e < 8f) { a = night; b = gold; k = Mathf.SmoothStep(0f, 1f, (e + 6f) / 14f); }
            else { a = gold; b = sunny; k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((e - 8f) / 32f)); }
            var look = new WeatherPreset { Name = "day" };
            foreach (var f in typeof(WeatherPreset).GetFields())
            {
                if (f.FieldType == typeof(float)) f.SetValue(look, Mathf.Lerp((float)f.GetValue(a), (float)f.GetValue(b), k));
                else if (f.FieldType == typeof(Color)) f.SetValue(look, Color.Lerp((Color)f.GetValue(a), (Color)f.GetValue(b), k));
            }
            return look;
        }

        [Test]
        public void Every_Blended_Field_Matches_The_Reflection_Result_All_Day()
        {
            var go = new GameObject("weather-test"); go.SetActive(false);
            try
            {
                var w = go.AddComponent<ToyboxWeather>();
                for (var t = 0f; t <= 1.0001f; t += 0.007f)
                {
                    var got = w.DayLook(t); var want = Oracle(w.Presets, t);
                    foreach (var f in typeof(WeatherPreset).GetFields())
                    {
                        if (f.FieldType == typeof(float)) Assert.AreEqual((float)f.GetValue(want), (float)f.GetValue(got), 1e-5f, f.Name + " at " + t);
                        else if (f.FieldType == typeof(Color)) Assert.AreEqual((Color)f.GetValue(want), (Color)f.GetValue(got), f.Name + " at " + t);
                    }
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }

        [Test]
        public void Looking_Up_The_Day_Twice_Gives_Two_Separate_Looks()
        {
            var go = new GameObject("weather-test"); go.SetActive(false);
            try
            {
                var w = go.AddComponent<ToyboxWeather>();
                var a = w.DayLook(0.3f); var b = w.DayLook(0.6f);
                Assert.AreNotSame(a, b); Assert.AreNotEqual(a.SunIntensity, b.SunIntensity);
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }
    }
}
