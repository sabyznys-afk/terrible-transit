using TerribleTransit.Jobs;
using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>
    /// The jobs' own short sounds, synthesised in code (placeholders). Kept apart from GameSound so that no job sound brings up
    /// the caption of another event; the job panel says in words what every one of them means.
    /// </summary>
    public sealed class JobsSounds
    {
        const int Rate = 22050;
        readonly AudioSource _source;
        readonly AudioClip[] _clips = new AudioClip[8];

        public JobsSounds(Transform parent)
        {
            var go = new GameObject("JobsSounds"); go.transform.SetParent(parent, false);
            _source = go.AddComponent<AudioSource>(); _source.playOnAwake = false; _source.spatialBlend = 0f;
        }

        public void Play(JobCue cue, float gain)
        {
            int i = (int)cue;
            if (_source == null || i < 0 || i >= _clips.Length || gain <= 0f) return;
            if (_clips[i] == null) _clips[i] = Make(cue);
            _source.PlayOneShot(_clips[i], gain);
        }

        static AudioClip Make(JobCue cue)
        {
            switch (cue)
            {
                case JobCue.Select: return Clip(cue, 0f, 0.04f, 660f);
                case JobCue.Good: return Clip(cue, 0f, 0.08f, 620f, 930f);
                case JobCue.Bad: return Clip(cue, 0.1f, 0.12f, 180f, 150f);
                case JobCue.Work: return Clip(cue, 0.8f, 0.1f, 220f);
                case JobCue.Pour: return Clip(cue, 0.9f, 0.3f, 400f);
                case JobCue.Coins: return Clip(cue, 0f, 0.06f, 1320f, 1760f, 1320f);
                case JobCue.Done: return Clip(cue, 0f, 0.11f, 523f, 659f, 784f);
                default: return Clip(cue, 0f, 0.16f, 392f, 294f, 196f);
            }
        }

        // notes of equal length, each fading out; noise 0..1 mixes in a hiss
        static AudioClip Clip(JobCue cue, float noise, float noteSeconds, params float[] notes)
        {
            int n = (int)(noteSeconds * Rate);
            var data = new float[n * notes.Length];
            var random = new System.Random((int)cue + 1);
            float low = 0f;
            for (int k = 0; k < notes.Length; k++)
                for (int i = 0; i < n; i++)
                {
                    float t = i / (float)n, envelope = Mathf.Min(1f, i / 100f) * (1f - t) * (1f - t);
                    low += ((float)random.NextDouble() * 2f - 1f - low) * 0.3f;
                    float tone = Mathf.Sin(2f * Mathf.PI * notes[k] * i / Rate);
                    data[k * n + i] = 0.35f * envelope * Mathf.Lerp(tone, low * 1.6f, noise);
                }
            var clip = AudioClip.Create("job-" + cue, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
