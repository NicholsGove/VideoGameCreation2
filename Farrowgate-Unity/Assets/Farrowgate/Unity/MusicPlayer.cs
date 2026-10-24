// Plays what the music director (Core/Audio/Music.cs) asks for.
//
// Two voices crossfade between tracks; each has a partner that plays the
// track's intensity layer in step with it. A fifth voice plays stings. All
// the music voices sit behind low-pass filters that close while the game is
// paused, so the pause menu muffles the music without stopping it.
//
// The clips are Assets/Resources/Music/<track>.wav (written by
// Tools/music/compose.py), loaded the first time they are wanted. A missing
// clip is reported once and then simply not played. A farm or exploration
// track that was left less than a minute and a half ago picks up where it
// stopped instead of starting over.
using System.Collections.Generic;
using UnityEngine;

namespace Farrowgate.Platform
{
    public sealed class MusicPlayer
    {
        sealed class Voice
        {
            public AudioSource main, layer;
            public AudioLowPassFilter mainLp, layerLp;
            public string track = "";
            public float level;             // 0..1 of this voice in the crossfade
        }

        readonly Voice[] voices = new Voice[2];
        int current;
        readonly AudioSource sting;
        readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        readonly HashSet<string> missing = new HashSet<string>();
        readonly Dictionary<string, KeyValuePair<float, float>> resume = new Dictionary<string, KeyValuePair<float, float>>();   // track -> (time in it, when left)
        int serial = -1, stingSerial;
        float cutoff = 22000f;
        const float ResumeSeconds = 90f;

        public MusicPlayer(GameObject owner)
        {
            for (int i = 0; i < 2; i++)
            {
                var v = new Voice();
                v.main = Source(owner, "music " + i, out v.mainLp);
                v.layer = Source(owner, "music layer " + i, out v.layerLp);
                voices[i] = v;
            }
            sting = Source(owner, "music sting", out _);
            sting.loop = false;
        }

        static AudioSource Source(GameObject owner, string name, out AudioLowPassFilter lp)
        {
            var go = new GameObject(name);
            go.transform.SetParent(owner.transform, false);
            var s = go.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.loop = true;
            s.spatialBlend = 0f;
            s.volume = 0f;
            s.priority = 0;
            lp = go.AddComponent<AudioLowPassFilter>();
            lp.cutoffFrequency = 22000f;
            return s;
        }

        AudioClip Clip(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            if (clips.TryGetValue(name, out var c)) return c;
            c = Resources.Load<AudioClip>("Music/" + name);
            if (c == null && missing.Add(name)) Debug.LogWarning("Music: no clip for " + name + " (Assets/Resources/Music/" + name + ".wav)");
            if (c != null) clips[name] = c;
            return c;
        }

        static bool Resumable(string track) => track.StartsWith("farm") || track.StartsWith("explore") || track == "title" || track == "sanctum";

        public void Update(Music m, float dt)
        {
            if (m == null) return;
            if (m.Serial != serial)
            {
                serial = m.Serial;
                var old = voices[current];
                if (old.track != m.Track)
                {
                    if (old.track.Length > 0 && old.main.isPlaying && Resumable(old.track))
                        resume[old.track] = new KeyValuePair<float, float>(old.main.time, Time.unscaledTime);
                    current = 1 - current;
                    Start(voices[current], m.Track, m.Layer);
                }
            }
            float fade = Mathf.Max(0.05f, m.FadeSeconds);
            for (int i = 0; i < 2; i++)
            {
                var v = voices[i];
                float want = i == current && v.track.Length > 0 ? 1f : 0f;
                v.level = Mathf.MoveTowards(v.level, want, dt / fade);
                v.main.volume = v.level * m.Volume;
                v.layer.volume = v.level * m.Volume * m.LayerLevel;
                if (v.level <= 0f && i != current && v.main.isPlaying)
                {
                    v.main.Stop();
                    v.layer.Stop();
                    v.track = "";
                }
            }
            // the intensity layer stays in step with its track
            var cur = voices[current];
            if (cur.layer.clip != null && cur.main.isPlaying && cur.layer.isPlaying && Mathf.Abs(cur.layer.timeSamples - cur.main.timeSamples) > 2048)
                cur.layer.timeSamples = cur.main.timeSamples;

            // paused: the music goes muffled, smoothly
            float wantCut = m.Muffled ? 900f : 22000f;
            cutoff = Mathf.Lerp(cutoff, wantCut, 1f - Mathf.Exp(-dt * 8f));
            foreach (var v in voices) { v.mainLp.cutoffFrequency = cutoff; v.layerLp.cutoffFrequency = cutoff; }

            if (m.StingSerial != stingSerial)
            {
                stingSerial = m.StingSerial;
                var c = Clip(m.StingTrack);
                if (c != null)
                {
                    sting.Stop();
                    sting.clip = c;
                    sting.volume = m.StingVolume;
                    sting.Play();
                }
            }
            if (sting.isPlaying) sting.volume = m.StingVolume;
        }

        void Start(Voice v, string track, string layer)
        {
            v.main.Stop();
            v.layer.Stop();
            v.track = "";
            v.level = 0f;
            var c = Clip(track);
            if (c == null) return;
            v.track = track;
            v.main.clip = c;
            float at = 0f;
            if (resume.TryGetValue(track, out var r) && Time.unscaledTime - r.Value < ResumeSeconds) at = r.Key % Mathf.Max(0.01f, c.length);
            v.main.time = at;
            v.main.Play();
            var lc = Clip(layer);
            v.layer.clip = lc;
            if (lc != null)
            {
                v.layer.timeSamples = Mathf.Min(v.main.timeSamples, lc.samples - 1);
                v.layer.Play();
            }
        }

        /// Every track, layer and sting the music data names can be loaded (the checks run this).
        public static bool CheckClips(MusicDef d, System.Action<string> line)
        {
            var names = new List<string>();
            foreach (var kv in d.categories) names.AddRange(kv.Value);
            foreach (var l in d.layers) names.Add(l + "_layer");
            foreach (var kv in d.stings) names.Add(kv.Value.track);
            int bad = 0;
            foreach (var n in names)
            {
                var c = Resources.Load<AudioClip>("Music/" + n);
                if (c == null || c.length < 1f) { bad++; line("  FAIL  music: no clip for " + n); }
            }
            line(bad == 0 ? "  ok    music: all " + names.Count + " tracks, layers and stings load" : "  FAIL  music: " + bad + " of " + names.Count + " missing");
            return bad == 0;
        }

        public void Stop()
        {
            foreach (var v in voices) { v.main.Stop(); v.layer.Stop(); }
            sting.Stop();
        }
    }
}
