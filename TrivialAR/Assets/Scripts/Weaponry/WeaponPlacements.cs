using System.Collections.Generic;
using UnityEngine;

namespace Weaponary
{
    /// <summary>
    /// Where every weapon sits in the hand: position and rotation relative to the hand socket (handslot.r / handslot.l), by prefab name.
    /// Read from the Barbarian prefab where each weapon was placed by hand (the groups 1h.R, 2H.R, 2H.Mage.R, Fist.R and 1H.L, 1H.Mage.L,
    /// OffHand.L, Magic.OffHand.L, Shield.L, Fist.L). A weapon that is not in the list is placed the old way (grip offset + Main / Offhand Euler).
    /// To change a weapon: change its row here (position x, y, z and rotation x, y, z, w as a quaternion).
    /// </summary>
    public static class WeaponPlacements
    {
        public struct Place
        {
            public Vector3 pos;
            public Quaternion rot;
        }

        static Place P(float px, float py, float pz, float qx, float qy, float qz, float qw)
        {
            return new Place { pos = new Vector3(px, py, pz), rot = new Quaternion(qx, qy, qz, qw) };
        }

        public static bool TryRight(string prefabName, out Place place) { return Right.TryGetValue(prefabName, out place); }
        public static bool TryLeft(string prefabName, out Place place) { return Left.TryGetValue(prefabName, out place); }

        // ---------------------------------------------------------------- right hand (handslot.r)
        static readonly Dictionary<string, Place> Right = new Dictionary<string, Place>
        {
            { "1H_Axe", P(0.0f, 0.0f, 0.0f,  0.0f, 0.0f, 0.0f, 1.0f) },   // 1h.R
            { "1H_Crossbow", P(0.0f, 0.0f, 0.0f,  0.5f, -0.5f, -0.5f, 0.5f) },   // 1H.Range.R
            { "1H_Sword", P(0.0f, 0.0f, 0.0f,  0.0f, 0.0f, 0.0f, 1.0f) },   // 1h.R
            { "2H_Axe", P(0.0f, 0.0f, 0.0f,  0.0f, 0.0f, 0.0f, 1.0f) },   // 2H.R
            { "2H_Crossbow 1", P(0.0f, 0.084f, 0.141f,  0.5f, -0.5f, -0.5f, 0.5f) },   // 2H.Range.R
            { "2H_Staff", P(0.0f, 0.0f, 0.0f,  0.0f, 0.0f, 0.0f, 1.0f) },   // 2H.Mage.R
            { "2H_Sword", P(0.0f, 0.0f, 0.0f,  0.0f, 0.0f, 0.0f, 1.0f) },   // 2H.R
            { "axe_A", P(0.0f, 0.0f, 0.0f,  0.0f, 0.0f, 0.0f, 1.0f) },   // 1h.R
            { "axe_B", P(0.0f, 0.0f, 0.0f,  0.0f, 0.0f, 0.0f, 1.0f) },   // 1h.R
            { "axe_C", P(0.0f, 0.0f, 0.0f,  0.0f, 1.0f, 0.0f, 0.0f) },   // 1h.R
            { "axe_D", P(0.0f, 0.0f, 0.0f,  0.0f, 1.0f, 0.0f, 0.0f) },   // 1h.R
            { "BlackKnight_Sword", P(0.0f, 0.0f, 0.0f,  0.0f, 0.0f, 0.0f, 1.0f) },   // 1h.R
            { "BlackKnight_Sword_Large", P(0.0f, 0.0f, 0.0f,  0.0f, 0.0f, 0.0f, 1.0f) },   // 2H.R
            { "bow_A", P(0.0f, 0.0f, 0.0f,  0.5f, -0.5f, -0.5f, 0.5f) },   // 2H.Range.R
            { "bow_A_withString", P(0.0f, 0.0f, 0.0f,  0.5f, -0.5f, -0.5f, 0.5f) },   // 2H.Range.R
            { "bow_B", P(0.0f, 0.0f, 0.0f,  0.5f, -0.5f, -0.5f, 0.5f) },   // 2H.Range.R
            { "bow_B_withString", P(0.0f, 0.0f, 0.0f,  0.5f, -0.5f, -0.5f, 0.5f) },   // 2H.Range.R
            { "bow_C", P(0.0f, 0.0f, 0.0f,  0.5f, -0.5f, -0.5f, 0.5f) },   // 2H.Range.R
            { "bow_C_withString", P(0.0f, 0.0f, 0.0f,  0.5f, -0.5f, -0.5f, 0.5f) },   // 2H.Range.R
            { "Caveman_Axe", P(0.0f, 0.0f, 0.0f,  0.0f, 1.0f, 0.0f, 0.0f) },   // 1h.R
            { "Caveman_Club", P(0.0f, 0.0f, 0.0f,  0.0f, 0.0f, 0.0f, 1.0f) },   // 1h.R
            { "Caveman_Spear", P(0.0f, 0.0f, 0.0f,  0.0f, 0.0f, 0.0f, 1.0f) },   // 2H.R
            { "CombatMech_Axe", P(0.0f, 0.0f, 0.0f,  0.0f, -0.707107f, 0.0f, 0.707107f) },   // 2H.R
            { "CombatMech_Minigun", P(0.0f, 0.5f, 0.0f,  0.0f, 0.707107f, 0.707107f, 0.0f) },   // 2H.Range.R
            { "dagger_A", P(0.0f, 0.0f, 0.0f,  0.0f, 0.0f, 0.0f, 1.0f) },   // 1h.R
            { "dagger_B", P(0.0f, 0.0f, 0.0f,  0.0f, 0.0f, 0.0f, 1.0f) },   // 1h.R
            { "dagger_C", P(0.0f, 0.0f, 0.0f,  0.0f, 1.0f, 0.0f, 0.0f) },   // 1h.R
            { "Druid_Staff", P(0.0f, 0.0f, 0.0f,  0.0f, 0.0f, 0.0f, 1.0f) },   // 2H.Mage.R
            { "fistweapon_A", P(0.0f, 0.0f, 0.065f,  0.0f, 0.707107f, 0.707107f, 0.0f) },   // Fist.R
            { "fistweapon_B", P(0.0f, 0.0f, 0.065f,  0.0f, 0.707107f, 0.707107f, 0.0f) },   // Fist.R
            { "fistweapon_C_right", P(0.0f, 0.0f, 0.065f,  0.0f, -0.707107f, -0.707107f, 0.0f) },   // Fist.R
            { "halberd", P(0.0f, 0.0f, 0.0f,  0.0f, 1.0f, 0.0f, 0.0f) },   // 2H.R
            { "hammer_A", P(0.0f, 0.0f, 0.0f,  0.0f, 0.0f, 0.0f, 1.0f) },   // 2H.R
            { "hammer_B", P(0.0f, 0.0f, 0.0f,  0.0f, 0.0f, 0.0f, 1.0f) },   // 2H.R
            { "hammer_C", P(0.0f, 0.0f, 0.0f,  0.0f, 0.0f, 0.0f, 1.0f) },   // 2H.R
            { "hammer_D", P(0.0f, 0.0f, 0.0f,  0.0f, 0.0f, 0.0f, 1.0f) },   // 2H.R
            { "Knife", P(0.0f, 0.0f, 0.0f,  0.0f, 0.0f, 0.0f, 1.0f) },   // 1h.R
            { "Ninja_Katana", P(0.0f, 0.0f, 0.0f,  0.0f, 1.0f, 0.0f, 0.0f) },   // 1h.R
            { "Ninja_Shuriken", P(0.0f, 0.0f, 0.0f,  0.5f, -0.5f, -0.5f, 0.5f) },   // 1H.Range.R
            { "Orc_Axe", P(0.0f, 0.0f, 0.0f,  0.0f, 0.0f, 0.0f, 1.0f) },   // 1h.R
            { "Orc_Club", P(0.0f, 0.0f, 0.0f,  0.0f, 0.0f, 0.0f, 1.0f) },   // 1h.R
            { "Orc_WardrumStick", P(0.0f, 0.0f, 0.0f,  0.0f, 0.0f, 0.0f, 1.0f) },   // 1h.R
            { "paladin_hammer", P(0.0f, 0.0f, 0.0f,  0.0f, 0.707107f, 0.0f, 0.707107f) },   // 1h.R
            { "scythe", P(0.0f, 0.0f, 0.0f,  0.0f, 1.0f, 0.0f, 0.0f) },   // 2H.R
            { "spear_A", P(0.0f, 0.0f, 0.0f,  0.0f, 0.0f, 0.0f, 1.0f) },   // 2H.R
            { "spear_B", P(0.0f, 0.0f, 0.0f,  0.0f, 0.0f, 0.0f, 1.0f) },   // 2H.R
            { "staff_A", P(0.0f, 0.0f, 0.0f,  0.0f, 0.0f, 0.0f, 1.0f) },   // 2H.Mage.R
            { "staff_B", P(0.0f, 0.0f, 0.0f,  0.0f, 0.0f, 0.0f, 1.0f) },   // 2H.Mage.R
            { "staff_C", P(0.0f, 0.0f, 0.0f,  0.0f, 0.0f, 0.0f, 1.0f) },   // 2H.Mage.R
            { "staff_D", P(0.0f, 0.0f, 0.0f,  0.0f, 0.0f, 0.0f, 1.0f) },   // 2H.Mage.R
            { "sword_B", P(0.0f, 0.0f, 0.0f,  0.0f, 0.0f, 0.0f, 1.0f) },   // 1h.R
            { "sword_C", P(0.0f, 0.0f, 0.0f,  0.0f, 1.0f, 0.0f, 0.0f) },   // 2H.R
            { "sword_D", P(0.0f, 0.0f, 0.0f,  0.0f, 0.0f, 0.0f, 1.0f) },   // 1h.R
            { "sword_E", P(0.0f, 0.0f, 0.0f,  0.0f, 0.0f, 0.0f, 1.0f) },   // 2H.R
            { "sword_F", P(0.0f, 0.0f, 0.0f,  0.0f, 1.0f, 0.0f, 0.0f) },   // 1h.R
            { "sword_G", P(0.0f, 0.0f, 0.0f,  0.0f, 1.0f, 0.0f, 0.0f) },   // 2H.R
            { "Throwable", P(0.0f, 0.0f, 0.0f,  0.0f, 0.0f, 0.0f, 1.0f) },   // 1H.Range.R
            { "Tiefling_Sword", P(0.0f, 0.0f, 0.0f,  0.0f, 1.0f, 0.0f, 0.0f) },   // 1h.R
            { "Vampire_Sword", P(0.0f, 0.0f, 0.0f,  0.0f, 0.0f, 0.0f, 1.0f) },   // 1h.R
            { "Woodcutters_Axe", P(0.0f, 0.0f, 0.0f,  0.0f, 1.0f, 0.0f, 0.0f) },   // 1h.R
        };

        // ---------------------------------------------------------------- left hand (handslot.l)
        static readonly Dictionary<string, Place> Left = new Dictionary<string, Place>
        {
            { "1H_Axe", P(0.0f, 0.0f, 0.0f,  0.0f, 1.0f, 0.0f, 0.0f) },   // 1H.L
            { "1H_Axe_Offhand", P(0.0f, 0.0f, 0.0f,  0.0f, 0.0f, 0.0f, 1.0f) },   // OffHand.L
            { "1H_Crossbow", P(0.0f, 0.0f, 0.0f,  0.5f, -0.5f, -0.5f, 0.5f) },   // 1H.Range.L
            { "1H_Sword", P(0.0f, 0.0f, 0.0f,  0.0f, 0.0f, 0.0f, 1.0f) },   // 1H.L
            { "1H_Sword_Offhand", P(0.0f, 0.0f, 0.0f,  0.0f, 0.0f, 0.0f, 1.0f) },   // OffHand.L
            { "1H_Wand", P(0.0f, 0.0f, 0.0f,  0.0f, 0.0f, 0.0f, 1.0f) },   // 1H.Mage.L
            { "axe_A", P(0.0f, 0.0f, 0.0f,  0.0f, 0.0f, 0.0f, 1.0f) },   // 1H.L
            { "axe_B", P(0.0f, 0.0f, 0.0f,  0.0f, 0.0f, 0.0f, 1.0f) },   // 1H.L
            { "axe_C", P(0.0f, 0.0f, 0.0f,  0.0f, 0.0f, 0.0f, 1.0f) },   // 1H.L
            { "axe_D", P(0.0f, 0.0f, 0.0f,  0.0f, 0.0f, 0.0f, 1.0f) },   // 1H.L
            { "Badge_Shield", P(0.0f, 0.017012f, 0.155885f,  0.0f, 0.0f, 0.0f, 1.0f) },   // Shield.L
            { "Barbarian_Round_Shield", P(0.0f, 0.017012f, 0.155885f,  0.0f, 0.0f, 0.0f, 1.0f) },   // Shield.L
            { "BlackKnight_Shield", P(0.0f, 0.017012f, 0.155885f,  0.0f, 0.0f, 0.0f, 1.0f) },   // Shield.L
            { "BlackKnight_Shield_Large", P(0.0f, 0.017012f, 0.155885f,  0.0f, 0.0f, 0.0f, 1.0f) },   // Shield.L
            { "BlackKnight_Sword", P(0.0f, 0.0f, 0.0f,  0.0f, 0.0f, 0.0f, 1.0f) },   // 1H.L
            { "Caveman_Axe", P(0.0f, 0.0f, 0.0f,  0.0f, 0.0f, 0.0f, 1.0f) },   // 1H.L
            { "Caveman_Club", P(0.0f, 0.0f, 0.0f,  0.0f, 0.0f, 0.0f, 1.0f) },   // 1H.L
            { "dagger_A", P(0.0f, 0.0f, 0.0f,  0.0f, 0.0f, 0.0f, 1.0f) },   // 1H.L
            { "dagger_B", P(0.0f, 0.0f, 0.0f,  0.0f, 0.0f, 0.0f, 1.0f) },   // 1H.L
            { "dagger_C", P(0.0f, 0.0f, 0.0f,  0.0f, 0.0f, 0.0f, 1.0f) },   // 1H.L
            { "fistweapon_A", P(0.0f, 0.0f, 0.065f,  0.707107f, 0.0f, 0.0f, 0.707107f) },   // Fist.L
            { "fistweapon_B", P(0.0f, 0.0f, 0.065f,  0.707107f, 0.0f, 0.0f, 0.707107f) },   // Fist.L
            { "fistweapon_C_left", P(0.0f, 0.0f, 0.065f,  0.0f, 0.707107f, 0.707107f, 0.0f) },   // Fist.L
            { "Knife", P(0.0f, 0.0f, 0.0f,  0.0f, 0.0f, 0.0f, 1.0f) },   // 1H.L
            { "Knife_Offhand", P(0.0f, 0.0f, 0.0f,  0.0f, 0.0f, 0.0f, 1.0f) },   // OffHand.L
            { "Ninja_Katana", P(0.0f, 0.0f, 0.0f,  0.0f, 0.0f, 0.0f, 1.0f) },   // 1H.L
            { "Ninja_Shuriken", P(0.0f, 0.0f, 0.0f,  0.5f, -0.5f, -0.5f, 0.5f) },   // 1H.Range.L
            { "Orc_Axe", P(0.0f, 0.0f, 0.0f,  0.0f, 0.0f, 0.0f, 1.0f) },   // 1H.L
            { "Orc_Club", P(0.0f, 0.0f, 0.0f,  0.0f, 0.0f, 0.0f, 1.0f) },   // 1H.L
            { "Orc_WardrumStick", P(0.0f, 0.0f, 0.0f,  0.0f, 0.0f, 0.0f, 1.0f) },   // 1H.L
            { "paladin_book", P(0.144f, 0.0f, 0.0f,  0.0f, 0.707107f, 0.0f, 0.707107f) },   // Magic.OffHand.L
            { "paladin_hammer", P(0.0f, 0.0f, 0.0f,  0.0f, 0.707107f, 0.0f, 0.707107f) },   // 1H.L
            { "paladin_shield", P(0.0f, 0.017012f, 0.155885f,  0.0f, 0.0f, 0.0f, 1.0f) },   // Shield.L
            { "Rectangle_Shield", P(0.0f, 0.017012f, 0.155885f,  0.0f, 0.0f, 0.0f, 1.0f) },   // Shield.L
            { "Round_Shield", P(0.0f, 0.017012f, 0.155885f,  0.0f, 0.0f, 0.0f, 1.0f) },   // Shield.L
            { "shield_A", P(0.0f, 0.017012f, 0.155885f,  0.0f, 0.0f, 0.0f, 1.0f) },   // Shield.L
            { "shield_B", P(0.0f, 0.017012f, 0.155885f,  0.0f, 0.0f, 0.0f, 1.0f) },   // Shield.L
            { "shield_C", P(0.0f, 0.017012f, 0.155885f,  0.0f, 0.0f, 0.0f, 1.0f) },   // Shield.L
            { "shield_D", P(0.0f, 0.017012f, 0.155885f,  0.0f, 0.0f, 0.0f, 1.0f) },   // Shield.L
            { "Spellbook", P(0.233f, 0.0f, 0.0f,  0.5f, 0.5f, -0.5f, 0.5f) },   // Magic.OffHand.L
            { "Spike_Shield", P(0.0f, 0.017012f, 0.155885f,  0.0f, 0.0f, 0.0f, 1.0f) },   // Shield.L
            { "sword_B", P(0.0f, 0.0f, 0.0f,  0.0f, 0.0f, 0.0f, 1.0f) },   // 1H.L
            { "sword_D", P(0.0f, 0.0f, 0.0f,  0.0f, 0.0f, 0.0f, 1.0f) },   // 1H.L
            { "sword_F", P(0.0f, 0.0f, 0.0f,  0.0f, 0.0f, 0.0f, 1.0f) },   // 1H.L
            { "Throwable", P(0.0f, 0.0f, 0.0f,  0.0f, 0.0f, 0.0f, 1.0f) },   // 1H.Range.L
            { "Tiefling_Sword", P(0.0f, 0.0f, 0.0f,  0.0f, 0.0f, 0.0f, 1.0f) },   // 1H.L
            { "Vampire_Sword", P(0.0f, 0.0f, 0.0f,  0.0f, 0.0f, 0.0f, 1.0f) },   // 1H.L
            { "wand_A", P(0.0f, 0.0f, 0.0f,  0.0f, 0.0f, 0.0f, 1.0f) },   // 1H.Mage.L
            { "wand_B", P(0.0f, 0.0f, 0.0f,  0.0f, 0.0f, 0.0f, 1.0f) },   // 1H.Mage.L
            { "Woodcutters_Axe", P(0.0f, 0.0f, 0.0f,  0.0f, 0.0f, 0.0f, 1.0f) },   // 1H.L
        };
    }
}
