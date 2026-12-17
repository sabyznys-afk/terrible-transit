using System;
using TerribleTransit.Contracts;

namespace TerribleTransit.UI
{
    /// <summary>The eight pings of the wheel (F-023). Order = sector order, clockwise from the top. Append only: the index may later go on the wire.</summary>
    public enum PingKind { Go, Look, Danger, Help, Stop, Thanks, Wait, Cheer }

    /// <summary>What the wheel produces when the player confirms a sector. LOCAL only: there is no network message for pings yet (a later unit adds it).</summary>
    public readonly struct PingRequest
    {
        public readonly PlayerId Player; public readonly PingKind Kind; public readonly int Sequence;
        public PingRequest(PlayerId player, PingKind kind, int sequence) { Player = player; Kind = kind; Sequence = sequence; }
    }

    /// <summary>
    /// Ping wheel logic (F03, F-023): eight 45 degree sectors, sector 0 centred straight up, clockwise. Mouse or stick direction picks a sector once
    /// it is beyond the dead zone; left/right buttons step through sectors for players without a stick (accessibility). Releasing or confirming sends one
    /// request, rate limited. Pure C#, engine-free; time is passed in. Numbers are PROVISIONAL.
    /// </summary>
    public sealed class PingWheelModel
    {
        public const int Sectors = 8;
        public const float DeadZone = 0.35f;            // fraction of the wheel radius
        public const double MinSecondsBetweenPings = 1.0;
        public const string BusTopic = "ping.local";    // IUiBus topic; payload is a PingRequest

        readonly PlayerId _player; int _sequence; double _lastSent = double.NegativeInfinity;
        public bool IsOpen { get; private set; }
        /// <summary>-1 while nothing is selected.</summary>
        public int Selected { get; private set; } = -1;
        public PingKind? SelectedKind => Selected < 0 ? (PingKind?)null : (PingKind)Selected;
        public event Action<PingRequest> Requested;

        public PingWheelModel(PlayerId player) { _player = player; }

        public static string LabelKey(PingKind k) => "hud.ping." + k.ToString().ToLowerInvariant();

        public void Open() { IsOpen = true; Selected = -1; }
        public void Cancel() { IsOpen = false; Selected = -1; }

        /// <summary>Sector for a direction (x right, y up) whose length is relative to the wheel radius (a unit stick vector, or the pointer offset divided by the wheel radius). -1 inside the dead zone or for a non-finite vector.</summary>
        public static int SectorOf(float x, float y)
        {
            if (float.IsNaN(x) || float.IsNaN(y) || float.IsInfinity(x) || float.IsInfinity(y)) return -1;
            if (Math.Sqrt(x * (double)x + y * (double)y) < DeadZone) return -1;
            double deg = Math.Atan2(x, y) * 180.0 / Math.PI;            // 0 = up, clockwise positive
            if (deg < 0) deg += 360.0;
            return (int)Math.Floor((deg + 22.5) / 45.0) % Sectors;
        }

        /// <summary>Pointer or stick moved. Inside the dead zone the selection is kept (no flicker when the stick springs back through the centre).</summary>
        public void Aim(float x, float y)
        {
            if (!IsOpen) return;
            int s = SectorOf(x, y); if (s >= 0) Selected = s;
        }

        /// <summary>Step the selection (+1 clockwise, -1 anticlockwise); starts at the top sector.</summary>
        public void Step(int direction)
        {
            if (!IsOpen || direction == 0) return;
            Selected = Selected < 0 ? 0 : ((Selected + Math.Sign(direction)) % Sectors + Sectors) % Sectors;
        }

        /// <summary>Confirm (button release or click). Sends the selected ping if there is one and the rate limit allows, then closes the wheel.</summary>
        public Result Confirm(double now)
        {
            if (!IsOpen) return Result.Fail(ErrorCode.InvalidState, "wheel is closed");
            if (Selected < 0) { Cancel(); return Result.Fail(ErrorCode.InvalidArgument, "nothing selected"); }
            if (now - _lastSent < MinSecondsBetweenPings) { Cancel(); return Result.Fail(ErrorCode.RateLimited, "ping rate limit"); }
            var req = new PingRequest(_player, (PingKind)Selected, ++_sequence);
            _lastSent = now; Cancel();
            Requested?.Invoke(req);
            return Result.Ok;
        }
    }
}
