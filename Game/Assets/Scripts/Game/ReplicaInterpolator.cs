using System;
using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>
    /// Draws the host's bus on a client a little in the past so the pose never steps:
    /// a ring buffer of the latest BusState poses, Hermite position (forward x speed tangents), Slerp rotation,
    /// a short dead-reckon past the newest pose, a snap on teleports and a residual blend after late data.
    /// Pure C#: only Vector3/Quaternion from UnityEngine. Deterministic and allocation free per Sample.
    /// </summary>
    public sealed class ReplicaInterpolator
    {
        public const int Capacity = 8;
        public const float SendInterval = 0.05f;       // BusState rate (20 Hz)
        public const float MinDelay = 0.08f, MaxDelay = 0.25f;
        public const float MaxExtrapolation = 0.25f;
        public const float SnapDistance = 5f, SnapAngle = 30f;
        public const float BlendTime = 0.2f;
        const float RateSlack = 0.05f;                  // the render clock runs at up to 105 % of real time while it catches up
        const float SlowClock = 0.5f;                   // and at no less than 50 % while it falls back to the wanted delay
        const float SlowSpeed = 0.5f;                   // below this the server step is read from the arrival times, above from the route distance

        readonly float[] _t = new float[Capacity];      // snapshot time on a jitter-free timeline (seconds, local clock minus _clockOff)
        readonly Vector3[] _p = new Vector3[Capacity];
        readonly Quaternion[] _r = new Quaternion[Capacity];
        readonly float[] _d = new float[Capacity];
        readonly float[] _v = new float[Capacity];
        int _head = -1, _count;

        float _clockOff, _jitter, _lastArrival;
        bool _hasRender, _snapPending, _hasOut;
        float _renderT, _lastNow;
        Vector3 _offP; Quaternion _offR = Quaternion.identity;
        Vector3 _outP; Quaternion _outR = Quaternion.identity; float _outD;

        public ReplicaInterpolator() { Reset(); }

        /// <summary>Snapshots held (at most <see cref="Capacity"/>).</summary>
        public int Count => _count;
        /// <summary>The delay the renderer aims at: 2 send intervals plus the smoothed arrival jitter, clamped.</summary>
        public float TargetDelay => Clamp(2f * SendInterval + _jitter, MinDelay, MaxDelay);
        /// <summary>Smoothed arrival jitter in seconds.</summary>
        public float Jitter => _jitter;
        /// <summary>True when the last Sample snapped instead of blending.</summary>
        public bool Snapped { get; private set; }
        public Vector3 Position => _outP;
        public Quaternion Rotation => _outR;
        /// <summary>Route distance at the drawn pose (metres).</summary>
        public float Distance => _outD;

        /// <summary>Forget everything (restart, new shift, rejoin).</summary>
        public void Reset()
        {
            _head = -1; _count = 0; _clockOff = 0f; _jitter = 0f; _lastArrival = 0f;
            _hasRender = false; _snapPending = false; _hasOut = false; Snapped = false;
            _renderT = 0f; _lastNow = 0f;
            _offP = Vector3.zero; _offR = Quaternion.identity;
            _outP = Vector3.zero; _outR = Quaternion.identity; _outD = 0f;
        }

        /// <summary>Adds the pose that arrived at <paramref name="now"/>. Repeats of the newest pose and non-finite values are ignored (returns false).</summary>
        public bool Push(float now, Vector3 pos, Quaternion rot, float distance, float speedMps)
        {
            if (!Finite(now) || !Finite(pos) || !Finite(rot) || !Finite(distance) || !Finite(speedMps)) return false;
            float norm = (float)Math.Sqrt(rot.x * rot.x + rot.y * rot.y + rot.z * rot.z + rot.w * rot.w);
            if (norm < 1e-4f) return false;
            rot = new Quaternion(rot.x / norm, rot.y / norm, rot.z / norm, rot.w / norm);

            if (_count == 0) { Insert(now, pos, rot, distance, speedMps); _clockOff = 0f; _lastArrival = now; _snapPending = true; return true; }

            int n = _head;
            if ((pos - _p[n]).sqrMagnitude < 1e-10f && Math.Abs(Quaternion.Dot(rot, _r[n])) >= 1f - 1e-7f) return false;   // the View repeats the last BusState
            if (now <= _lastArrival) now = _lastArrival + 1e-4f;

            // the server step: from the route distance while moving (immune to jitter and loss), else from the arrival times
            float avg = 0.5f * (Math.Abs(_v[n]) + Math.Abs(speedMps)), step;
            if (avg > SlowSpeed)
            {
                // a free-driving host: route progress stands still off the road (or jumps on rejoining), the pose does not
                float moved = Math.Abs(distance - _d[n]), chord = (pos - _p[n]).magnitude;
                if (moved < 0.25f * chord || moved > 4f * chord + 2f) moved = chord;
                step = moved / avg;
            }
            else step = Math.Max(1f, (float)Math.Round((now - _clockOff - _t[n]) / SendInterval)) * SendInterval;
            step = Clamp(step, 0.01f, 1f);
            float t = _t[n] + step;
            _lastArrival = now;

            // a teleport (restart, resync, injected jump): keep only the new pose and snap to it
            var predicted = _p[n] + Fwd(_r[n]) * (_v[n] * Math.Min(step, MaxExtrapolation));
            if ((pos - predicted).magnitude > SnapDistance || Quaternion.Angle(_r[n], rot) > SnapAngle)
            {
                _count = 0; Insert(now, pos, rot, distance, speedMps); _clockOff = 0f; _jitter = 0f; _snapPending = true;
                return true;
            }

            float late = now - t - _clockOff;                                  // how far this arrival is off the timeline
            _jitter += (Math.Min(Math.Abs(late), 0.1f) - _jitter) * 0.1f;
            _clockOff += Clamp(late, -0.1f, 0.1f) * 0.05f;                     // follow clock drift slowly

            Vector3 bp = default; Quaternion br = Quaternion.identity;
            if (_hasRender) TargetAt(_renderT, out bp, out br, out _);
            Insert(t, pos, rot, distance, speedMps);
            if (_hasRender)
            {
                // the new data moved the target under the drawn pose: carry the difference as a residual and blend it out
                TargetAt(_renderT, out var ap, out var ar, out _);
                _offP += bp - ap;
                _offR = Normalize(_offR * br * Quaternion.Inverse(ar));
                if (_offP.magnitude > SnapDistance || Quaternion.Angle(Quaternion.identity, _offR) > SnapAngle) _snapPending = true;
            }
            return true;
        }

        /// <summary>The pose to draw at local time <paramref name="now"/>. False until a pose has arrived.</summary>
        public bool Sample(float now, out Vector3 position, out Quaternion rotation)
        {
            Snapped = false;
            if (_count == 0) { position = _outP; rotation = _outR; return _hasOut; }
            float dt = _hasRender ? Math.Max(0f, now - _lastNow) : 0f;

            if (_snapPending || !_hasRender)
            {
                // draw the newest pose and hold it until the render clock catches up with the data
                int n = _head;
                if (_count > 1) { var keepT = _t[n]; var keepP = _p[n]; var keepR = _r[n]; var keepD = _d[n]; var keepV = _v[n]; _count = 0; Insert(keepT, keepP, keepR, keepD, keepV); n = _head; }
                _renderT = _t[n]; _offP = Vector3.zero; _offR = Quaternion.identity;
                _outP = _p[n]; _outR = _r[n]; _outD = _d[n];
                Snapped = _hasOut; _snapPending = false; _hasRender = _hasOut = true; _lastNow = now;
                position = _outP; rotation = _outR; return true;
            }

            float desired = now - _clockOff - TargetDelay;
            // never step: ahead of the wanted delay (just after a snap) the clock slows to half speed, behind it runs 5 % fast
            _renderT = Clamp(desired, _renderT + dt * SlowClock, _renderT + dt * (1f + RateSlack));
            TargetAt(_renderT, out var tp, out var tr, out var td);

            float decay = (float)Math.Exp(-dt * 3f / BlendTime);
            _offP *= decay; _offR = Quaternion.Slerp(Quaternion.identity, _offR, decay);
            var cp = tp + _offP; var cr = Normalize(_offR * tr);

            if ((cp - _outP).magnitude > SnapDistance || Quaternion.Angle(cr, _outR) > SnapAngle)
            {
                _snapPending = true; _lastNow = now;
                return Sample(now, out position, out rotation);                // one level deep: the snap branch returns
            }
            _outP = cp; _outR = cr; _outD = td; _lastNow = now;
            position = _outP; rotation = _outR; return true;
        }

        void Insert(float t, Vector3 p, Quaternion r, float d, float v)
        {
            _head = (_head + 1) % Capacity; if (_head < 0) _head = 0;
            _t[_head] = t; _p[_head] = p; _r[_head] = r; _d[_head] = d; _v[_head] = v;
            if (_count < Capacity) _count++;
        }

        int Idx(int k) => (_head - (_count - 1 - k) + Capacity * 2) % Capacity;      // 0 = oldest, _count-1 = newest

        void TargetAt(float t, out Vector3 p, out Quaternion r, out float d)
        {
            int n = _head;
            if (t >= _t[n])
            {
                float extra = Math.Min(t - _t[n], MaxExtrapolation);           // dead-reckon along the newest heading, then hold
                p = _p[n] + Fwd(_r[n]) * (_v[n] * extra); r = _r[n]; d = _d[n] + _v[n] * extra; return;
            }
            int o = Idx(0);
            if (t <= _t[o]) { p = _p[o]; r = _r[o]; d = _d[o]; return; }
            for (int k = _count - 2; k >= 0; k--)
            {
                int a = Idx(k); if (t < _t[a]) continue;
                int b = Idx(k + 1);
                float seg = _t[b] - _t[a], u = seg > 1e-6f ? Clamp((t - _t[a]) / seg, 0f, 1f) : 1f;
                var chord = _p[b] - _p[a]; float len = chord.magnitude;
                float l0 = Math.Abs(_v[a]) * seg, l1 = Math.Abs(_v[b]) * seg;
                if (len > 1e-4f && l0 >= 0.5f * len && l0 <= 2f * len && l1 >= 0.5f * len && l1 <= 2f * len)
                {
                    var m0 = Fwd(_r[a]) * (_v[a] * seg); var m1 = Fwd(_r[b]) * (_v[b] * seg);
                    float u2 = u * u, u3 = u2 * u;
                    p = _p[a] * (2f * u3 - 3f * u2 + 1f) + m0 * (u3 - 2f * u2 + u) + _p[b] * (-2f * u3 + 3f * u2) + m1 * (u3 - u2);
                }
                else p = _p[a] + chord * u;
                r = Quaternion.Slerp(_r[a], _r[b], u); d = _d[a] + (_d[b] - _d[a]) * u; return;
            }
            p = _p[o]; r = _r[o]; d = _d[o];
        }

        static Vector3 Fwd(Quaternion r) => r * Vector3.forward;
        static float Clamp(float x, float lo, float hi) => x < lo ? lo : x > hi ? hi : x;
        static bool Finite(float x) => !float.IsNaN(x) && !float.IsInfinity(x);
        static bool Finite(Vector3 v) => Finite(v.x) && Finite(v.y) && Finite(v.z);
        static bool Finite(Quaternion q) => Finite(q.x) && Finite(q.y) && Finite(q.z) && Finite(q.w);
        static Quaternion Normalize(Quaternion q)
        {
            float m = (float)Math.Sqrt(q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w);
            return m < 1e-6f ? Quaternion.identity : new Quaternion(q.x / m, q.y / m, q.z / m, q.w / m);
        }
    }
}
