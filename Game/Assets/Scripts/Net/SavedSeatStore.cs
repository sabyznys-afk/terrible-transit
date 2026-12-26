using System;
using System.IO;
using TerribleTransit.Contracts;

namespace TerribleTransit.Net
{
    /// <summary>What a client needs to come back to its seat: the host's secret, where the host is and the name it joined with.</summary>
    public struct SavedSeat { public RejoinToken Token; public string Address; public int Port; public string Name; }

    /// <summary>
    /// A02: keeps that seat where a killed or restarted game finds it again, in a folder the caller chooses; with no folder
    /// (unattended and test runs) it lives in memory only. The folder belongs to one running game at a time: a second copy on
    /// the same machine keeps its own seat in memory, so it can never come back as the first one's player. A disk that refuses
    /// is not an error, the seat then lasts as long as the game does. The secret is stored unencrypted (it travels that way
    /// too) and is never written to a log.
    /// </summary>
    public sealed class SavedSeatStore : IDisposable
    {
        const byte Version = 1;
        readonly string _folder, _file;
        FileStream _lock; SavedSeat? _held; bool _closed;

        public SavedSeatStore(string folder)
        {
            if (string.IsNullOrEmpty(folder)) return;
            _folder = folder; _file = Path.Combine(folder, "seat.bin");
        }

        /// <summary>Remember the seat. Call again while the link is up: the rejoin window counts from the last time it was seen alive.</summary>
        public void Keep(RejoinToken token, string address, int port, string name, long seenAliveUnixMs)
        {
            if (_closed || string.IsNullOrEmpty(token.Value)) return;
            var seat = new SavedSeat
            {
                Token = new RejoinToken(token.Value, token.IssuedUnixMs, seenAliveUnixMs + RejoinToken.RejoinWindowSeconds * 1000L, token.Player),
                Address = address ?? "", Port = port, Name = name ?? ""
            };
            _held = seat;
            if (!Own()) return;
            try
            {
                var next = _file + ".new";
                File.WriteAllBytes(next, Encode(seat));
                if (File.Exists(_file)) File.Replace(next, _file, null); else File.Move(next, _file);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        /// <summary>The seat that can still be taken back; an expired one is thrown away.</summary>
        public bool TryGet(long nowUnixMs, out SavedSeat seat)
        {
            seat = default;
            if (_closed) return false;
            if (!_held.HasValue) _held = Load();
            if (!_held.HasValue) return false;
            if (nowUnixMs >= _held.Value.Token.ExpiresUnixMs) { Forget(); return false; }
            seat = _held.Value;
            return true;
        }

        public void Forget()
        {
            if (_closed) return;
            _held = null;
            if (_file == null || !File.Exists(_file) || !Own()) return;
            try { File.Delete(_file); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        /// <summary>Lets the folder go; the file stays for the next start.</summary>
        public void Dispose() { _closed = true; _held = null; _lock?.Dispose(); _lock = null; }

        // held open until the game ends; the system lets go of it for a game that was killed
        bool Own()
        {
            if (_file == null) return false;
            if (_lock != null) return true;
            try
            {
                Directory.CreateDirectory(_folder);
                _lock = new FileStream(Path.Combine(_folder, "seat.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
                return true;
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        SavedSeat? Load()
        {
            if (_file == null || !File.Exists(_file) || !Own()) return null;
            try { return Decode(File.ReadAllBytes(_file)); }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
        }

        static byte[] Encode(in SavedSeat s)
        {
            var w = new ByteWriter();
            w.U8(Version); w.Str(s.Token.Value, 64); w.U64(s.Token.Player.Value); w.U64((ulong)s.Token.IssuedUnixMs); w.U64((ulong)s.Token.ExpiresUnixMs);
            w.Str(s.Address, 64); w.I32(s.Port); w.Str(s.Name, 64);
            return w.ToArray();
        }

        static SavedSeat? Decode(byte[] data)
        {
            var r = new ByteReader(data);
            if (r.U8() != Version) return null;
            string value = r.Str(); ulong player = r.U64(); long issued = (long)r.U64(), expires = (long)r.U64();
            string address = r.Str(); int port = r.I32(); string name = r.Str();
            if (!r.Ok || !r.AtEnd || value.Length == 0 || port <= 0 || port > 65535) return null;
            return new SavedSeat { Token = new RejoinToken(value, issued, expires, new PlayerId(player)), Address = address, Port = port, Name = name };
        }
    }
}
