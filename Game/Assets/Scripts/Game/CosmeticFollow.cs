using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>
    /// Keeps a worn cosmetic on a bone of the crew figure while keeping the figure's own orientation: rig bones have arbitrary axes and scales,
    /// the cosmetic models are built upright and in metres. The object is a child of the figure, so it hides and moves with it.
    /// </summary>
    [DefaultExecutionOrder(100)]          // after the animator and the figure's own corrections
    public sealed class CosmeticFollow : MonoBehaviour
    {
        public Transform Figure, Bone;
        /// <summary>From the bone, along the figure's axes, in the figure's units.</summary>
        public Vector3 Offset;

        public void Apply()
        {
            if (Figure == null || Bone == null) return;
            transform.SetPositionAndRotation(Bone.position + Figure.TransformVector(Offset), Figure.rotation);
        }

        void LateUpdate() => Apply();
    }
}
