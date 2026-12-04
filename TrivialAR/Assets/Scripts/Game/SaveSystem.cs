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
