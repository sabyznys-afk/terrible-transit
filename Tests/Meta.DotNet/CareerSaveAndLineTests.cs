using System.Linq;
using System.Text;
using NUnit.Framework;
using TerribleTransit.CityGen;
using TerribleTransit.Contracts;
using TerribleTransit.Economy;
using TerribleTransit.Meta;
using TerribleTransit.Save;

/// <summary>Plain .NET only: these cross the Meta, Save and CityGen assemblies.</summary>
public class CareerSaveAndLineTests
{
    // A company save as written before the career existed: no "career" field. The game keeps '\n' of a blob as U+001F.
    static byte[] OldSave()
    {
        var body = "TTSAVE 1\n" +
                   "economy=1\u001f4200 210 5\u001f4\u001f4 5 3\u001fshift:a\trep:a\n" +
                   "garage=1\u001f1\u001fbus.city bus.highway bus.minibus bus.party bus.regional up.tyres.1\n" +
                   "condition=1|city:0:0,0,0,0,0\n";
        var bytes = Encoding.UTF8.GetBytes(body);
        return Encoding.UTF8.GetBytes(body + "crc32=" + TerribleTransit.Save.Crc32.Compute(bytes, 0, bytes.Length).ToString("X8") + "\n");
    }

    [Test] public void An_Old_Save_Loads_Unchanged_And_Starts_A_New_Career()
    {
        var bytes = OldSave();
        Assert.AreEqual(SaveFormat.ParseResult.Ok, SaveFormat.TryParse(bytes, out var doc));
        Assert.IsTrue(CompanyEconomy.TryParse(doc.Get("economy").Replace('\u001f', '\n'), out var money));
        Assert.IsTrue(Garage.TryParse(doc.Get("garage").Replace('\u001f', '\n'), out var shop));
        Assert.IsTrue(CompanyCareer.TryParse(doc.Get(CompanyCareer.SaveKey), out var career));
        Assert.AreEqual(4200, money.Get(Currency.Cash));
        Assert.AreEqual(4, money.Rank);
        Assert.AreEqual(5, CompanyCareer.OwnedBuses(shop), "more buses than the two free bays: all kept");
        Assert.AreEqual(BusType.CityBus, shop.SelectedBus);
        Assert.AreEqual(0, career.Day);
        Assert.AreEqual(0, career.Arrears);
        Assert.AreEqual(money.Write().Replace('\n', '\u001f'), doc.Get("economy"), "the wallet is written as it was");
        Assert.AreEqual(shop.Write().Replace('\n', '\u001f'), doc.Get("garage"));

        // adding the field leaves every other line of the file alone
        doc.Set(CompanyCareer.SaveKey, career.Write());
        var after = Encoding.UTF8.GetString(SaveFormat.Serialize(doc)).Split('\n');
        var before = Encoding.UTF8.GetString(bytes).Split('\n');
        CollectionAssert.AreEqual(before.Take(4), after.Take(4));
        Assert.AreEqual(SaveFormat.ParseResult.Ok, SaveFormat.TryParse(SaveFormat.Serialize(doc), out var again));
        Assert.IsTrue(CompanyCareer.TryParse(again.Get(CompanyCareer.SaveKey), out _));
    }

    [Test] public void Line_Contracts_Name_Real_Lines_And_Only_Buses_Allowed_On_Them()
    {
        foreach (var t in ContractCatalog.All.Where(x => x.Line.Length > 0))
        {
            var line = TransitLines.ById(t.Line);
            Assert.IsNotNull(line, t.Id);
            Assert.IsNotNull(t.Buses, t.Id);
            foreach (var bus in t.Buses)
                Assert.IsTrue(line.Allows(bus == BusType.CityBus ? "city" : bus == BusType.Minibus ? "mini" : bus == BusType.RegionalCoach ? "regional" : bus == BusType.PartyBus ? "party" : "highway"), t.Id + " " + bus);
            Assert.GreaterOrEqual(t.Days, t.Runs, t.Id);
        }
    }
}
