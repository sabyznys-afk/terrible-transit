using System;
using System.Runtime.InteropServices;
using System.Text;

namespace TerribleTransit.Steam
{
    /// <summary>
    /// I02: the flat C API of steam_api64 (64-bit Windows), declared by hand.
    ///
    /// UNVERIFIED AGAINST THE REAL SDK. There is no SDK in this repository and none was available: every entry point name,
    /// parameter list and interface version below is written from knowledge of the SDK's public headers and has never been
    /// bound to a library. Before the first real run compare each with sdk/public/steam/steam_api_flat.h and steam_api.h.
    /// Expected SDK: 1.61 or later (older ones need RequestCurrentStats before achievements; it is not called here).
    ///
    /// Without the library the first call throws DllNotFoundException, and a name it does not export throws
    /// EntryPointNotFoundException; <see cref="SteamBackend.TryStart"/> turns both into offline play.
    /// Strings cross the boundary as UTF-8 bytes; C++ bool is one byte.
    /// </summary>
    public sealed class SteamworksNative : ISteamNative
    {
        const string Dll = "steam_api64";
        const CallingConvention Cdecl = CallingConvention.Cdecl;
        const int ErrorBytes = 1024;                                   // SteamErrMsg

        IntPtr _user, _friends, _stats, _storage;

        public bool Init(out string error)
        {
            var message = Marshal.AllocHGlobal(ErrorBytes);
            try
            {
                Marshal.WriteByte(message, 0);
                int result = SteamAPI_InitFlat(message);              // ESteamAPIInitResult, 0 is OK
                if (result != 0) { error = "result " + result + " " + Text(message, ErrorBytes); return false; }
            }
            finally { Marshal.FreeHGlobal(message); }
            try
            {
                // the newest interface version this library exports; the calls used here are the same in each listed one
                _user = Interface("ISteamUser", SteamAPI_SteamUser_v023);
                _friends = Interface("ISteamFriends", SteamAPI_SteamFriends_v018, SteamAPI_SteamFriends_v017);
                _stats = Interface("ISteamUserStats", SteamAPI_SteamUserStats_v013);
                _storage = Interface("ISteamRemoteStorage", SteamAPI_SteamRemoteStorage_v016);
            }
            catch (Exception e) { SteamAPI_Shutdown(); error = e.Message; return false; }
            error = "";
            return true;
        }

        static IntPtr Interface(string name, params Func<IntPtr>[] versions)
        {
            foreach (var accessor in versions)
            {
                try
                {
                    var pointer = accessor();
                    if (pointer != IntPtr.Zero) return pointer;
                }
                catch (EntryPointNotFoundException) { }
            }
            throw new InvalidOperationException("this steam_api64 has no " + name + " version the game knows");
        }

        static byte[] Utf8(string text)
        {
            var bytes = new byte[Encoding.UTF8.GetByteCount(text) + 1];
            Encoding.UTF8.GetBytes(text, 0, text.Length, bytes, 0);
            return bytes;
        }

        static string Text(IntPtr text, int limit = 4096)
        {
            if (text == IntPtr.Zero) return "";
            int length = 0;
            while (length < limit && Marshal.ReadByte(text, length) != 0) length++;
            var bytes = new byte[length];
            Marshal.Copy(text, bytes, 0, length);
            return Encoding.UTF8.GetString(bytes);
        }

        public void Shutdown() { _user = _friends = _stats = _storage = IntPtr.Zero; SteamAPI_Shutdown(); }
        public void RunCallbacks() => SteamAPI_RunCallbacks();
        public bool LoggedOn() => SteamAPI_ISteamUser_BLoggedOn(_user);
        public ulong SteamId() => SteamAPI_ISteamUser_GetSteamID(_user);
        public string PersonaName() => Text(SteamAPI_ISteamFriends_GetPersonaName(_friends));
        public bool SetRichPresence(string key, string value) => SteamAPI_ISteamFriends_SetRichPresence(_friends, Utf8(key), Utf8(value));
        public void ClearRichPresence() => SteamAPI_ISteamFriends_ClearRichPresence(_friends);
        public bool SetAchievement(string id) => SteamAPI_ISteamUserStats_SetAchievement(_stats, Utf8(id));
        public bool GetAchievement(string id, out bool achieved) => SteamAPI_ISteamUserStats_GetAchievement(_stats, Utf8(id), out achieved);
        public bool StoreStats() => SteamAPI_ISteamUserStats_StoreStats(_stats);
        public bool CloudEnabledForAccount() => SteamAPI_ISteamRemoteStorage_IsCloudEnabledForAccount(_storage);
        public bool CloudEnabledForApp() => SteamAPI_ISteamRemoteStorage_IsCloudEnabledForApp(_storage);
        public bool FileExists(string name) => SteamAPI_ISteamRemoteStorage_FileExists(_storage, Utf8(name));
        public int FileSize(string name) => SteamAPI_ISteamRemoteStorage_GetFileSize(_storage, Utf8(name));
        public int FileRead(string name, byte[] buffer) => SteamAPI_ISteamRemoteStorage_FileRead(_storage, Utf8(name), buffer, buffer.Length);
        public bool FileWrite(string name, byte[] data) => SteamAPI_ISteamRemoteStorage_FileWrite(_storage, Utf8(name), data, data.Length);

        // ------------------------------------------------------------ native, UNVERIFIED (see the summary above)
        [DllImport(Dll, CallingConvention = Cdecl)] static extern int SteamAPI_InitFlat(IntPtr outErrMsg);
        [DllImport(Dll, CallingConvention = Cdecl)] static extern void SteamAPI_Shutdown();
        [DllImport(Dll, CallingConvention = Cdecl)] static extern void SteamAPI_RunCallbacks();

        [DllImport(Dll, CallingConvention = Cdecl)] static extern IntPtr SteamAPI_SteamUser_v023();
        [DllImport(Dll, CallingConvention = Cdecl)] static extern IntPtr SteamAPI_SteamFriends_v018();
        [DllImport(Dll, CallingConvention = Cdecl)] static extern IntPtr SteamAPI_SteamFriends_v017();
        [DllImport(Dll, CallingConvention = Cdecl)] static extern IntPtr SteamAPI_SteamUserStats_v013();
        [DllImport(Dll, CallingConvention = Cdecl)] static extern IntPtr SteamAPI_SteamRemoteStorage_v016();

        [DllImport(Dll, CallingConvention = Cdecl)] [return: MarshalAs(UnmanagedType.I1)]
        static extern bool SteamAPI_ISteamUser_BLoggedOn(IntPtr self);
        [DllImport(Dll, CallingConvention = Cdecl)] static extern ulong SteamAPI_ISteamUser_GetSteamID(IntPtr self);

        [DllImport(Dll, CallingConvention = Cdecl)] static extern IntPtr SteamAPI_ISteamFriends_GetPersonaName(IntPtr self);
        [DllImport(Dll, CallingConvention = Cdecl)] [return: MarshalAs(UnmanagedType.I1)]
        static extern bool SteamAPI_ISteamFriends_SetRichPresence(IntPtr self, byte[] key, byte[] value);
        [DllImport(Dll, CallingConvention = Cdecl)] static extern void SteamAPI_ISteamFriends_ClearRichPresence(IntPtr self);

        [DllImport(Dll, CallingConvention = Cdecl)] [return: MarshalAs(UnmanagedType.I1)]
        static extern bool SteamAPI_ISteamUserStats_SetAchievement(IntPtr self, byte[] name);
        [DllImport(Dll, CallingConvention = Cdecl)] [return: MarshalAs(UnmanagedType.I1)]
        static extern bool SteamAPI_ISteamUserStats_GetAchievement(IntPtr self, byte[] name, [MarshalAs(UnmanagedType.I1)] out bool achieved);
        [DllImport(Dll, CallingConvention = Cdecl)] [return: MarshalAs(UnmanagedType.I1)]
        static extern bool SteamAPI_ISteamUserStats_StoreStats(IntPtr self);

        [DllImport(Dll, CallingConvention = Cdecl)] [return: MarshalAs(UnmanagedType.I1)]
        static extern bool SteamAPI_ISteamRemoteStorage_IsCloudEnabledForAccount(IntPtr self);
        [DllImport(Dll, CallingConvention = Cdecl)] [return: MarshalAs(UnmanagedType.I1)]
        static extern bool SteamAPI_ISteamRemoteStorage_IsCloudEnabledForApp(IntPtr self);
        [DllImport(Dll, CallingConvention = Cdecl)] [return: MarshalAs(UnmanagedType.I1)]
        static extern bool SteamAPI_ISteamRemoteStorage_FileExists(IntPtr self, byte[] file);
        [DllImport(Dll, CallingConvention = Cdecl)] static extern int SteamAPI_ISteamRemoteStorage_GetFileSize(IntPtr self, byte[] file);
        [DllImport(Dll, CallingConvention = Cdecl)]
        static extern int SteamAPI_ISteamRemoteStorage_FileRead(IntPtr self, byte[] file, [Out] byte[] data, int bytesToRead);
        [DllImport(Dll, CallingConvention = Cdecl)] [return: MarshalAs(UnmanagedType.I1)]
        static extern bool SteamAPI_ISteamRemoteStorage_FileWrite(IntPtr self, byte[] file, byte[] data, int bytes);
    }
}
