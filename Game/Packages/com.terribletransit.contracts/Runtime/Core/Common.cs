// Terrible Transit Co. contracts v1.1 - core types. No UnityEngine. C# 9 compatible (Unity 6).
using System;

namespace TerribleTransit.Contracts
{
    /// <summary>Semantic versioning of the contract assembly. Breaking change = Major++ and lead approval (AGENTS.md).</summary>
    public static class ContractVersion
    {
        public const int Major = 1;
        public const int Minor = 1;
        public const string Tag = "1.1.0";
        /// <summary>Wire protocol version carried in every NetEnvelope. Bump on any wire-format change.</summary>
        public const byte WireProtocol = 1;
    }

    public readonly struct Float3 : IEquatable<Float3>
    {
        public readonly float X, Y, Z;
        public Float3(float x, float y, float z) { X = x; Y = y; Z = z; }
        public static Float3 Zero => new Float3(0, 0, 0);
        public float SqrMagnitude => X * X + Y * Y + Z * Z;
        public static Float3 operator +(Float3 a, Float3 b) => new Float3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
        public static Float3 operator -(Float3 a, Float3 b) => new Float3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        public static Float3 operator *(Float3 a, float s) => new Float3(a.X * s, a.Y * s, a.Z * s);
        public static Float3 Lerp(Float3 a, Float3 b, float t) => a + (b - a) * t;
        public bool Equals(Float3 o) => X == o.X && Y == o.Y && Z == o.Z;
        public override bool Equals(object obj) => obj is Float3 f && Equals(f);
        public override int GetHashCode() => (X.GetHashCode() * 397 ^ Y.GetHashCode()) * 397 ^ Z.GetHashCode();
        public override string ToString() => $"({X:0.###},{Y:0.###},{Z:0.###})";
    }

    /// <summary>Identifies a human player in a session. Value 0 (None) means "Clunky Auto" / nobody.</summary>
    public readonly struct PlayerId : IEquatable<PlayerId>, IComparable<PlayerId>
    {
        public readonly ulong Value;
        public PlayerId(ulong v) { Value = v; }
        public static PlayerId None => default;
        public bool IsNone => Value == 0;
        public bool Equals(PlayerId o) => Value == o.Value;
        public override bool Equals(object obj) => obj is PlayerId p && Equals(p);
        public override int GetHashCode() => Value.GetHashCode();
        public int CompareTo(PlayerId o) => Value.CompareTo(o.Value);
        public static bool operator ==(PlayerId a, PlayerId b) => a.Value == b.Value;
        public static bool operator !=(PlayerId a, PlayerId b) => a.Value != b.Value;
        public override string ToString() => IsNone ? "P:none" : "P:" + Value;
    }

    public enum StationId { Driver, Navigator, Conductor, DoorOperator, Mechanic, RoofOperator, Entertainer, Supervisor }
    public enum BusType { Minibus, CityBus, RegionalCoach, HighwayCoach, PartyBus }
    public enum Currency { Cash, Reputation, ChaosStamps }

    /// <summary>
    /// Stable error vocabulary. Contracts never throw across a lane boundary for expected failures;
    /// they return Result/Result&lt;T&gt;. Exceptions mean programmer error (ArgumentNull etc.) only.
    /// Numeric values are part of the wire/log format: append only, never renumber.
    /// </summary>
    public enum ErrorCode
    {
        Ok = 0, Unknown = 1, InvalidState = 2, InvalidArgument = 3, NotFound = 4, Timeout = 5,
        Denied = 6, VersionMismatch = 7, SessionFull = 8, Malformed = 9, Oversize = 10, RateLimited = 11,
        Corrupt = 12, Unsupported = 13, Conflict = 14, Io = 15, Cancelled = 16, Duplicate = 17, Expired = 18, QuotaExceeded = 19
    }

    public readonly struct Result
    {
        public readonly ErrorCode Code;
        public readonly string Detail;
        public Result(ErrorCode code, string detail = null) { Code = code; Detail = detail; }
        public bool IsOk => Code == ErrorCode.Ok;
        public static Result Ok => default;
        public static Result Fail(ErrorCode code, string detail = null) => new Result(code, detail);
        public override string ToString() => IsOk ? "Ok" : Code + (Detail != null ? ": " + Detail : "");
    }

    public readonly struct Result<T>
    {
        public readonly T Value;
        public readonly ErrorCode Code;
        public readonly string Detail;
        public Result(T value, ErrorCode code, string detail) { Value = value; Code = code; Detail = detail; }
        public bool IsOk => Code == ErrorCode.Ok;
        public static Result<T> Ok(T v) => new Result<T>(v, ErrorCode.Ok, null);
        public static Result<T> Fail(ErrorCode code, string detail = null) => new Result<T>(default, code, detail);
        public Result AsResult() => new Result(Code, Detail);
    }
}
