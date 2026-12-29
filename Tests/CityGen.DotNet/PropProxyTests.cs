using System;
using NUnit.Framework;
using TerribleTransit.CityGen;

/// <summary>The boxes that stand for street furniture and parked cars beyond the near ring.</summary>
[TestFixture]
public class PropProxyTests
{
    static CityPlan _city;
    static CityPlan City => _city ??= CityFixture.Generate(10001);

    [Test]
    public void Every_piece_of_furniture_and_every_car_has_a_cheap_far_shape_and_trees_have_none()
    {
        foreach (PropKind kind in Enum.GetValues(typeof(PropKind)))
        {
            var mesh = new MeshData();
            PropProxies.Build(mesh, new Prop(kind, new P2(12.0, 34.0), 90.0, 1.0));
            if (PropProxies.Has(kind)) Assert.That(mesh.TriangleCount, Is.InRange(8, 48), kind.ToString());
            else Assert.AreEqual(0, mesh.TriangleCount, kind.ToString());
        }
    }

    [Test]
    public void The_whole_city_of_far_shapes_is_small()
    {
        var mesh = new MeshData();
        int props = 0;
        foreach (var prop in City.Props)
            if (PropProxies.Has(prop.Kind)) { PropProxies.Build(mesh, prop); props++; }
        TestContext.Progress.WriteLine($"far furniture: {props} props, {mesh.TriangleCount} triangles over the whole city");

        Assert.Greater(props, 0);
        Assert.Less(mesh.TriangleCount, props * 48);
        foreach (float v in mesh.Positions) Assert.IsFalse(float.IsNaN(v));
    }
}
