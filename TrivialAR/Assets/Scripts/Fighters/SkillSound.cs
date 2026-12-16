// File: Assets/Scripts/Fighters/SkillSound.cs
using System;
using System.Collections.Generic;
using Game;
using UnityEngine;

namespace Fighters
{
    /// <summary>
    /// One optional sound of a skill: a list of clips (one is picked at random each time), loudness, pitch range and 2D / 3D.
    /// An empty list is silent and never stops the skill from working. All loudness is multiplied by the Effects slider in Settings.
    /// </summary>
    [Serializable]
    public sealed class SkillSound
    {
        [Tooltip("One of these is picked at random. Empty = no sound (the skill works the same).")]
        public AudioClip[] clips;
        [Range(0f, 1f)] public float volume = 0.8f;
        [Tooltip("Random pitch between these two (1 = as recorded).")]
        public Vector2 pitch = new Vector2(0.95f, 1.05f);
        [Tooltip("0 = plain 2D, like every other effect in the game. 1 = fully 3D: it comes from the fighter (panned and quieter further away).")]
        [Range(0f, 1f)] public float spatialBlend = 0f;
        [Tooltip("The same fighter plays this sound at most this often (seconds). 0 = no limit beyond the skill's own cooldown.")]
        [Min(0f)] public float minInterval = 0f;

        public bool HasClips
        {
            get
            {
                if (clips == null) return false;
                foreach (var c in clips) if (c != null) return true;
                return false;
            }
        }

        /// <summary>A random clip of the list (empty entries are skipped), or null.</summary>
        public AudioClip Pick()
        {
            if (clips == null || clips.Length == 0) return null;
            int start = UnityEngine.Random.Range(0, clips.Length);
            for (int i = 0; i < clips.Length; i++)
            {
                var c = clips[(start + i) % clips.Length];
                if (c != null) return c;
            }
            return null;
        }

        public float RollPitch()
        {
            float a = Mathf.Max(0.1f, Mathf.Min(pitch.x, pitch.y)), b = Mathf.Max(0.1f, Mathf.Max(pitch.x, pitch.y));
            return UnityEngine.Random.Range(a, b);
        }
    }

    /// <summary>When a skill that goes off again and again plays its activation and impact sounds.</summary>
    public enum SkillSoundRepeat
    {
        Automatic,           // Periodic skills: only when the effect starts again (as 'When Newly Active'); every other skill: every time
        EveryActivation,     // every time it goes off (still limited by each sound's Min Interval)
        FirstActivationOnly, // once per fight
        WhenNewlyActive      // only when its effect was not already running (an aura that renews itself every second is heard once)
    }

    /// <summary>
    /// Plays skill sounds. It uses the game's Effects volume (GameAudio.EffectsGain, and follows the slider while a loop plays) but has its own
    /// few voices, because skill sounds can be 3D and must all stop the moment a fight ends; GameAudio's pool is 2D and shared with the UI.
    /// Made on first use; nothing to set up.
    /// </summary>
    public static class SkillAudio
    {
        const int Voices = 8;
        const float SameSoundGap = 0.06f;   // the same sound from several fighters at once is heard once
        /// <summary>3D sounds: full loudness up to this many metres from the camera, silent beyond MaxDistance (the AR arena is small).</summary>
        public static float SpatialMinDistance = 0.3f, SpatialMaxDistance = 4f;

        static GameObject _root;
        static AudioSource[] _pool;
        static float[] _busyUntil;
        static readonly Dictionary<SkillSound, float> LastPlayed = new Dictionary<SkillSound, float>();

        sealed class Loop { public AudioSource source; public SkillSound sound; }
        static readonly List<Loop> Loops = new List<Loop>();
        static bool _listening;

        static void Ensure()
        {
            if (_root != null) return;
            _root = new GameObject("SkillAudio");
            UnityEngine.Object.DontDestroyOnLoad(_root);
            _pool = new AudioSource[Voices];
            _busyUntil = new float[Voices];
            for (int i = 0; i < Voices; i++)
            {
                var go = new GameObject("Voice " + i);
                go.transform.SetParent(_root.transform, false);
                var s = go.AddComponent<AudioSource>();
                s.playOnAwake = false;
                Configure(s, 0f);
                _pool[i] = s;
            }
            if (!_listening) { GameAudio.VolumesChanged += RefreshLoops; _listening = true; }
        }

        static void Configure(AudioSource s, float spatial)
        {
            s.spatialBlend = Mathf.Clamp01(spatial);
            s.rolloffMode = AudioRolloffMode.Linear;
            s.minDistance = SpatialMinDistance;
            s.maxDistance = Mathf.Max(SpatialMinDistance + 0.01f, SpatialMaxDistance);
            s.dopplerLevel = 0f;
        }

        /// <summary>Plays one clip of the sound at a point (the point only matters for 3D). False = nothing played (no clip, muted, or just played).</summary>
        public static bool Play(SkillSound snd, Vector3 at)
        {
            if (snd == null || !Application.isPlaying) return false;
            var clip = snd.Pick();
            if (clip == null) return false;
            if (snd.volume * GameAudio.EffectsGain <= 0.0005f) return false;
            float now = Time.unscaledTime;
            float last;
            if (LastPlayed.TryGetValue(snd, out last) && now - last < SameSoundGap) return false;
            LastPlayed[snd] = now;

            Ensure();
            int idx = -1;
            for (int i = 0; i < _pool.Length; i++) if (_busyUntil[i] <= now) { idx = i; break; }
            if (idx < 0) { idx = 0; for (int i = 1; i < _pool.Length; i++) if (_busyUntil[i] < _busyUntil[idx]) idx = i; }

            var s = _pool[idx];
            s.Stop();
            Configure(s, snd.spatialBlend);
            s.transform.position = at;
            s.clip = clip;
            s.loop = false;
            float p = snd.RollPitch();
            s.pitch = p;
            s.volume = Mathf.Clamp01(snd.volume * GameAudio.EffectsGain);
            _busyUntil[idx] = now + clip.length / Mathf.Max(0.1f, p) + 0.05f;
            s.Play();
            return true;
        }

        /// <summary>Starts a looping sound that follows 'parent' (it goes when the parent is destroyed). Null when the sound has no clip.</summary>
        public static AudioSource StartLoop(SkillSound snd, Transform parent)
        {
            if (snd == null || parent == null || !Application.isPlaying) return null;
            var clip = snd.Pick();
            if (clip == null) return null;
            Ensure();
            var go = new GameObject("SkillLoop " + clip.name);
            go.transform.SetParent(parent, false);
            var s = go.AddComponent<AudioSource>();
            s.playOnAwake = false;
            Configure(s, snd.spatialBlend);
            s.clip = clip;
            s.loop = true;
            s.pitch = snd.RollPitch();
            s.volume = Mathf.Clamp01(snd.volume * GameAudio.EffectsGain);
            s.Play();
            Loops.Add(new Loop { source = s, sound = snd });
            return s;
        }

        public static void StopLoop(AudioSource s)
        {
            if (s == null) return;
            for (int i = Loops.Count - 1; i >= 0; i--) if (Loops[i].source == s) Loops.RemoveAt(i);
            s.Stop();
            UnityEngine.Object.Destroy(s.gameObject);
        }

        /// <summary>The end of a fight: every skill sound stops at once (one-shots and loops).</summary>
        public static void StopAll()
        {
            if (_pool != null)
                for (int i = 0; i < _pool.Length; i++) { if (_pool[i] != null) _pool[i].Stop(); _busyUntil[i] = 0f; }
            foreach (var l in Loops) if (l.source != null) { l.source.Stop(); UnityEngine.Object.Destroy(l.source.gameObject); }
            Loops.Clear();
            LastPlayed.Clear();
        }

        static void RefreshLoops()
        {
            for (int i = Loops.Count - 1; i >= 0; i--)
            {
                var l = Loops[i];
                if (l.source == null) { Loops.RemoveAt(i); continue; }
                l.source.volume = Mathf.Clamp01(l.sound.volume * GameAudio.EffectsGain);
            }
        }
    }
}
