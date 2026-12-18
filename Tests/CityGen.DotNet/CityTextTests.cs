using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TerribleTransit.CityGen;

/// <summary>The painted words of the city in English (DR-0014): nothing Czech is left, and the font can draw all of it.</summary>
public class CityTextTests
{
    const string CzechLetters = "ÁČĎÉĚÍŇÓŘŠŤÚŮÝŽáčďéěíňóřšťúůýž";
    // words that read the same in English
    static readonly HashSet<string> Same = new HashSet<string>(StringComparer.Ordinal)
    {
        "", "HOTEL", "OPERA", "SALON", "STOP", "BEAN & CO", "COFFEE", "DOCKSIDE", "GRILL", "BISTRO", "MARKET", "VITALIA", "ELEGANCE", "THREADWORKS", "FASHION",
        "PIXEL POINT", "TECH", "BYTE BARN", "COMPUTERS", "SHARP", "BARBERS", "HARBOUR INN", "ORION", "DOREMI", "VINYL YARD", "RECORDS", "NORVIA", "DATA",
        "SOFTWARE", "MERIDIA", "VOSTOK", "DORAN", "URBAN",
    };

    static void Check(SortedSet<string> bad, string text)
    {
        if (string.IsNullOrEmpty(text)) return;
        var shown = CityText.Translate(text);
        foreach (var c in shown) if (c != '\n') Assert.IsTrue(StrokeFont.Has(c), shown);
        foreach (var line in shown.Split('\n'))
        {
            if (line.IndexOfAny(CzechLetters.ToCharArray()) >= 0) bad.Add(text + " -> " + line);
        }
        if (CityText.Translate(text) != text) return;                    // something in it was put into English
        foreach (var line in text.Split('\n'))
        {
            var bare = line.TrimStart('↑', '←', '→', ' ');
            if (CityText.Translate(bare) != bare || CityText.Known(bare) || Same.Contains(bare)) continue;
            bool pair = false;
            for (int i = bare.IndexOf(' '); i > 0; i = bare.IndexOf(' ', i + 1)) pair |= Same.Contains(bare.Substring(0, i)) && Same.Contains(bare.Substring(i + 1));
            if (!pair && bare.Count(char.IsLetter) > 1) bad.Add("untranslated " + bare);
        }
    }

    [Test] public void Every_Shop_Is_English()
    {
        var bad = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var b in Businesses.All)
        {
            Check(bad, b.Name); Check(bad, b.Trade); Check(bad, (b.Trade + " " + b.Name).Trim());
            for (int i = 0; i < Businesses.SurnameCount; i += 1) Check(bad, Businesses.Independent(b, i).Name);
        }
        CollectionAssert.IsEmpty(bad, string.Join("\n", bad));
    }

    [TestCase(1)] [TestCase(10001)] [TestCase(57291)]
    public void Every_Sign_Of_A_City_Is_English(int seed)
    {
        var city = CityFixture.Generate(seed);
        CityFixture.Route(out _, out var at);
        var street = new Path2(city.Roads[0].Points);
        var stops = new List<StopSite>();
        foreach (var d0 in at)
        {
            var p = city.Route.At(d0, out var d);
            street.Nearest(p - d.Right * CityGenerator.StreetOffsetFromRoute, out var middle, out var dir, out _);
            stops.Add(new StopSite(middle, Math.Atan2(dir.X, dir.Z) * 180 / Math.PI));
        }
        var bad = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var name in Signage.StreetNames(city)) Check(bad, name);
        foreach (var zone in city.Zones.Where(z => z.IsPark)) Check(bad, zone.Name.ToUpperInvariant());
        foreach (var s in Signage.Plan(city, stops)) { Check(bad, s.Text); Check(bad, s.Text2); }
        CollectionAssert.IsEmpty(bad, string.Join("\n", bad));
    }

    [Test] public void The_Game_Draws_Czech_Unless_Asked()
    {
        Assert.IsFalse(CityText.English);
        Assert.AreEqual("PEKÁRNA", CityText.Show("PEKÁRNA"));
        Assert.AreEqual("LINE 11\nTOWN HALL", CityText.Translate("LINKA 11\nRADNICE"));
        Assert.AreEqual("← REPUBLIC SQUARE", CityText.Translate("← NÁMĚSTÍ REPUBLIKY"));
        Assert.AreEqual("LITTLE MAPLE LANE", CityText.Translate("MALÁ JAVOROVÁ"));
    }
}
