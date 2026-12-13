using System.Collections.Generic;
using UnityEngine;

namespace TerribleTransit.WN
{
    /// <summary>
    /// Distance-based district visibility streaming for large city worlds. Keeps nearby detailed
    /// Layer A/B blocks active while distant terrain, bridges, and Layer C/D skylines remain visible.
    /// </summary>
    public sealed class MegacityDistrictStreamer : MonoBehaviour
    {
        [System.Serializable]
        public sealed class DistrictVolume
        {
            public string Name;
            public GameObject Root;
            public Vector3 Center;
            public float Radius = 420f;
        }

        public Transform Target;
        public float CheckIntervalSeconds = 0.25f;
        public float HysteresisMeters = 45f;
        public List<DistrictVolume> Districts = new List<DistrictVolume>();

        float _timer;

        public void Register(string name, GameObject root, Vector3 center, float radius = 420f)
        {
            if (root == null) return;
            Districts.Add(new DistrictVolume { Name = name, Root = root, Center = center, Radius = radius });
        }

        public void EvaluateNow()
        {
            var t = Target != null ? Target : (Camera.main != null ? Camera.main.transform : null);
            if (t == null) return;
            Vector3 p = t.position;
            foreach (var d in Districts)
            {
                if (d.Root == null) continue;
                float dist = Vector2.Distance(new Vector2(p.x, p.z), new Vector2(d.Center.x, d.Center.z));
                bool wasActive = d.Root.activeSelf;
                float cutoff = wasActive ? d.Radius + HysteresisMeters : d.Radius;
                bool wantActive = dist <= cutoff;
                if (wasActive != wantActive) d.Root.SetActive(wantActive);
            }
        }

        void Update()
        {
            _timer += Time.unscaledDeltaTime;
            if (_timer < CheckIntervalSeconds) return;
            _timer = 0f;
            EvaluateNow();
        }
    }
}
