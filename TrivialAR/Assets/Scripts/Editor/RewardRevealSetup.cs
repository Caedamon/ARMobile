// File: Assets/Scripts/Editor/RewardRevealSetup.cs
#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using Game;
using UnityEditor;
using UnityEngine;

// Tools > Kaiju > Rewards > Set Up Reward Reveal          -> Assets/Resources/RewardRevealSettings.asset
// Tools > Kaiju > Audio > Set Up ARena Event Sounds        -> Assets/Resources/GameEventSounds.asset
// Each makes its asset if it is missing and fills EMPTY sound pools with the ARena clips named in
// Audio/Effects/Mixed/ARena_Audio_Assignments.md. A pool that already has a clip is left alone, so your own choices are kept.
// Audition-only and rejected clips (previews, Victory_Quick, Defeat_Quick, Item_Legendary_A) are never assigned.
// Safe to run again (e.g. after importing new sounds).
namespace KaijuTools
{
    public static class RewardRevealSetup
    {
        const string Folder = "Assets/Resources";

        [MenuItem("Tools/Kaiju/Rewards/Set Up Reward Reveal")]
        public static void RunReveal()
        {
            bool created;
            var s = LoadOrCreate<RewardRevealSettings>(RewardRevealSettings.ResourceName, out created);
            var so = new SerializedObject(s);
            var log = new System.Text.StringBuilder();
            Fill(so, "smash", log, "ARena_Reward_Smash");
            Fill(so, "xpIntro", log, "ARena_XP_Intro");
            Fill(so, "xpTick", log, "ARena_XP_Tick");
            Fill(so, "xpTally", log, "ARena_XP_Tally");
            Fill(so, "xpTallyEnd", log, "ARena_XP_Tally_End");
            Fill(so, "levelUp", log, "ARena_Level_Up_B");                 // suggested default; ARena_Level_Up_A is the alternative
            Fill(so, "additionalLevelUp", log, "ARena_Additional_Level_Up");
            Fill(so, "coinDrop", log, "ARena_Gold_Coin_Drop_A", "ARena_Gold_Coin_Drop_B");
            Fill(so, "goldBagFinish", log, "ARena_Gold_Bag_Finish");
            Fill(so, "gemCollect", log, "ARena_Gem_Collect");
            Fill(so, "itemNormal", log, "ARena_Item_Normal");
            Fill(so, "itemMagical", log, "ARena_Item_Magical_A", "ARena_Item_Magical_B");
            Fill(so, "itemLegendary", log, "ARena_Item_Legendary_B");     // not _A (rejected)
            Fill(so, "codexNewEntry", log, "ARena_Codex_New_Entry");
            Fill(so, "codexLore", log, "ARena_Codex_Lore_Fragment");
            Fill(so, "codexStat", log, "ARena_Codex_Stat_Fragment");
            Fill(so, "other", log, "ARena_Reward_Other");
            Finish(s, so, created, log, "Reward reveal");
        }

        [MenuItem("Tools/Kaiju/Audio/Set Up ARena Event Sounds")]
        public static void RunEvents()
        {
            bool created;
            var s = LoadOrCreate<GameEventSounds>(GameEventSounds.ResourceName, out created);
            var so = new SerializedObject(s);
            var log = new System.Text.StringBuilder();
            Fill(so, "victory", log, "ARena_Victory_A", "ARena_Victory_B");
            Fill(so, "bossVictory", log, "ARena_Boss_Victory");
            Fill(so, "epicBossVictory", log, "ARena_Epic_Boss_Victory");
            Fill(so, "defeatSurvived", log, "ARena_Defeat_Survived_A", "ARena_Defeat_Survived_B");
            Fill(so, "heroDeath", log, "ARena_Hero_Death_A", "ARena_Hero_Death_B", "ARena_Hero_Death_Quick");
            Fill(so, "mementoMoriInscription", log, "ARena_Memento_Mori_Inscription");
            Fill(so, "bossIntroNormal", log, "ARena_Boss_Intro_Normal");
            Fill(so, "bossIntroHard", log, "ARena_Boss_Intro_Hard");
            Fill(so, "bossIntroEpic", log, "ARena_Boss_Intro_Epic", "ARena_Boss_Intro_Epic_Alt");
            Fill(so, "heroRecruit", log, "ARena_Hero_Recruit");
            Fill(so, "heroResurrection", log, "ARena_Hero_Resurrection");
            Fill(so, "talentUnlock", log, "ARena_Talent_Unlock");
            Fill(so, "shopPurchase", log, "ARena_Shop_Purchase");
            Fill(so, "shopChestOpen", log, "ARena_Shop_Chest_Open");
            // heroAscension stays empty on purpose: ascension does not exist yet.
            Finish(s, so, created, log, "ARena event sounds");
        }

        static T LoadOrCreate<T>(string resourceName, out bool created) where T : ScriptableObject
        {
            string path = Folder + "/" + resourceName + ".asset";
            var s = AssetDatabase.LoadAssetAtPath<T>(path);
            created = false;
            if (s != null) return s;
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets", "Resources");
            s = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(s, path);
            created = true;
            return s;
        }

        static void Finish(Object asset, SerializedObject so, bool created, System.Text.StringBuilder log, string title)
        {
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            string msg = (created ? "Made " : "Updated ") + AssetDatabase.GetAssetPath(asset) + ".\n\n" +
                         (log.Length > 0 ? log.ToString() : "Nothing to fill: every pool already has its sounds.");
            Debug.Log("[Audio] " + title + ": " + msg.Replace("\n", "  "));
            Selection.activeObject = asset;
            EditorUtility.DisplayDialog(title, msg, "OK");
        }

        // Fills the pool's clip list only when it holds no clip at all.
        static void Fill(SerializedObject so, string poolField, System.Text.StringBuilder log, params string[] clipNames)
        {
            var clips = so.FindProperty(poolField + ".clips");
            if (clips == null) { log.Append("(no field ").Append(poolField).Append(")\n"); return; }
            for (int i = 0; i < clips.arraySize; i++)
                if (clips.GetArrayElementAtIndex(i).objectReferenceValue != null) return;   // already chosen: keep it

            var found = new List<AudioClip>();
            foreach (var n in clipNames)
            {
                var c = FindClip(n);
                if (c != null) found.Add(c); else log.Append("Not found: ").Append(n).Append('\n');
            }
            if (found.Count == 0) return;
            clips.arraySize = found.Count;
            for (int i = 0; i < found.Count; i++) clips.GetArrayElementAtIndex(i).objectReferenceValue = found[i];
            log.Append(poolField).Append(": ").Append(string.Join(", ", found.Select(c => c.name).ToArray())).Append('\n');
        }

        // Prefers the copy in the Mixed folder, and an .ogg over a .wav of the same name.
        static AudioClip FindClip(string clipName)
        {
            var paths = AssetDatabase.FindAssets(clipName + " t:AudioClip")
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => System.IO.Path.GetFileNameWithoutExtension(p) == clipName)
                .OrderBy(p => p.Contains("/Mixed/") ? 0 : 1)
                .ThenBy(p => p.EndsWith(".ogg") ? 0 : 1)
                .ToList();
            return paths.Count > 0 ? AssetDatabase.LoadAssetAtPath<AudioClip>(paths[0]) : null;
        }
    }
}
#endif
