using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>
    /// Two simple hands (a block each, with a forearm block to the elbow) on the 10 and 2 o'clock grips of the driver's steering wheel,
    /// drawn only in first person at the wheel. They follow the wheel turn of <see cref="DemoBusArt"/>. Placeholder art, not final models.
    /// When the bus art has no steering wheel part at all a flat disc named placeholder_steering_wheel stands in for it.
    /// </summary>
    public sealed class FirstPersonHands
    {
        /// <summary>Radius of the rim the hands hold (the art's wheel is 0.5 m across), grip angles from the top in degrees, and the hub used when the art has no wheel (bus-local).</summary>
        public const float RimRadius = 0.2f, GripDeg = 50f;
        public static readonly Vector3 FallbackHub = new Vector3(-0.68f, 1.2f, 6.39f);
        static readonly Color Skin = new Color(0.86f, 0.64f, 0.5f), Sleeve = new Color(0.2f, 0.28f, 0.45f);
        const float Tilt = 35f * Mathf.Deg2Rad;

        readonly Transform _bus; readonly Transform _root;
        readonly Transform[] _hand = new Transform[2], _arm = new Transform[2];
        Transform _placeholder;
        readonly DemoBusArt _art;

        public Transform Root => _root;
        public bool Visible => _root != null && _root.gameObject.activeSelf;
        public Transform Left => _hand[0];
        public Transform Right => _hand[1];
        /// <summary>The stand-in wheel, or null when the art's own steering wheel is used.</summary>
        public Transform PlaceholderWheel => _placeholder;

        public FirstPersonHands(DemoBusArt art, Material material)
        {
            _art = art; _bus = art.Root;
            _root = new GameObject("FirstPersonHands").transform; _root.SetParent(_bus, false);
            for (int i = 0; i < 2; i++)
            {
                _hand[i] = Block(i == 0 ? "fp_hand_left" : "fp_hand_right", material, Skin);
                _arm[i] = Block(i == 0 ? "fp_forearm_left" : "fp_forearm_right", material, Sleeve);
            }
            if (art.SteeringWheel == null)
            {
                var disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder); disc.name = "placeholder_steering_wheel";
                var c = disc.GetComponent<Collider>(); if (c != null) Object.DestroyImmediate(c);
                disc.transform.SetParent(_root, false);
                var r = disc.GetComponent<Renderer>(); if (material != null) r.sharedMaterial = material;
                var block = new MaterialPropertyBlock(); block.SetColor("_BaseColor", new Color(0.1f, 0.1f, 0.1f)); r.SetPropertyBlock(block);
                disc.transform.localScale = new Vector3(RimRadius * 2f, 0.015f, RimRadius * 2f);
                _placeholder = disc.transform;
            }
            _root.gameObject.SetActive(false);
        }

        Transform Block(string name, Material material, Color colour)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube); g.name = name;
            var c = g.GetComponent<Collider>(); if (c != null) Object.DestroyImmediate(c);
            g.transform.SetParent(_root, false);
            var r = g.GetComponent<Renderer>(); if (material != null) r.sharedMaterial = material;
            var block = new MaterialPropertyBlock(); block.SetColor("_BaseColor", colour); r.SetPropertyBlock(block);
            return g.transform;
        }

        /// <summary>Hub of the wheel in bus-local metres.</summary>
        Vector3 Hub() => _art.SteeringWheel != null ? _bus.InverseTransformPoint(_art.SteeringWheel.position) : ControlAnchor();

        /// <summary>The driver's control as the bus model marks it, so that each body has its own wheel.</summary>
        Vector3 ControlAnchor()
        {
            var anchor = _bus.Find("Anchors/Control_Driver");
            return anchor != null ? _bus.InverseTransformPoint(anchor.position) : FallbackHub;
        }

        /// <summary>The block hands stand in only when there is no body with hands of its own.</summary>
        public void ShowBlocks(bool on)
        {
            for (int i = 0; i < 2; i++) { _hand[i].GetComponent<Renderer>().enabled = on; _arm[i].GetComponent<Renderer>().enabled = on; }
        }

        /// <summary>The crew figures hold the rim lower than the block hands did: their arms are too short for ten-to-two.</summary>
        public const float BodyGripDeg = 92f, ArtRimRadius = 0.25f;      // the art's wheel is 0.5 m across
        /// <summary>Where a figure's hand (0 left, 1 right) holds the rim for the wheel's current turn, bus-local.</summary>
        public Vector3 Grip(int i)
        {
            float theta = ((i == 0 ? -1f : 1f) * BodyGripDeg + _art.WheelTurn) * Mathf.Deg2Rad;
            var up = new Vector3(0f, Mathf.Cos(Tilt), Mathf.Sin(Tilt));
            var towardDriver = new Vector3(0f, Mathf.Sin(Tilt), -Mathf.Cos(Tilt));           // on the rim, not sunk into the wheel's disc
            return Hub() + (Mathf.Sin(theta) * Vector3.right + Mathf.Cos(theta) * up) * ArtRimRadius + towardDriver * 0.04f;
        }

        /// <summary>Show or hide, and place the hands for the wheel's current turn. Call after the bus art has been posed this frame.</summary>
        public void Tick(bool show)
        {
            if (_root.gameObject.activeSelf != show) _root.gameObject.SetActive(show);
            if (!show) return;
            var hub = Hub();
            var right = Vector3.right; var up = new Vector3(0f, Mathf.Cos(Tilt), Mathf.Sin(Tilt)); var normal = DemoBusArt.WheelAxis;
            float turn = _art.WheelTurn * Mathf.Deg2Rad;
            if (_placeholder != null)
            {
                _placeholder.localPosition = hub;
                _placeholder.localRotation = Quaternion.AngleAxis(_art.WheelTurn, normal) * Quaternion.FromToRotation(Vector3.up, normal);
            }
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f;
                float theta = side * GripDeg * Mathf.Deg2Rad + turn;
                var radial = Mathf.Sin(theta) * right + Mathf.Cos(theta) * up;
                var hand = hub + radial * RimRadius;
                var tangent = Vector3.Cross(normal, radial).normalized;
                _hand[i].localPosition = hand;
                _hand[i].localRotation = Quaternion.LookRotation(tangent, normal);
                _hand[i].localScale = new Vector3(0.09f, 0.05f, 0.11f);
                var elbow = hub + new Vector3(side * 0.3f, -0.25f, -0.5f);
                var along = elbow - hand;
                _arm[i].localPosition = hand + along * 0.5f;
                _arm[i].localRotation = Quaternion.LookRotation(along.normalized);
                _arm[i].localScale = new Vector3(0.075f, 0.075f, along.magnitude);
            }
        }
    }
}
