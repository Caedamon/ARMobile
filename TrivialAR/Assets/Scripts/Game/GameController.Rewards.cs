// File: Assets/Scripts/Game/GameController.Rewards.cs
using Economy;
using Fighters;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// The reward reveal after a fight (part of GameController, a partial class).
    /// Every reward is calculated and GRANTED first, by the code that always did it (XP in EnterResult, Gold and drops in
    /// ShopOnFightEnd, Codex fragments in CodexOnVictory), and saved. Those places only also add a card to _rewards here.
    /// Then RewardRevealView shows the cards one by one, and only after that the old result screen appears.
    /// The reveal never changes what was won: it only reads a finished MatchRewards. Skipping it cannot lose or duplicate anything.
    /// </summary>
    public sealed partial class GameController
    {
        [Header("Reward reveal")]
        [Tooltip("Sounds, timings and colours of the reveal. Empty = Resources/RewardRevealSettings (made by Tools > Kaiju > Rewards > Set Up Reward Reveal), or built-in defaults without sounds.")]
        [SerializeField] RewardRevealSettings rewardRevealSettings;

        MatchRewards _rewards;          // what the fight that just ended gave (filled while the result is worked out)
        RewardRevealView _rewardView;   // the reveal that is on screen, if any

        bool RewardRevealPlaying { get { return _rewardView != null; } }

        /// <summary>The ARena event sounds (outcomes, deaths, recruiting ...). Empty pools are silent.</summary>
        static GameEventSounds Sounds { get { return GameEventSounds.Current; } }

        RewardRevealSettings RevealSettings
        {
            get { return rewardRevealSettings != null ? rewardRevealSettings : RewardRevealSettings.Current; }
        }

        // ------------------------------------------------------------------ collecting (called where the rewards are granted)
        void RewardsBegin(FighterData hero)
        {
            _rewards = new MatchRewards();
            _rewards.heroName = hero != null ? hero.displayName : "";
        }

        void RewardXp(FighterData hero, LevelUpResult up, int levelBefore, int xpBefore)
        {
            if (_rewards == null || hero == null || up == null || up.xpGained <= 0) return;
            _rewards.xpGained = up.xpGained;
            _rewards.levelBefore = levelBefore;
            _rewards.xpBefore = xpBefore;
            _rewards.levelAfter = hero.level;
            _rewards.xpAfter = hero.xp;
            _rewards.levelUpLines.Clear();
            if (up.levelsGained > 0)
            {
                foreach (var g in up.statGains) _rewards.levelUpLines.Add(g);
                if (up.pointsGained > 0)
                    _rewards.levelUpLines.Add("+" + up.pointsGained + (up.pointsGained == 1 ? " stat point" : " stat points"));
                if (up.talentPointsGained > 0)
                    _rewards.levelUpLines.Add("+" + up.talentPointsGained + (up.talentPointsGained == 1 ? " talent point" : " talent points"));
            }
        }

        // purse: a Gold drop from an opponent, not the pay for the fight
        void RewardGold(int amount, bool purse)
        {
            if (_rewards == null || amount <= 0) return;
            _rewards.cards.Add(RewardCard.Gold(amount, purse ? "A purse of Gold" : "Gold", purse ? "Dropped by a fallen foe" : "Prize money"));
        }

        /// <summary>Gems are not in the game yet: whatever awards them later calls this, and the Gem card is shown.</summary>
        void RewardGems(int amount, string why)
        {
            if (_rewards == null || amount <= 0) return;
            _rewards.cards.Add(RewardCard.Gems(amount, why));
        }

        void RewardLoot(LootDrops.Result loot)
        {
            if (_rewards == null || loot == null) return;
            foreach (var d in loot.items)
                if (d.item != null) _rewards.cards.Add(RewardCard.Item(d.item, d.quality, 1));
            if (loot.gold > 0) RewardGold(loot.gold, true);
        }

        // archetypes met for the first time in this fight
        void RewardCodexMet()
        {
            if (_rewards != null)
                foreach (var a in _codexMet)
                    if (a != null) _rewards.cards.Add(RewardCard.Codex(a, CodexGainKind.Discovered, "New in the Codex", "Name and portrait recorded in the Book", false));
            _codexMet.Clear();
        }

        void RewardCodex(CodexGain g)
        {
            if (_rewards == null || g == null || g.archetype == null) return;
            switch (g.kind)
            {
                case CodexGainKind.Discovered:
                    _rewards.cards.Add(RewardCard.Codex(g.archetype, CodexGainKind.Discovered, "New in the Codex", "Name and portrait recorded in the Book", g.fullyResearched));
                    break;
                case CodexGainKind.Lore:
                    _rewards.cards.Add(RewardCard.Codex(g.archetype, CodexGainKind.Lore, "Lore fragment",
                        g.words + (g.words == 1 ? " word" : " words") + " of lore revealed", g.fullyResearched));
                    break;
                case CodexGainKind.Modifier:
                    _rewards.cards.Add(RewardCard.Codex(g.archetype, CodexGainKind.Modifier, "Stat fragment",
                        ArchetypeRules.Label(g.modifier.kind) + " " + (g.modifier.points > 0 ? "+" : "") + g.modifier.points + " revealed", g.fullyResearched));
                    break;
            }
        }

        // ------------------------------------------------------------------ showing
        /// <summary>
        /// Shows the reward reveal for the rewards collected since RewardsBegin, then the normal result screen with these words.
        /// Without anything to reveal (or with the reveal switched off) the result screen comes straight away, as before.
        /// </summary>
        void ShowResultAfterRewards(ArenaSoundPool outcome, string title, Color titleColor, string subtitle, string buttonLabel)
        {
            var rewards = _rewards;
            _rewards = null;   // a reveal is shown once
            var settings = RevealSettings;

            if (_rewardView != null) { Destroy(_rewardView.gameObject); _rewardView = null; }
            if (rewards == null || rewards.IsEmpty || settings == null || !settings.revealEnabled)
            {
                if (outcome != null) outcome.Play();   // the outcome cue, once per match
                _ui.ShowResult(title, titleColor, subtitle, buttonLabel);
                return;
            }

            rewards.outcome = outcome;   // the reveal plays it first, on its own sources
            _ui.HideAll();
            var go = new GameObject("RewardReveal");
            go.transform.SetParent(transform, false);
            _rewardView = go.AddComponent<RewardRevealView>();
            _rewardView.Play(rewards, settings, () =>
            {
                _rewardView = null;
                if (_state == GameState.Result) _ui.ShowResult(title, titleColor, subtitle, buttonLabel);
            }, () => _state == GameState.Result);
        }
    }
}
