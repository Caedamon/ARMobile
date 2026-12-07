// File: Assets/Scripts/Game/GameEventSounds.cs
using System;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// A set of interchangeable clips for one event: one is picked at random each time, never the same one twice in a row
    /// (when there are two or more), with a small random pitch and volume change. Empty = silent. Add clips in the Inspector.
    /// </summary>
    [Serializable]
    public sealed class ArenaSoundPool
    {
        public AudioClip[] clips = new AudioClip[0];
        [Range(0f, 1f)] public float volume = 0.9f;
        [Tooltip("Random pitch between these two (1 = unchanged).")]
        public Vector2 pitch = new Vector2(0.98f, 1.02f);
        [Tooltip("Random volume between this fraction of 'volume' and the full 'volume'.")]
        [Range(0f, 1f)] public float minVolumeFraction = 0.92f;

        [NonSerialized] int _last = -1;

        public bool HasAny
        {
            get { if (clips != null) foreach (var c in clips) if (c != null) return true; return false; }
        }

        /// <summary>A clip (null when the pool is empty), not the one picked last time if there is a choice.</summary>
        public AudioClip Pick()
        {
            if (clips == null || clips.Length == 0) return null;
            int count = 0;
            for (int i = 0; i < clips.Length; i++) if (clips[i] != null) count++;
            if (count == 0) return null;
            int pick = -1;
            for (int tries = 0; tries < 8; tries++)
            {
                int i = UnityEngine.Random.Range(0, clips.Length);
                if (clips[i] == null) continue;
                if (count > 1 && i == _last) continue;
                pick = i;
                break;
            }
            if (pick < 0)
                for (int i = 0; i < clips.Length; i++)
                    if (clips[i] != null && (count == 1 || i != _last)) { pick = i; break; }
            _last = pick;
            return pick >= 0 ? clips[pick] : null;
        }

        public float RandomVolume() { return volume * UnityEngine.Random.Range(Mathf.Clamp01(minVolumeFraction), 1f); }
        public float RandomPitch() { return UnityEngine.Random.Range(Mathf.Min(pitch.x, pitch.y), Mathf.Max(pitch.x, pitch.y)); }

        /// <summary>Plays one clip through GameAudio (2D, Effects slider). Does nothing when empty.</summary>
        public void Play(float delaySeconds = 0f)
        {
            var c = Pick();
            if (c != null) GameAudio.PlayEffect(c, RandomVolume(), RandomPitch(), delaySeconds);
        }
    }

    /// <summary>
    /// The custom ARena sounds of game events that are not part of the reward reveal: match outcomes, deaths, recruiting, resurrection,
    /// talents, the shop, the boss film. One asset: Assets/Resources/GameEventSounds.asset (Tools > Kaiju > Audio > Set Up ARena Event Sounds
    /// fills it from Audio/Effects/Mixed, following Mixed/ARena_Audio_Assignments.md). Empty pools are silent.
    /// The reward reveal's own sounds are on RewardRevealSettings. Everything plays through GameAudio, so the Effects slider controls it.
    /// </summary>
    [CreateAssetMenu(fileName = "GameEventSounds", menuName = "Kaiju/Game Event Sounds")]
    public sealed class GameEventSounds : ScriptableObject
    {
        public const string ResourceName = "GameEventSounds";

        [Header("Match outcome (one cue per finished match)")]
        [Tooltip("A regular (non-boss) win. ARena_Victory_A / _B.")]
        public ArenaSoundPool victory = new ArenaSoundPool();
        [Tooltip("A win against a Normal or Hard boss. ARena_Boss_Victory. Replaces the regular victory cue.")]
        public ArenaSoundPool bossVictory = new ArenaSoundPool();
        [Tooltip("A win against an Epic boss. Boss difficulty does not exist yet, so this is not played; it is here for when it does.")]
        public ArenaSoundPool epicBossVictory = new ArenaSoundPool();
        [Tooltip("Lost, but the hero lives (also a won team fight in which the hero fell, and a lost duel). ARena_Defeat_Survived_A / _B.")]
        public ArenaSoundPool defeatSurvived = new ArenaSoundPool();
        [Tooltip("The hero is dead for good. ARena_Hero_Death_A / _B / _Quick. Never together with the defeat cue.")]
        public ArenaSoundPool heroDeath = new ArenaSoundPool();
        [Tooltip("A new death is written into the Hall of the Fallen (once per death). ARena_Memento_Mori_Inscription.")]
        public ArenaSoundPool mementoMoriInscription = new ArenaSoundPool();
        [Tooltip("Seconds after the death cue before the inscription is heard.")]
        public float inscriptionDelay = 2.2f;

        [Header("Boss film")]
        [Tooltip("The boss is introduced (the film starts). Boss difficulty does not exist yet, so every boss uses the Normal cue. ARena_Boss_Intro_Normal.")]
        public ArenaSoundPool bossIntroNormal = new ArenaSoundPool();
        [Tooltip("Not played until bosses have a difficulty. ARena_Boss_Intro_Hard.")]
        public ArenaSoundPool bossIntroHard = new ArenaSoundPool();
        [Tooltip("Not played until bosses have a difficulty. ARena_Boss_Intro_Epic / _Epic_Alt (candidates).")]
        public ArenaSoundPool bossIntroEpic = new ArenaSoundPool();

        [Header("Heroes")]
        [Tooltip("A new hero joins (the first pick, or a recruit bought at the hub). ARena_Hero_Recruit.")]
        public ArenaSoundPool heroRecruit = new ArenaSoundPool();
        [Tooltip("A fallen hero is actually brought back (not when the scroll is bought). ARena_Hero_Resurrection.")]
        public ArenaSoundPool heroResurrection = new ArenaSoundPool();
        [Tooltip("A talent is learned or ranked up (not when it is only selected). ARena_Talent_Unlock.")]
        public ArenaSoundPool talentUnlock = new ArenaSoundPool();
        [Tooltip("Hero ascension with Gems. Ascension does not exist yet: leave empty until it does.")]
        public ArenaSoundPool heroAscension = new ArenaSoundPool();

        [Header("Shop")]
        [Tooltip("A purchase that worked, in the 2D or AR shop (never a failed one). ARena_Shop_Purchase.")]
        public ArenaSoundPool shopPurchase = new ArenaSoundPool();
        [Tooltip("The till chest on Murray's AR counter swings open. ARena_Shop_Chest_Open.")]
        public ArenaSoundPool shopChestOpen = new ArenaSoundPool();

        [Header("Interface")]
        [Tooltip("A tap on a button, tab or card of the Settings window. The project has no click sound yet, so this is empty (silent) until you add a short one (ARena_XP_Tick is a candidate).")]
        public ArenaSoundPool uiTap = new ArenaSoundPool { volume = 0.5f };

        // ------------------------------------------------------------------ access
        static GameEventSounds _current;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { _current = null; }

        /// <summary>The asset in Resources, or an empty (silent) stand-in.</summary>
        public static GameEventSounds Current
        {
            get
            {
                if (_current == null)
                {
                    _current = Resources.Load<GameEventSounds>(ResourceName);
                    if (_current == null)
                    {
                        Debug.LogWarning("[Audio] No GameEventSounds asset found. Run Tools > Kaiju > Audio > Set Up ARena Event Sounds. Event sounds are silent until then.");
                        _current = CreateInstance<GameEventSounds>();
                        _current.hideFlags = HideFlags.HideAndDontSave;
                    }
                }
                return _current;
            }
        }
    }
}
