using System;
using TerribleTransit.Contracts;

namespace TerribleTransit.Net
{
    /// <summary>
    /// A18: what the host accepts from a client before any handler sees it. The envelope (EnvelopeValidator) only knows upper
    /// limits shared by both directions; a client says very little, so its messages have exact shapes.
    /// </summary>
    public static class ClientCommandRules
    {
        /// <summary>
        /// Intents only. Money, rank, results and world state have no client-to-host message at all; a new message that clients
        /// send has to be added here, or the host strikes its sender.
        /// </summary>
        public static bool IsClientKind(NetMessageKind kind)
        {
            switch (kind)
            {
                case NetMessageKind.PlayerInput:
                case NetMessageKind.StationOperate:
                case NetMessageKind.GrabIntent:
                case NetMessageKind.ThrowIntent:
                case NetMessageKind.Ping:
                case NetMessageKind.VoteKick:
                case NetMessageKind.EventEnded:       // the game's client extras (DR-0015: own look, resync request)
                case NetMessageKind.Chat: return true;
                default: return false;
            }
        }

        /// <summary>The frame in-shift messages carry (Recovery.EpochSession, which this assembly does not reference).</summary>
        public const byte StampMark = 0xE7;
        public const int StampBytes = 4;

        /// <summary>
        /// Is this a size a real client can send? PlayerInput covers two shapes (depot position and shift controls), so it is only
        /// bounded here and decoded strictly by whoever reads it.
        /// </summary>
        public static bool HasValidShape(NetMessageKind kind, ArraySegment<byte> payload) =>
            HasValidShape(kind, payload.Count) ||
            payload.Count >= StampBytes && payload.Array[payload.Offset] == StampMark && HasValidShape(kind, payload.Count - StampBytes);

        public static bool HasValidShape(NetMessageKind kind, int length)
        {
            switch (kind)
            {
                case NetMessageKind.StationOperate: return length == 2;
                case NetMessageKind.VoteKick: return length == 8;
                case NetMessageKind.EventEnded: return length >= 3 && length <= 64;
                case NetMessageKind.PlayerInput: return length >= 1 && length <= 64;
                case NetMessageKind.GrabIntent:
                case NetMessageKind.ThrowIntent: return length >= 1 && length <= 8;
                default: return true;
            }
        }
    }
}
