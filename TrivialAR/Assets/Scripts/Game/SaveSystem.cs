using System;
using System.Collections.Generic;
using System.IO;
using Fighters;
using UnityEngine;

namespace Game
{
    [Serializable]
    public sealed class SaveData
    {
        public int version = 2;
        public const int RosterMax = 4;                 // the roster: the active hero (fighter) plus the inactive ones (reserve), at most this many living heroes
        public bool hasFighter;                         // JsonUtility can't store "null", so use a flag
        public FighterData fighter = new FighterData();
        public int totalWins;
        public List<FallenFighter> fallen = new List<FallenFighter>();   // the graveyard (oldest first)
        public RunState run = new RunState();                           // the fight schedule in progress (3 fights + finale)
        public int runsWon;                                             // finished schedules (finale won)
        public List<FighterData> reserve = new List<FighterData>();     // the inactive heroes of the roster (the active one is `fighter`); at most RosterMax - 1
        public bool expansionUnlocked;                                  // the Expansion Arena was unlocked (stays so); old saves read false and unlock on the next hub visit if they qualify
        // Expansion Arena company (Roster1): heroes promoted out of the roster above for good; they fight only in the Expansion Arena.
        // Never shown on Standard screens. Old saves read empty. At most ExpansionSettings.expansionRosterMax.
        public List<FighterData> expansionRoster = new List<FighterData>();
    }

    /// <summary>One JSON file in Application.persistentDataPath.</summary>
    public static class SaveSystem
    {
        static string FilePath { get { return Path.Combine(Application.persistentDataPath, "save.json"); } }

        public static SaveData Load()
        {
            try
            {
                if (!File.Exists(FilePath)) return null;
                var data = JsonUtility.FromJson<SaveData>(File.ReadAllText(FilePath));
                if (data != null && data.fallen == null) data.fallen = new List<FallenFighter>();   // saves from before the Book
                if (data != null && data.run == null) data.run = new RunState();                   // saves from before the schedule
                if (data != null && data.run.cards == null) data.run.cards = new List<FightCard>();
                if (data != null && data.reserve == null) data.reserve = new List<FighterData>();          // saves from before the Reserve
                if (data != null && data.expansionRoster == null) data.expansionRoster = new List<FighterData>();   // saves from before Roster1
                if (data != null)                                                                  // ascension history (saves from before Gems could be spent)
                {
                    if (data.fighter != null) data.fighter.EnsureAscensionHistory();
                    foreach (var r in data.reserve) if (r != null) r.EnsureAscensionHistory();
                    foreach (var x in data.expansionRoster) if (x != null) x.EnsureAscensionHistory();
                    foreach (var g in data.fallen) if (g != null && g.snapshot != null) g.snapshot.EnsureAscensionHistory();
                }
                GraveLedger.Normalize(data);                                                       // one memorial per hero, death history and frozen epitaphs (see GraveLedger)
                return data;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Save] Could not read save file: " + e.Message);
                return null;
            }
        }

        public static void Save(SaveData data)
        {
            try
            {
                GraveLedger.Normalize(data);
                File.WriteAllText(FilePath, JsonUtility.ToJson(data, true));
            }
            catch (Exception e) { Debug.LogWarning("[Save] Could not write save file: " + e.Message); }
        }

        public static void Delete()
        {
            try { if (File.Exists(FilePath)) File.Delete(FilePath); }
            catch (Exception e) { Debug.LogWarning("[Save] Could not delete save file: " + e.Message); }
        }
    }
}
