using System;
using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>Moves the cabin shell after everything else in a physics step, so it goes where the bus got to in THIS step. Moved
    /// earlier, falling bodies are drawn a step behind the bus (0.3 m at 50 km/h) and stick into its walls and seats.</summary>
    [DefaultExecutionOrder(1000)]
    public sealed class RagdollWorldStep : MonoBehaviour
    {
        public Action<float> Step;
        void FixedUpdate() => Step?.Invoke(Time.fixedDeltaTime);
    }
}
