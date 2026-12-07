// File: Assets/Scripts/Game/BookSoundSet.cs
using System;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// A handful of clips for one kind of book sound (open, close, page turn). Each time one is picked at random, never the same one
    /// twice in a row (when there is more than one). Add clips in the Inspector of the BookStage prefab; empty slots are skipped.
    /// </summary>
    [Serializable]
    public sealed class BookSoundSet
    {
        [Tooltip("One of these is picked at random each time. Empty = the single clip above is used instead.")]
        public AudioClip[] clips = new AudioClip[0];
        [Tooltip("Loudness of this set before the random variation and the Effects slider.")]
        [Range(0f, 1f)] public float volume = 1f;

        [NonSerialized] int _last = -1;

        public bool HasClips
        {
            get
            {
                if (clips == null) return false;
                foreach (var c in clips) if (c != null) return true;
                return false;
            }
        }

        /// <summary>A random clip, not the one picked last time (unless it is the only one). Null when the set is empty.</summary>
        public AudioClip Pick()
        {
            if (clips == null) return null;
            int n = 0;
            for (int i = 0; i < clips.Length; i++) if (clips[i] != null) n++;
            if (n == 0) return null;

            bool avoidLast = n > 1 && _last >= 0 && _last < clips.Length && clips[_last] != null;
            int k = UnityEngine.Random.Range(0, avoidLast ? n - 1 : n);
            for (int i = 0; i < clips.Length; i++)
            {
                if (clips[i] == null || (avoidLast && i == _last)) continue;
                if (k-- == 0) { _last = i; return clips[i]; }
            }
            return null;
        }

        /// <summary>Longest clip in the set (0 if empty).</summary>
        public float LongestSeconds
        {
            get
            {
                float best = 0f;
                if (clips != null) foreach (var c in clips) if (c != null && c.length > best) best = c.length;
                return best;
            }
        }

        /// <summary>Loads the clips now, so the first open of the book does not wait for the file (the clips are not preloaded on import).</summary>
        public void Preload()
        {
            if (clips == null) return;
            foreach (var c in clips) if (c != null && c.loadState == AudioDataLoadState.Unloaded) c.LoadAudioData();
        }
    }
}
