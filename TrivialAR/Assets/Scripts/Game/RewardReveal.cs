// File: Assets/Scripts/Game/RewardReveal.cs
using System.Collections.Generic;
using Economy;
using Fighters;
using UnityEngine;

namespace Game
{
    /// <summary>The kinds of reward card. A new kind only needs a value here, a factory below and (optionally) its own effect in RewardRevealView.</summary>
    public enum RewardKind { Gold = 0, Gems = 1, Item = 2, Codex = 3, Other = 4 }

    /// <summary>
    /// One reward card of the reveal. Plain data, made AFTER the reward was granted and saved: showing it (or skipping it) changes nothing.
    /// </summary>
    public sealed class RewardCard
    {
        public RewardKind kind;
        public string heading;        // small line at the top: "GOLD", "LEGENDARY", "CODEX"
        public string name;           // "Scroll of Shielding", "Gold", "Skeleton Minion"
        public string detail;         // "Prize money", "12 words of lore revealed"
        public int amount;            // Gold / Gems / item count (0 = no number)
        public int quality = -1;      // items: 0 Normal, 1 Magical, 2 Legendary (ItemQuality); -1 = none
        public Sprite icon;           // items: the item's icon
        public Color accent = Color.white;
        public CodexGainKind codexKind;   // Codex cards: new entry, lore or stat fragment (each has its own sound)

        public static RewardCard Gold(int amount, string name, string detail)
        {
            return new RewardCard { kind = RewardKind.Gold, heading = "GOLD", name = name, detail = detail, amount = amount,
                                    accent = new Color(1f, 0.80f, 0.25f, 1f) };
        }

        public static RewardCard Gems(int amount, string detail)
        {
            return new RewardCard { kind = RewardKind.Gems, heading = "GEMS", name = amount == 1 ? "Gem" : "Gems", detail = detail, amount = amount,
                                    accent = new Color(0.78f, 0.42f, 1f, 1f) };
        }

        /// <summary>A Gem card with its own gem picture (the boss difficulty's gem) and colour. icon null = the reveal's gemSprite or a drawn diamond.</summary>
        public static RewardCard Gems(int amount, string detail, Sprite icon, Color accent)
        {
            var c = Gems(amount, detail);
            c.icon = icon;
            c.accent = accent;
            return c;
        }

        public static RewardCard Item(ShopItemDefinition item, ItemQuality q, int count)
        {
            return new RewardCard
            {
                kind = RewardKind.Item,
                heading = ItemQualities.Label(q).ToUpperInvariant(),
                name = item.displayName,
                detail = "Added to your satchel",
                amount = count,
                quality = (int)q,
                icon = item.icon,
                accent = ItemQualities.Colour(q),
            };
        }

        public static RewardCard Codex(ArchetypeDefinition a, CodexGainKind kind, string what, string detail, bool fullyResearched)
        {
            string cls = a != null && !string.IsNullOrEmpty(a.classLabel) ? a.classLabel : null;
            string d = detail;
            if (!string.IsNullOrEmpty(cls)) d = cls + "\n" + d;
            if (fullyResearched) d += "\nFully researched!";
            return new RewardCard { kind = RewardKind.Codex, codexKind = kind, heading = what.ToUpperInvariant(), name = a != null ? a.displayName : "?", detail = d,
                                    accent = new Color(0.55f, 0.85f, 1f, 1f) };
        }

        public static RewardCard Other(string heading, string name, string detail, int amount, Sprite icon, Color accent)
        {
            return new RewardCard { kind = RewardKind.Other, heading = heading, name = name, detail = detail, amount = amount, icon = icon, accent = accent };
        }
    }

    /// <summary>Everything one fight gave, in the order it is revealed. Filled by GameController.Rewards.cs.</summary>
    public sealed class MatchRewards
    {
        public string heroName = "";
        public ArenaSoundPool outcome;        // the match outcome cue (victory, boss victory, defeat survived), played as the reveal opens
        public int xpGained;                  // 0 = no Experience stage
        public int levelBefore, xpBefore;     // XP inside the level, as FighterData.xp
        public int levelAfter, xpAfter;
        public readonly List<string> levelUpLines = new List<string>();   // "MIGHT +1", "+1 stat point"
        public readonly List<RewardCard> cards = new List<RewardCard>();

        public bool HasXp { get { return xpGained > 0; } }
        public bool IsEmpty { get { return !HasXp && cards.Count == 0; } }
        public int LevelsGained { get { return Mathf.Max(0, levelAfter - levelBefore); } }

        /// <summary>Gold first, then Gems, items (best quality last, so a Legendary ends the show), Codex, anything else.</summary>
        public List<RewardCard> Ordered()
        {
            var list = new List<RewardCard>(cards);
            var index = new Dictionary<RewardCard, int>();
            for (int i = 0; i < list.Count; i++) index[list[i]] = i;
            list.Sort((a, b) =>
            {
                int c = ((int)a.kind).CompareTo((int)b.kind);
                if (c == 0 && a.kind == RewardKind.Item) c = a.quality.CompareTo(b.quality);
                return c != 0 ? c : index[a].CompareTo(index[b]);
            });
            return list;
        }
    }
}
