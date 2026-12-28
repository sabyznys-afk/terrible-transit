using UnityEngine;

namespace TerribleTransit.UI.Runtime
{
    /// <summary>
    /// The one entrance animation of the interface: a short fade with a small slide, on unscaled time (the title stands at time scale 0).
    /// With reduced motion nothing travels; the fade stays. It runs only while an element is arriving and then switches itself off.
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public sealed class UiMotion : MonoBehaviour
    {
        /// <summary>Set from the reduced-motion setting.</summary>
        public static bool Reduced;

        RectTransform _rt;
        CanvasGroup _group;
        Vector2 _rest, _from;
        float _age, _length;
        bool _running;

        /// <summary>Fade <paramref name="target"/> in, arriving from <paramref name="offset"/> units away.</summary>
        public static void Appear(RectTransform target, Vector2 offset, float length = UiMetrics.MotionBase)
        {
            var m = target.GetComponent<UiMotion>();
            if (m == null) m = target.gameObject.AddComponent<UiMotion>();
            m.Begin(offset, length);
        }

        void Begin(Vector2 offset, float length)
        {
            if (_running) Finish();
            _rt = (RectTransform)transform; _group = GetComponent<CanvasGroup>();
            _rest = _rt.anchoredPosition; _from = Reduced ? Vector2.zero : offset; _length = Mathf.Max(0.01f, length); _age = 0f;
            _running = true; enabled = true;
            Pose(0f);
        }

        void Pose(float t)
        {
            float eased = 1f - (1f - t) * (1f - t) * (1f - t);
            _group.alpha = eased;
            if (_from != Vector2.zero) _rt.anchoredPosition = _rest + _from * (1f - eased);
        }

        void Finish()
        {
            Pose(1f); _running = false; enabled = false;
        }

        void Update()
        {
            if (!_running) { enabled = false; return; }
            _age += Time.unscaledDeltaTime;
            if (_age >= _length) Finish(); else Pose(_age / _length);
        }

        void OnDisable() { if (_running) Finish(); }
    }
}
