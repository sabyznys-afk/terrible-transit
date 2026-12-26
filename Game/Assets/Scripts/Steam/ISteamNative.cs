namespace TerribleTransit.Steam
{
    /// <summary>
    /// I02: the native Steam calls <see cref="SteamBackend"/> needs, one to one, so that its logic is tested with a fake.
    /// Any member may throw (no library, a library of another SDK version). The other members are only called between a
    /// successful <see cref="Init"/> and <see cref="Shutdown"/>.
    /// </summary>
    public interface ISteamNative
    {
        /// <summary>False with Steam's reason; then nothing is left running.</summary>
        bool Init(out string error);
        void Shutdown();
        void RunCallbacks();
        bool LoggedOn();
        ulong SteamId();
        string PersonaName();
        bool SetRichPresence(string key, string value);
        void ClearRichPresence();
        bool SetAchievement(string id);
        /// <summary>False when Steam does not know the id.</summary>
        bool GetAchievement(string id, out bool achieved);
        bool StoreStats();
        bool CloudEnabledForAccount();
        bool CloudEnabledForApp();
        bool FileExists(string name);
        int FileSize(string name);
        /// <summary>Returns the number of bytes read into the buffer.</summary>
        int FileRead(string name, byte[] buffer);
        bool FileWrite(string name, byte[] data);
    }
}
