# ARena: Hero Legends --- Audio assignments

**Reference for Claude \| Mixed folder**

This document maps every OGG file in the custom ARena FX pack to its intended gameplay event. It supersedes the older assignment suggestions in the pack's README.md where they conflict. Filenames include the exact extension; locate them under `Mixed` even if the original numbered subfolders have been removed.

**Designer decisions:** Do not use Victory_Quick or Defeat_Quick. Keep Hero_Death_Quick available. Use Item_Legendary_B, not Item_Legendary_A. Other variants are proposed assignments, not final listening approvals.

## ModernDayFX --- book audio

More page-flip sounds have been added to `ModernDayFX`. Inspect the current folder and update the existing book audio references. Keep separate collections for page flips, book opening and book closing. Randomly choose one clip per actual action, avoiding immediate repeats within each collection when possible.

The Mixed book sounds listed below are optional alternatives. They can be added to the relevant collections if desired, but do not play both a ModernDayFX sound and a Mixed sound for the same action. Avoid duplicate clips or duplicate event subscriptions. Synchronise playback with the existing book animation; do not play sounds merely because page contents refresh.

The newly added ModernDayFX files were not supplied with this revision, so their exact filenames must be checked in the Unity project.

## Sound-to-event reference

### 01 --- Combat outcomes

  -----------------------------------------------------------------------------------------------------------------------
  Sound file                          Gameplay event / usage
  ----------------------------------- -----------------------------------------------------------------------------------
  `ARena_Boss_Victory.ogg`            Win against a Normal or Hard boss.

  `ARena_Defeat_Quick.ogg`            **DO NOT USE.** Rejected by the designer.

  `ARena_Defeat_Survived_A.ogg`       Lose a match, but the hero survives. Random variant A.

  `ARena_Defeat_Survived_B.ogg`       Lose a match, but the hero survives. Random variant B.

  `ARena_Epic_Boss_Victory.ogg`       Win against an Epic boss.

  `ARena_Hero_Death_A.ogg`            Hero permanently dies. Dramatic variant A.

  `ARena_Hero_Death_B.ogg`            Hero permanently dies. Dramatic variant B.

  `ARena_Hero_Death_Quick.ogg`        Hero permanently dies. Shorter variant; keep available (designer liked this one).

  `ARena_Victory_A.ogg`               Win a regular non-boss match. Random variant A.

  `ARena_Victory_B.ogg`               Win a regular non-boss match. Random variant B.

  `ARena_Victory_Quick.ogg`           **DO NOT USE.** Rejected by the designer.
  -----------------------------------------------------------------------------------------------------------------------

### 02 --- Experience and progression

  -----------------------------------------------------------------------------------------------------------------------------------------------------
  Sound file                          Gameplay event / usage
  ----------------------------------- -----------------------------------------------------------------------------------------------------------------
  `ARena_Additional_Level_Up.ogg`     Each additional level gained after the first level-up in the same XP sequence.

  `ARena_Level_Up_A.ogg`              First level-up in an XP sequence. Alternative to B.

  `ARena_Level_Up_B.ogg`              First level-up in an XP sequence. Suggested default.

  `ARena_Talent_Unlock.ogg`           Successfully unlock a talent or skill; not merely select or inspect it.

  `ARena_XP_Intro.ogg`                XP results panel appears, immediately before the XP tally starts.

  `ARena_XP_Tally.ogg`                Fixed-duration alternative to dynamic XP ticks. Use only if choosing the fixed tally; never layer with XP_Tick.

  `ARena_XP_Tally_End.ogg`            XP tally naturally reaches its final value. Optional completion accent.

  `ARena_XP_Tick.ogg`                 Repeated while XP counter/bar increases; synchronise with the tally animation.
  -----------------------------------------------------------------------------------------------------------------------------------------------------

### 03 --- Reward reveals

  ---------------------------------------------------------------------------------------------------------------------------------------------------
  Sound file                          Gameplay event / usage
  ----------------------------------- ---------------------------------------------------------------------------------------------------------------
  `ARena_Codex_Lore_Fragment.ogg`     Reveal a lore fragment reward.

  `ARena_Codex_New_Entry.ogg`         Reveal a newly discovered archetype in the Codex.

  `ARena_Codex_Stat_Fragment.ogg`     Reveal a stat/knowledge fragment reward.

  `ARena_Gem_Collect.ogg`             Play once for each Gem earned, timed to its appearance.

  `ARena_Gems_5_Preview.ogg`          **AUDITION ONLY.** Example of five Gem sounds; do not use at runtime.

  `ARena_Gold_1000_Preview.ogg`       **AUDITION ONLY.** Example of a 1,000 Gold shower.

  `ARena_Gold_200_Preview.ogg`        **AUDITION ONLY.** Example of a 200 Gold shower.

  `ARena_Gold_500_Preview.ogg`        **AUDITION ONLY.** Example of a 500 Gold shower.

  `ARena_Gold_50_Preview.ogg`         **AUDITION ONLY.** Example of a 50 Gold shower.

  `ARena_Gold_Bag_Finish.ogg`         Last coins land, bag settles and Gold counter reaches its final value.

  `ARena_Gold_Coin_Drop_A.ogg`        Repeated, overlapping coin jingles during the Gold reward animation. Variant A.

  `ARena_Gold_Coin_Drop_B.ogg`        Repeated, overlapping coin jingles during the Gold reward animation. Variant B.

  `ARena_Item_Legendary_A.ogg`        **DO NOT ASSIGN.** Keep as an unused alternative; designer prefers B.

  `ARena_Item_Legendary_B.ogg`        Reveal a Legendary item reward. Designer's selected version.

  `ARena_Item_Low_Quality.ogg`        Reveal a Low Quality item reward.

  `ARena_Item_Magical_A.ogg`          Reveal a Magical item reward. Candidate variant A.

  `ARena_Item_Magical_B.ogg`          Reveal a Magical item reward. Candidate variant B.

  `ARena_Item_Normal.ogg`             Reveal a Normal item reward.

  `ARena_Reward_Other.ogg`            Reveal a reward with no dedicated sound; fallback only.

  `ARena_Reward_Smash.ogg`            Play once at the instant each new reward card slams onto the screen. Separate from its reward-specific sound.
  ---------------------------------------------------------------------------------------------------------------------------------------------------

### 04 --- Boss introductions

  --------------------------------------------------------------------------------------------------
  Sound file                          Gameplay event / usage
  ----------------------------------- --------------------------------------------------------------
  `ARena_Boss_Intro_Epic.ogg`         Epic boss is revealed/introduced. Variant A.

  `ARena_Boss_Intro_Epic_Alt.ogg`     Epic boss is revealed/introduced. Alternative vocal version.

  `ARena_Boss_Intro_Hard.ogg`         Hard boss is revealed/introduced.

  `ARena_Boss_Intro_Normal.ogg`       Normal boss is revealed/introduced.
  --------------------------------------------------------------------------------------------------

### 05 --- Book and shop

  -------------------------------------------------------------------------------------------------------------------------------------------------------------
  Sound file                             Gameplay event / usage
  -------------------------------------- ----------------------------------------------------------------------------------------------------------------------
  `ARena_Book_Close_01.ogg`              Book physically closes. Optional Mixed variant 1.

  `ARena_Book_Close_02.ogg`              Book physically closes. Optional Mixed variant 2.

  `ARena_Book_Close_03.ogg`              Book physically closes. Optional Mixed variant 3.

  `ARena_Book_Open_01.ogg`               Book physically opens. Optional Mixed variant 1.

  `ARena_Book_Open_02.ogg`               Book physically opens. Optional Mixed variant 2.

  `ARena_Book_Page_Turn_01.ogg`          Physical page turn in either direction. Optional Mixed variant 1.

  `ARena_Book_Page_Turn_02.ogg`          Physical page turn in either direction. Optional Mixed variant 2.

  `ARena_Book_Page_Turn_03.ogg`          Physical page turn in either direction. Optional Mixed variant 3.

  `ARena_Hero_Ascension.ogg`             Successful hero quality upgrade/ascension using Gems, when implemented. Not on purchase of an upgrade item.

  `ARena_Hero_Recruit.ogg`               Successfully recruit a new hero into the roster.

  `ARena_Hero_Resurrection.ogg`          Successfully resurrect a fallen hero. Play on the actual resurrection, not when purchasing the scroll.

  `ARena_Memento_Mori_Inscription.ogg`   A new permanent death is recorded in the Hall of the Fallen. Once per death, not every time the graveyard is opened.

  `ARena_Shop_Chest_Open.ogg`            Murray's merchandise chest physically opens in the AR shop, if implemented.

  `ARena_Shop_Purchase.ogg`              Successful purchase in either the 2D or AR shop. Not on a failed purchase.
  -------------------------------------------------------------------------------------------------------------------------------------------------------------

### 06 --- Audition only

  ------------------------------------------------------------------------------------------------------------------------------------------
  Sound file                          Gameplay event / usage
  ----------------------------------- ------------------------------------------------------------------------------------------------------
  `ARena_Epic_Boss_Reward_Demo.ogg`   **AUDITION ONLY.** Full example of an Epic boss reward sequence; never play as a single runtime cue.

  `ARena_Outcome_Comparison.ogg`      **AUDITION ONLY.** Comparison of combat outcome variants; never assign to a gameplay event.
  ------------------------------------------------------------------------------------------------------------------------------------------

## Playback and integration rules

### Match outcomes

Play one outcome cue per resolved match. For a regular victory, select Victory_A or Victory_B. Boss victory replaces the regular victory cue; Epic uses its dedicated cue. For a loss, choose the survived-defeat pool only if the hero survives. If the hero permanently dies, use the death pool instead; do not play both defeat and death. The inscription cue may follow separately when the death is recorded. Do not trigger permanent death audio merely because a combatant reaches zero HP before the survival result is known.

### XP and reward sequence

1.  Play the match outcome cue.
2.  Show the XP panel and play XP_Intro. Animate XP gain with repeated XP_Tick sounds (or use XP_Tally instead). Play the level-up cue at the first level gained, and Additional_Level_Up for each further level in the same sequence. Optionally play XP_Tally_End when the tally finishes.
3.  For each actual reward, play Reward_Smash when its card appears. Start the reward-specific sound and animation immediately afterward (around 0.1 seconds is a suggested starting offset).
4.  Wait for the player to tap to advance. A tap during an active animation must complete the current animation, show its final result, stop its associated audio and cancel queued sounds. That tap must not also reveal the next reward. A subsequent tap advances. After the last reward, continue through the existing results flow.

Reward calculations and granting must remain separate from presentation. Skipping or rapid tapping must never lose or duplicate XP, Gold, Gems or items.

### Dynamic Gold and Gem sounds

For Gold, randomly select Coin_Drop_A/B repeatedly, overlapping the jingles with small pitch and volume variation. Increase the intensity with the Gold amount, rather than playing a sound for every individual coin. Example starting counts: 2 jingles for 50 Gold, 5 for 200, 9 for 500, and 15 for 1,000. Cap simultaneous voices. Synchronise the coin shower and Gold counter; play Gold_Bag_Finish when the animation naturally ends. Do not play the fixed Gold previews in-game.

For Gems, play Gem_Collect once per actual Gem, spaced roughly 0.10--0.15 seconds apart, with a slight ascending pitch if desired. The planned boss reward ranges are random inclusive integers: Normal 1--3, Hard 2--4, Epic 3--5. Audio must reflect the actual granted amount, not the difficulty or a fixed preview. Do not change the existing reward calculation as part of this audio task.

### General audio integration

-   Reuse the existing audio manager, mixer groups, audio settings, book controller and animation events. Do not rewrite working gameplay systems.
-   Where variants are available and approved for use, select one at random and avoid immediate repetition. The Magical item and Epic boss intro variants remain candidates pending listening preference.
-   Keep musical stingers from overlapping one another excessively. Stop or fade the previous stinger before starting another. Use a controllable audio source/pool for the post-match sequence so skipping stops only that sequence, not background music or unrelated audio.
-   Keep reward smash separate from the reward-specific cue. Do not replay the smash for individual coins or Gems.
-   Use actual animation timing, not a mandatory wait for the full audio clip. Matches are very short, so keep the sequence responsive.
-   Expose clip references, volumes, timing and variant pools through the existing configuration or Inspector where appropriate. Missing clips should not block gameplay.
-   Do not implement missing gameplay features just to use an audio clip. Leave their references unassigned until the corresponding feature exists.
-   Exclude audition-only files and rejected variants from runtime playback.

## Verification and scope

The reference was checked against the actual custom FX ZIP: 57 clips in the five main categories, plus two audition sequence files (59 OGG files total). All are individually listed above. The original source libraries are not included in this mapping. The current Unity project, its audio hooks and the newly added ModernDayFX files have not been inspected for this revision. The designer's stated sound preferences override the earlier README; other playback details are implementation recommendations to be tested in-game.
