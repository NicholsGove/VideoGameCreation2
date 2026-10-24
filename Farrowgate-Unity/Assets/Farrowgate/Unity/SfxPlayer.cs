// Plays the synthesised sound effects through a small pool of voices.
using System.Collections.Generic;
using UnityEngine;

namespace Farrowgate.Platform
{
    public sealed class SfxPlayer
    {
        const int Voices = 12;
        readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        readonly AudioSource[] sources = new AudioSource[Voices];
        int next;

        public SfxPlayer(GameObject owner)
        {
            foreach (var kv in SfxSynth.BuildAll())
            {
                var clip = AudioClip.Create(kv.Key, kv.Value.Length, 1, SfxSynth.Rate, false);
                clip.SetData(kv.Value, 0);
                clips[kv.Key] = clip;
            }
            for (int i = 0; i < Voices; i++)
            {
                var s = owner.AddComponent<AudioSource>();
                s.playOnAwake = false;
                s.spatialBlend = 0f;
                s.loop = false;
                sources[i] = s;
            }
        }

        public void Play(string name, float pitch, float volumeDb)
        {
            if (!clips.TryGetValue(name, out var clip)) return;
            var s = sources[next];
            next = (next + 1) % Voices;
            s.clip = clip;
            s.pitch = pitch * Random.Range(0.94f, 1.06f);
            s.volume = Mathf.Clamp01(Mathf.Pow(10f, (volumeDb - 6f) / 20f));
            s.Play();
        }
    }
}
