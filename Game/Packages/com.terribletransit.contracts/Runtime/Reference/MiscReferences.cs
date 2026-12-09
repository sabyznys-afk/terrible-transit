using System;
using System.Collections.Generic;

namespace TerribleTransit.Contracts.Reference
{
    /// <summary>Straight-line route along +Z for tests and for lanes that need an IRouteSource before real chunks exist.</summary>
    public sealed class StraightRouteSource : IRouteSource
    {
        private readonly HashSet<int> _loaded = new HashSet<int>();
        public StraightRouteSource(int chunks, string id = "test") { ChunkCount = chunks; RouteId = id; }
        public string RouteId { get; }
        public int ChunkCount { get; }
        public float TotalLengthMeters => ChunkCount * RouteConstants.ChunkLengthMeters;
        public Result<ChunkInfo> GetChunk(int index) => index < 0 || index >= ChunkCount ? Result<ChunkInfo>.Fail(ErrorCode.NotFound, "chunk")
            : Result<ChunkInfo>.Ok(new ChunkInfo { Index = index, Id = RouteId + "_" + index, Stage = 1, LengthMeters = RouteConstants.ChunkLengthMeters, ContentHash = (uint)index, StopCount = 1 });
        private int C(int i) => Math.Max(0, Math.Min(ChunkCount - 1, i));
        private static float T(float t) => Math.Max(0f, Math.Min(1f, t));
        public RoutePoint Sample(int chunkIndex, float t) => new RoutePoint { Position = new Float3(0, 0, (C(chunkIndex) + T(t)) * RouteConstants.ChunkLengthMeters), Tangent = new Float3(0, 0, 1), Up = new Float3(0, 1, 0), Curvature = 0 };
        public Float3 SampleCenterline(int chunkIndex, float t) => Sample(chunkIndex, t).Position;
        public IReadOnlyList<float> StopPositions(int chunkIndex) => new[] { 0.5f };
        public Result EnsureLoaded(int chunkIndex) { if (chunkIndex < 0 || chunkIndex >= ChunkCount) return Result.Fail(ErrorCode.NotFound); _loaded.Add(chunkIndex); return Result.Ok; }
        public bool IsLoaded(int chunkIndex) => _loaded.Contains(chunkIndex);
        public void Release(int chunkIndex) { _loaded.Remove(chunkIndex); }
        public Result Validate(List<string> issues) => Result.Ok;
    }

    /// <summary>Economy rules that are contract-level: bonus cap and duplicate-reward protection. Balance numbers live in E01/E05.</summary>
    public sealed class EconomyCore : IEconomyService
    {
        private readonly double[] _bal = new double[3];
        private readonly HashSet<string> _rewards = new HashSet<string>(StringComparer.Ordinal);
        public event Action<Currency, double> Changed;
        public double Get(Currency c) => _bal[(int)c];
        public float StarsRolling => 0f;
        public int Rank => 1;
        public Result<FareBreakdown> AwardFare(string rewardId, double baseFare, double chaosBonusRaw)
        {
            if (string.IsNullOrEmpty(rewardId) || baseFare < 0 || double.IsNaN(baseFare) || double.IsNaN(chaosBonusRaw)) return Result<FareBreakdown>.Fail(ErrorCode.InvalidArgument);
            if (!_rewards.Add(rewardId)) return Result<FareBreakdown>.Ok(new FareBreakdown(baseFare, 0, 0, 0, true));
            double cap = baseFare * EconomyConstants.ChaosBonusCap;
            double applied = Math.Max(0, Math.Min(chaosBonusRaw, cap));
            double total = baseFare + applied;
            _bal[(int)Currency.Cash] += total; Changed?.Invoke(Currency.Cash, _bal[(int)Currency.Cash]);
            return Result<FareBreakdown>.Ok(new FareBreakdown(baseFare, applied, Math.Max(0, chaosBonusRaw - applied), total, false));
        }
        public Result TrySpend(Currency c, double amount, string reason)
        {
            if (amount < 0 || double.IsNaN(amount)) return Result.Fail(ErrorCode.InvalidArgument);
            if (_bal[(int)c] < amount) return Result.Fail(ErrorCode.Denied, "insufficient");
            _bal[(int)c] -= amount; Changed?.Invoke(c, _bal[(int)c]); return Result.Ok;
        }
    }

    /// <summary>In-memory IPlatformService with Steam-like semantics (offline queue omitted; conflict flow included).</summary>
    public sealed class MockPlatform : IPlatformService
    {
        private readonly HashSet<string> _ach = new HashSet<string>();
        private readonly Dictionary<string, byte[]> _local = new Dictionary<string, byte[]>(), _remote = new Dictionary<string, byte[]>();
        private readonly Dictionary<string, uint> _lastSynced = new Dictionary<string, uint>();
        public readonly List<string> Timeline = new List<string>();
        public readonly Dictionary<string, string> Presence = new Dictionary<string, string>();
        public PlatformState State { get; private set; } = PlatformState.Uninitialized;
        public PlayerId LocalUser => new PlayerId(76561190000000001UL);
        public string LocalUserName => "TestUser";
        public bool CloudEnabled => true;
        public event Action<string> JoinRequested;
        public event Action<CloudConflict> CloudConflictDetected;
        public Result Initialize() { if (State != PlatformState.Uninitialized) return Result.Fail(ErrorCode.InvalidState); State = PlatformState.Online; return Result.Ok; }
        public void Shutdown() { State = PlatformState.Uninitialized; }
        public void RunCallbacks() { }
        private bool On => State == PlatformState.Online;
        public Result SetRichPresence(string k, string v) { if (!On) return Result.Fail(ErrorCode.InvalidState); Presence[k] = v; return Result.Ok; }
        public Result ClearRichPresence() { Presence.Clear(); return Result.Ok; }
        public Result UnlockAchievement(string id) { if (!On) return Result.Fail(ErrorCode.InvalidState); _ach.Add(id); return Result.Ok; }
        public Result<bool> IsAchievementUnlocked(string id) => On ? Result<bool>.Ok(_ach.Contains(id)) : Result<bool>.Fail(ErrorCode.InvalidState);
        public Result TimelineMarker(string title, double offset) { if (!On) return Result.Fail(ErrorCode.InvalidState); Timeline.Add(title); return Result.Ok; }
        public Result<string> CreateJoinTicket() => On ? Result<string>.Ok("ticket:" + LocalUser.Value) : Result<string>.Fail(ErrorCode.InvalidState);
        public void SimulateInvite(string ticket) => JoinRequested?.Invoke(ticket);
        public void SimulateRemoteChange(string name, byte[] data) { _remote[name] = data; }
        private static uint Crc(byte[] d) => Crc32.Compute(d, 0, d.Length);
        public Result CloudWrite(string name, byte[] data)
        {
            if (!On) return Result.Fail(ErrorCode.InvalidState);
            if (_remote.TryGetValue(name, out var rem) && _lastSynced.TryGetValue(name, out var ls) && Crc(rem) != ls && Crc(rem) != Crc(data))
            {
                _local[name] = data;
                CloudConflictDetected?.Invoke(new CloudConflict { Name = name, Local = new CloudFileInfo { Name = name, SizeBytes = data.Length, Crc32 = Crc(data) }, Remote = new CloudFileInfo { Name = name, SizeBytes = rem.Length, Crc32 = Crc(rem) } });
                return Result.Fail(ErrorCode.Conflict, name);
            }
            _local[name] = data; _remote[name] = data; _lastSynced[name] = Crc(data); return Result.Ok;
        }
        public Result<byte[]> CloudRead(string name) => _remote.TryGetValue(name, out var d) ? Result<byte[]>.Ok((byte[])d.Clone()) : Result<byte[]>.Fail(ErrorCode.NotFound, name);
        public Result<CloudFileInfo> CloudStat(string name) => _remote.TryGetValue(name, out var d) ? Result<CloudFileInfo>.Ok(new CloudFileInfo { Name = name, SizeBytes = d.Length, Crc32 = Crc(d) }) : Result<CloudFileInfo>.Fail(ErrorCode.NotFound);
        public Result ResolveConflict(string name, CloudChoice choice)
        {
            if (!_local.TryGetValue(name, out var loc) || !_remote.TryGetValue(name, out var rem)) return Result.Fail(ErrorCode.NotFound);
            var keep = choice == CloudChoice.KeepLocal ? loc : rem; var drop = choice == CloudChoice.KeepLocal ? rem : loc;
            _local[name + ".conflict"] = drop; _local[name] = keep; _remote[name] = keep; _lastSynced[name] = Crc(keep); return Result.Ok;
        }
        public bool HasConflictBackup(string name) => _local.ContainsKey(name + ".conflict");
    }
}
