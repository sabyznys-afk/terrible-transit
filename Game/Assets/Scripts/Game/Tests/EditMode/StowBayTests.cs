using System.IO;
using NUnit.Framework;
using TerribleTransit.Crew;

namespace TerribleTransit.Game.Tests
{
    /// <summary>The luggage bay at the back of the aisle: what is put or thrown there stays, counts and can be taken out again.</summary>
    public class StowBayTests
    {
        static readonly string[] Buses = { "city_bus", "minibus", "regional_coach", "highway_coach", "party_bus" };

        static CrewWorld World(string bus) => new CrewWorld(CrewLayoutJson.Parse(File.ReadAllText(Path.Combine("Assets", "Layout", bus + "_layout.json"))));

        // the middle of the walkable floor across the bus at this place along it
        static float Aisle(CrewWorld world, float z)
        {
            float sum = 0f; int n = 0;
            for (float x = -1.2f; x <= 1.2f; x += 0.02f) if (world.IsWalkable(CrewLevel.Cabin, x, z, CrewDoors.Moving)) { sum += x; n++; }
            Assert.Greater(n, 0, "no floor at z " + z);
            return sum / n;
        }

        static CrewState At(float x, float z) => new CrewState { Active = true, Level = CrewLevel.Cabin, X = x, Z = z };

        static LooseBags.Bag Carried(LooseBags bags, CrewState at)
        {
            var bag = bags.Spawn(at.X, at.Z);
            Assert.IsTrue(bags.Grab(1, at));
            return bag;
        }

        // a resumed shift deals the cases out again; the ones already put away go back to the bay
        [Test] public void Cases_That_Were_Stowed_Are_Put_Back_In_The_Bay()
        {
            var bags = new LooseBags(World("city_bus"));
            bags.Spawn(0f, 1f); var second = bags.Spawn(0f, 0f);
            bags.Restow(new[] { second.Id, 99 });
            Assert.AreEqual(1, bags.StowedCount);
            Assert.IsTrue(second.Stowed);
            Assert.IsTrue(bags.InBay(second.X, second.Z), "it lies in the bay, not where it was dealt");
            var first = bags.All[0];
            bags.Restow(new[] { first.Id, second.Id });
            Assert.IsTrue(bags.InBay(first.X, first.Z));
            Assert.Greater(System.Math.Abs(first.X - second.X) + System.Math.Abs(first.Z - second.Z), 0.2f, "two cases are seen as two");
        }

        [Test] public void Every_Bus_Has_A_Bay_A_Walker_Can_Stand_In([ValueSource(nameof(Buses))] string bus)
        {
            var world = World(bus); var bags = new LooseBags(world);
            float z = bags.BayBackZ + 0.1f, x = Aisle(world, z);
            Assert.Less(bags.BayFrontZ, 0f, "it is at the back");
            Assert.IsTrue(bags.InBay(x, z));
        }

        [Test] public void A_Case_Put_There_Is_Held_Against_Braking_And_Counts()
        {
            var world = World("city_bus"); var bags = new LooseBags(world);
            var at = At(Aisle(world, bags.BayBackZ + 0.6f), bags.BayBackZ + 0.6f);
            var bag = Carried(bags, at);
            Assert.IsTrue(bags.Drop(1, at, 0f, CrewDoors.Moving));
            Assert.IsTrue(bag.Stowed);
            Assert.AreEqual(1, bags.StowedCount);
            float x = bag.X, z = bag.Z;
            for (int i = 0; i < 300; i++) bags.Step(0.02f, 4f, -5f, CrewDoors.Moving, _ => (false, 0f, 0f));
            Assert.AreEqual(x, bag.X); Assert.AreEqual(z, bag.Z);
            Assert.IsTrue(bags.Grab(1, at));
            Assert.AreEqual(0, bags.StowedCount);
        }

        [Test] public void A_Case_Thrown_Into_The_Bay_Counts_When_It_Lands()
        {
            var world = World("city_bus"); var bags = new LooseBags(world);
            var at = At(Aisle(world, bags.BayBackZ + 1f), bags.BayBackZ + 5.5f);       // a throw carries about five metres
            var bag = Carried(bags, at);
            Assert.IsTrue(bags.Throw(1, at, 180f));
            Assert.AreEqual(0, bags.StowedCount, "still in the air");
            for (int i = 0; i < 300; i++) bags.Step(0.02f, 0f, 0f, CrewDoors.Moving, _ => (false, 0f, 0f));
            Assert.IsTrue(bag.Stowed, "came to rest at z " + bag.Z);
        }

        [Test] public void Elsewhere_It_Is_Just_A_Loose_Case()
        {
            var world = World("city_bus"); var bags = new LooseBags(world);
            var at = At(Aisle(world, -1f), -1f);
            var bag = Carried(bags, at);
            Assert.IsTrue(bags.Drop(1, at, 180f, CrewDoors.Moving));
            Assert.IsFalse(bag.Stowed);
            float z = bag.Z;
            for (int i = 0; i < 100; i++) bags.Step(0.02f, 0f, -5f, CrewDoors.Moving, _ => (false, 0f, 0f));
            Assert.Greater(bag.Z, z, "braking slides it forward");
        }
    }
}
