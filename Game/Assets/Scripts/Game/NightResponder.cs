using UnityEngine;
using UnityEngine.Rendering;

namespace TerribleTransit.Game
{
    /// <summary>
    /// DR-0034: the police car or ambulance that pulls up behind the bus: a few boxes and a flashing light, made in code. It is only a
    /// picture: it collides with nothing and decides nothing.
    /// </summary>
    public sealed class NightResponder
    {
        /// <summary>It is seen from this many seconds before it is due.</summary>
        public const int ApproachSeconds = 8;
        const float StaySeconds = 12f, DriveInSeconds = 2f, DriveInM = 14f;

        public GameObject Root { get; private set; }
        Renderer _left, _right;
        Light _light;
        Vector3 _at, _back;
        float _age, _stay;

        public static NightResponder Create(bool ambulance, Transform bus, float behind)
        {
            var r = new NightResponder { Root = new GameObject(ambulance ? "NightAmbulance" : "NightPolice") };
            var forward = bus.forward; forward.y = 0f; forward.Normalize();
            r._at = bus.position + forward * behind; r._back = -forward * DriveInM;
            r.Root.transform.SetPositionAndRotation(r._at + r._back, Quaternion.LookRotation(forward));
            var body = ambulance ? new Color(0.92f, 0.93f, 0.9f) : new Color(0.1f, 0.14f, 0.3f);
            var glass = new Color(0.12f, 0.16f, 0.2f);
            r.Box("body", new Vector3(0f, 0.85f, 0f), new Vector3(2f, 0.9f, 4.6f), body);
            r.Box("cab", new Vector3(0f, ambulance ? 1.75f : 1.55f, ambulance ? -0.5f : -0.2f), new Vector3(1.9f, ambulance ? 1.1f : 0.6f, ambulance ? 2.8f : 2.2f), ambulance ? body : glass);
            r.Box("stripe", new Vector3(0f, 0.9f, 0f), new Vector3(2.02f, 0.2f, 4.62f), ambulance ? new Color(0.85f, 0.12f, 0.1f) : new Color(0.95f, 0.85f, 0.15f));
            for (int i = 0; i < 4; i++)
                r.Box("wheel" + i, new Vector3((i & 1) == 0 ? -0.95f : 0.95f, 0.35f, i < 2 ? -1.5f : 1.5f), new Vector3(0.3f, 0.7f, 0.7f), glass);
            float top = ambulance ? 2.42f : 1.98f;
            r._left = r.Box("lamp_left", new Vector3(-0.45f, top, 0.2f), new Vector3(0.6f, 0.2f, 0.3f), Color.blue);
            r._right = r.Box("lamp_right", new Vector3(0.45f, top, 0.2f), new Vector3(0.6f, 0.2f, 0.3f), Color.red);
            var lamp = new GameObject("flash"); lamp.transform.SetParent(r.Root.transform, false); lamp.transform.localPosition = new Vector3(0f, top + 0.5f, 0f);
            r._light = lamp.AddComponent<Light>(); r._light.type = LightType.Point; r._light.range = 14f; r._light.intensity = 3f; r._light.shadows = LightShadows.None;
            r.Stay();
            return r;
        }

        /// <summary>Keep it here: it leaves a while after the last call.</summary>
        public void Stay() { _stay = StaySeconds; if (Root != null) Root.SetActive(true); }

        public void Tick(float dt)
        {
            if (Root == null || !Root.activeSelf) return;
            _age += dt; _stay -= dt;
            if (_stay <= 0f) { Root.SetActive(false); _age = 0f; return; }
            float left = 1f - Mathf.Clamp01(_age / DriveInSeconds);
            Root.transform.position = _at + _back * (left * left);
            bool blue = Mathf.Repeat(_age, 0.6f) < 0.3f;
            _left.enabled = blue; _right.enabled = !blue;
            _light.color = blue ? new Color(0.2f, 0.4f, 1f) : new Color(1f, 0.15f, 0.1f);
        }

        public void Remove() { if (Root != null) Object.Destroy(Root); Root = null; }

        Renderer Box(string name, Vector3 at, Vector3 size, Color colour)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube); g.name = name;
            var collider = g.GetComponent<Collider>(); collider.enabled = false; Object.Destroy(collider);
            g.transform.SetParent(Root.transform, false); g.transform.localPosition = at; g.transform.localScale = size;
            var renderer = g.GetComponent<Renderer>();
            renderer.material = new Material(GraphicsSettings.currentRenderPipeline.defaultMaterial.shader) { color = colour };
            return renderer;
        }
    }
}
