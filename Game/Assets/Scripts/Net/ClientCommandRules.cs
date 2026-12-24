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
        /// Is this a size a real client can send? PlayerInput covers two shapes (depot position and shift controls), so it is only
        /// bounded here and decoded strictly by whoever reads it.
        /// </summary>
        public static bool HasValidShape(NetMessageKind kind, int length)
        {
            switch (kind)
            {
                case NetMessageKind.StationOperate: return length == 2;
                case NetMessageKind.PlayerInput: return length >= 1 && length <= 64;
                case NetMessageKind.GrabIntent:
                case NetMessageKind.ThrowIntent: return length >= 1 && length <= 8;
                default: return true;
            }
        }
    }
}
