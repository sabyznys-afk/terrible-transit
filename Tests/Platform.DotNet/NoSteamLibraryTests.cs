using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Platform;

namespace TerribleTransit.Steam.Tests
{
    /// <summary>
    /// The real P/Invoke layer on a machine that has no steam_api64: the load really fails here. Plain .NET only, not an
    /// EditMode test: in an editor with the DLL installed this would start Steam.
    /// </summary>
    public sealed class NoSteamLibraryTests
    {
        [Test] public void The_real_native_layer_without_the_library_leaves_the_game_offline()
        {
            var service = new PlatformService(null, new SteamBackend(new SteamworksNative()));
            Assert.IsTrue(service.Initialize().IsOk);
            Assert.AreEqual(PlatformState.Offline, service.State);
            StringAssert.Contains("steam_api64", service.Problem);
            service.RunCallbacks(); service.Shutdown();
        }
    }
}
