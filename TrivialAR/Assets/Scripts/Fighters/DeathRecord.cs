// File: Assets/Scripts/Fighters/DeathRecord.cs
using System;

namespace Fighters
{
    /// <summary>
    /// One death of a hero. A hero who is resurrected and dies again gets another record: the old ones are never edited, removed or re-written.
    /// The texts (epitaph, legend, epithet) are written ONCE, at the moment of death, and stored here. Adding new text variations to the game later
    /// therefore never changes what an old memorial says.
    /// Field names are kept stable (they are saved with JsonUtility); `fights` and `heroLevel` match the DeathNote of the Shop1 package, so saves made with it still load.
    /// </summary>
    [Serializable]
    public sealed class DeathRecord
    {
        public int number;                      // 1 = the first death, 2 = the second ...
        public int heroLevel;                   // level at death
        public int fights;                      // battle number: the hero's total fights when he died (the lethal one included)
        public int winsAtDeath = -1;            // -1 = not recorded (old records)
        public int battlesSurvived;             // fights since the last resurrection (or since the start) up to and including the lethal one

        public string killerName = "";
        public string killerArchetype = "";     // the archetype (class) of the killer, e.g. "Skeleton Warrior"; empty when unknown
        public int killerLevel;
        public bool killerIsBoss;
        public int killerKind;                  // 0 human, 1 undead, 2 robot (Game.FallenKind)
        public FightMode mode = FightMode.DeathMatch;   // encounter type

        // frozen at the time of death
        public string epitaph = "";
        public string legend = "";              // the closing line on the memorial's right page
        public string epithet = "";             // "The Veteran", "The Twice-Fallen" ...

        public bool resurrected;                // a Scroll of Resurrection has brought him back from THIS death
        public string dateUtc = "";             // when it happened (ISO 8601, UTC)

        public int BattleNumber { get { return fights < 1 ? 1 : fights; } }
    }
}
