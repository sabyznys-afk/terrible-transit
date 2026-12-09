using System;
using NUnit.Framework;
using TerribleTransit.Contracts.Reference;

namespace TerribleTransit.Contracts.Tests
{
    public sealed class LoopbackTransportTests : TransportContractTests
    {
        protected override void CreatePair(out ITransportAdapter host, out ITransportAdapter client, out Action pump)
        { var n = new LoopbackNetwork(); var h = n.CreateEndpoint(); var c = n.CreateEndpoint(); host = h; client = c; pump = () => { h.Poll(); c.Poll(); }; }
    }
    public sealed class BodyBudgetTests : BodyBudgetContractTests { protected override IBodyBudget Create() => new BodyBudget(); }
    public sealed class SaveServiceTests : SaveServiceContractTests
    {
        protected override ISaveService Create(out Action corruptPrimary)
        {
            var fs = new MemoryFileSystem(); long t = 1000;
            corruptPrimary = () => { var b = fs.Files["co1.sav"]; b[b.Length - 1] ^= 0xFF; };
            return new SaveService(fs, 1, () => t++);
        }
    }
    public sealed class SeededEventDirectorTests : EventDirectorContractTests { protected override IEventDirector Create() => new SeededEventDirector(); }
    public sealed class MockPlatformTests : PlatformContractTests { protected override IPlatformService Create() => new MockPlatform(); }
    public sealed class StraightRouteTests : RouteSourceContractTests { protected override IRouteSource Create(int chunks) => new StraightRouteSource(chunks); }
}
