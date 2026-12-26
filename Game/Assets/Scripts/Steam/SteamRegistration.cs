using System;
using TerribleTransit.Platform;

namespace TerribleTransit.Steam
{
    /// <summary>
    /// I02: plugs the adapter into <see cref="SteamBackends.Factory"/>. A build does this on its own only with the scripting
    /// define TT_STEAM; without it the game never touches the Steam library.
    /// </summary>
    public static class SteamRegistration
    {
        public static void Register() =>
            SteamBackends.Factory = () => new SteamBackend(new SteamworksNative(), Environment.GetCommandLineArgs());

#if TT_STEAM && UNITY_5_3_OR_NEWER
        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void RegisterAtStartup() => Register();
#endif
    }
}
