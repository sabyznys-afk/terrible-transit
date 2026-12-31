using UnityEngine;
using UnityEngine.Rendering;

namespace TerribleTransit.Glass
{
    /// <summary>
    /// Breaking glass for anything: <see cref="Burst"/> throws a pane's worth of pooled fragments that fall, bounce and stay
    /// as litter until the pool needs them again (or for <see cref="Lifetime"/>), with a synthesised smash. The fragments are
    /// moved here, not by PhysX, so they never push a bus, a passenger or a ragdoll. A local pool works in its own frame, so
    /// that glass in a bus's cabin rides with the bus.
    /// </summary>
    public sealed class GlassShards : MonoBehaviour
    {
        public const int Capacity = 360, PerBurstMax = 140;
        const int Rate = 22050;

        /// <summary>Loudness of the next smash, 0 to 1.</summary>
        public float Volume { get; set; } = 1f;
        public int Bursts { get; private set; }
        public int Pieces => _ring.Used;
        /// <summary>Seconds a fragment lasts; 0: until the pool needs it again.</summary>
        public float Lifetime { get; set; }
        /// <summary>A local pool's walls, half width and half length about its origin; zero: none.</summary>
        public Vector2 Walls { get; set; }
        /// <summary>How many fragments are on show now.</summary>
        public int Showing { get { int n = 0; foreach (var s in _pool) if (s != null && s.Body.gameObject.activeSelf) n++; return n; } }
        /// <summary>A dark matte material for the hole a broken window leaves.</summary>
        public Material Hole { get; private set; }

        sealed class Shard { public Transform Body; public Fragment Motion; public Vector3 Spin; public float Floor, Age, Size; }

        Ring _ring = new Ring(Capacity);
        Shard[] _pool = new Shard[Capacity];
        bool _local;
        AudioClip _crack;
        readonly Mesh[] _meshes = new Mesh[4];
        Material _glass;
        AudioSource _source;
        AudioClip _smash;

        /// <summary>A pool under <paramref name="parent"/>; <paramref name="local"/>: every position is in the parent's frame.</summary>
        public static GlassShards Create(Transform parent, int capacity = Capacity, bool local = false)
        {
            var shards = new GameObject("GlassShards").AddComponent<GlassShards>();
            shards.transform.SetParent(parent, false);
            if (capacity != Capacity)
            {
                shards._ring = new Ring(capacity);
                shards._pool = new Shard[shards._ring.Size];
            }
            shards._local = local;
            return shards;
        }

        void Awake()
        {
            var shader = GraphicsSettings.currentRenderPipeline.defaultMaterial.shader;
            _glass = new Material(shader) { color = new Color(0.66f, 0.83f, 0.85f), hideFlags = HideFlags.HideAndDontSave, enableInstancing = true };
            _glass.SetFloat("_Smoothness", 0.92f);
            Hole = new Material(shader) { color = new Color(0.03f, 0.035f, 0.04f), hideFlags = HideFlags.HideAndDontSave };
            Hole.SetFloat("_Smoothness", 0.1f);
            var random = new System.Random(7);
            for (int i = 0; i < _meshes.Length; i++) _meshes[i] = Triangle(random);
            _smash = Smash(random);
            _crack = Tick(random);
            _source = new GameObject("GlassSound").AddComponent<AudioSource>();
            _source.transform.SetParent(transform, false);
            _source.playOnAwake = false; _source.spatialBlend = 1f; _source.dopplerLevel = 0f;
            _source.rolloffMode = AudioRolloffMode.Linear; _source.minDistance = 4f; _source.maxDistance = 60f;
        }

        /// <summary>
        /// A pane breaks. <paramref name="facing"/> turns +Z to the pane's normal and +Y up it, <paramref name="size"/> is
        /// width and height, <paramref name="push"/> the speed the blow gives the pieces, <paramref name="floorY"/> the
        /// height of the ground they land on. All in world space (a local pool: in its own), metres and seconds.
        /// <paramref name="share"/> throws only that much of the pane's pieces.
        /// </summary>
        public void Burst(Vector3 centre, Quaternion facing, Vector2 size, Vector3 push, float floorY, float share = 1f)
        {
            int count = Mathf.Clamp(Mathf.RoundToInt(size.x * size.y * 35f * share), 8, PerBurstMax);
            for (int i = 0; i < count; i++)
            {
                int slot = _ring.Take();
                var shard = _pool[slot] ?? (_pool[slot] = Make(slot));
                var at = centre + facing * new Vector3((Random.value - 0.5f) * size.x, (Random.value - 0.5f) * size.y, 0f);
                var v = push * Random.Range(0.3f, 1.2f) + Random.insideUnitSphere * 1.3f;
                shard.Floor = floorY + 0.008f + Random.value * 0.012f;          // heaps a little, and no two pieces flicker
                shard.Motion = new Fragment { X = at.x, Y = Mathf.Max(at.y, shard.Floor), Z = at.z, Vx = v.x, Vy = v.y, Vz = v.z };
                shard.Spin = Random.insideUnitSphere * 720f;
                Place(shard, at, facing * Quaternion.Euler(0f, 0f, Random.value * 360f));
                shard.Age = 0f; shard.Size = Random.Range(0.05f, 0.14f);
                shard.Body.localScale = Vector3.one * shard.Size;
                shard.Body.gameObject.SetActive(true);
            }
            Bursts++;
            Play(centre, _smash, 1f);
        }

        /// <summary>A pane cracks but holds: a short dry tick.</summary>
        public void Crack(Vector3 centre) => Play(centre, _crack, 0.7f);

        void Play(Vector3 centre, AudioClip clip, float level)
        {
            if (Volume <= 0f) return;
            _source.transform.position = _local ? transform.TransformPoint(centre) : centre;
            _source.PlayOneShot(clip, Mathf.Clamp01(Volume * level));
        }

        void Place(Shard shard, Vector3 at, Quaternion turn)
        {
            if (_local) { shard.Body.localPosition = at; shard.Body.localRotation = turn; }
            else shard.Body.SetPositionAndRotation(at, turn);
        }

        /// <summary>Sweeps the litter away.</summary>
        public void Clear()
        {
            foreach (var shard in _pool) if (shard != null) shard.Body.gameObject.SetActive(false);
            _ring.Reset();
        }

        void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (dt <= 0f) return;
            for (int i = 0; i < _ring.Used; i++)
            {
                var shard = _pool[i];
                if (shard == null || !shard.Body.gameObject.activeSelf) continue;
                if (Lifetime > 0f)
                {
                    float scale = Fade.At(shard.Age += Time.deltaTime, Lifetime);
                    if (scale <= 0f) { shard.Body.gameObject.SetActive(false); continue; }
                    if (scale < 1f) shard.Body.localScale = Vector3.one * (shard.Size * scale);
                }
                if (shard.Motion.Resting) continue;
                shard.Motion.Step(dt, shard.Floor);
                if (Walls.x > 0f) shard.Motion.KeepIn(Walls.x, Walls.y);
                var at = new Vector3(shard.Motion.X, shard.Motion.Y, shard.Motion.Z);
                var turned = _local ? shard.Body.localEulerAngles : shard.Body.eulerAngles;
                if (shard.Motion.Resting) Place(shard, at, Quaternion.Euler(90f, turned.y, 0f));     // flat on the ground
                else
                {
                    if (_local) shard.Body.localPosition = at; else shard.Body.position = at;
                    shard.Body.Rotate(shard.Spin * dt, Space.World);
                }
            }
        }

        Shard Make(int slot)
        {
            var go = new GameObject("Shard", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(transform, false);
            go.GetComponent<MeshFilter>().sharedMesh = _meshes[slot % _meshes.Length];
            var drawn = go.GetComponent<MeshRenderer>();
            drawn.sharedMaterial = _glass; drawn.shadowCastingMode = ShadowCastingMode.Off;
            return new Shard { Body = go.transform };
        }

        // an irregular triangle, seen from both sides
        static Mesh Triangle(System.Random random)
        {
            float R() => (float)random.NextDouble() * 0.5f;
            var a = new Vector3(-0.5f + R() * 0.5f, -0.4f, 0f);
            var b = new Vector3(0.2f + R(), -0.2f + R() * 0.5f, 0f);
            var c = new Vector3(-0.3f + R(), 0.2f + R(), 0f);
            var mesh = new Mesh { name = "Shard" };
            mesh.vertices = new[] { a, b, c, a, c, b };
            mesh.triangles = new[] { 0, 1, 2, 3, 4, 5 };
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            return mesh;
        }

        // one crack of noise, then pieces ringing as they land
        static AudioClip Smash(System.Random random)
        {
            var data = new float[Rate];
            for (int i = 0; i < data.Length / 4; i++)
                data[i] = 0.8f * ((float)random.NextDouble() * 2f - 1f) * Mathf.Exp(-18f * i / Rate);
            for (int k = 0; k < 22; k++)
            {
                int from = (int)(Rate * (0.01 + random.NextDouble() * random.NextDouble() * 0.7));
                float pitch = 2500f + (float)random.NextDouble() * 4500f, level = 0.1f + (float)random.NextDouble() * 0.2f;
                for (int i = 0; from + i < data.Length && i < Rate / 6; i++)
                    data[from + i] += level * Mathf.Sin(2f * Mathf.PI * pitch * i / Rate) * Mathf.Exp(-35f * i / Rate);
            }
            for (int i = 0; i < data.Length; i++) data[i] = Mathf.Clamp(data[i], -1f, 1f);
            var clip = AudioClip.Create("placeholder_glass", data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        // one sharp click with a thin ring after it
        static AudioClip Tick(System.Random random)
        {
            var data = new float[Rate / 5];
            for (int i = 0; i < data.Length; i++)
                data[i] = 0.5f * ((float)random.NextDouble() * 2f - 1f) * Mathf.Exp(-160f * i / Rate)
                    + 0.18f * Mathf.Sin(2f * Mathf.PI * 3600f * i / Rate) * Mathf.Exp(-28f * i / Rate);
            var clip = AudioClip.Create("placeholder_glass_crack", data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        void OnDestroy()
        {
            foreach (var mesh in _meshes) if (mesh != null) Destroy(mesh);
            if (_glass != null) Destroy(_glass);
            if (Hole != null) Destroy(Hole);
            if (_smash != null) Destroy(_smash);
            if (_crack != null) Destroy(_crack);
        }
    }
}
