using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>
    /// The code-made emotes (candidates, no animation clips): a small movement of the whole crew figure over the emote's time.
    /// Pure; every emote starts and ends at rest.
    /// </summary>
    public static class EmoteMotion
    {
        public static void Sample(string emoteId, float time, float seconds, out Vector3 offset, out Vector3 euler)
        {
            offset = Vector3.zero; euler = Vector3.zero;
            if (seconds <= 0f || time <= 0f || time >= seconds) return;
            float u = time / seconds, env = Mathf.Sin(Mathf.PI * u);
            switch (emoteId)
            {
                case "emote.wave": euler.z = env * Mathf.Sin(u * Mathf.PI * 6f) * 16f; break;
                case "emote.point": euler.x = env * 12f; offset.z = env * 0.12f; break;
                case "emote.thumbs_up": offset.y = Mathf.Abs(Mathf.Sin(u * Mathf.PI * 2f)) * 0.16f; break;
                case "emote.shrug": offset.y = env * 0.08f; euler.z = Mathf.Sin(u * Mathf.PI * 2f) * 9f; break;
                case "emote.cheer": offset.y = Mathf.Abs(Mathf.Sin(u * Mathf.PI * 3f)) * 0.22f; break;
                case "emote.bow": euler.x = env * 40f; break;
                case "emote.honk": euler.y = Mathf.Sin(u * Mathf.PI * 4f) * 28f; break;
                case "emote.dance": euler.y = u * 360f; offset.y = Mathf.Abs(Mathf.Sin(u * Mathf.PI * 6f)) * 0.12f; break;
            }
        }
    }
}
