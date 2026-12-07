# ARena: Hero Legends — Custom FX audition pack

57 individual OGG clips, 44.1 kHz stereo. The existing reward smash is included unchanged.
Two additional OGG audition sequences are in 06_Audition_Only. Do not use the full sequences as runtime assets.
All other clips are mixes of the user-supplied audio packs. This is a first-pass audition set, not a final loudness master.

## Suggested first-pass assignments
- Victory: ARena_Victory_Quick for frequent fights; Victory_A/B for a musical alternative.
- Boss victory: ARena_Boss_Victory; Epic_Boss_Victory for the most significant fights.
- Defeat (hero survives): ARena_Defeat_Quick or Defeat_Survived_A/B.
- Permanent death: ARena_Hero_Death_Quick or Hero_Death_A/B. Do not play the survived-defeat cue as well.
- XP: XP_Intro, then either dynamic XP_Tick playback OR XP_Tally (fixed preview), then optional XP_Tally_End.
- Level-up: Level_Up_A/B; Additional_Level_Up for each further level if several levels are gained.
- Reward cards: play Reward_Smash at reveal, then start the reward-specific cue about 0.12 s later. Tune to animation timing.
- Gold: choose Gold_Coin_Drop_A/B at random, overlap with pitch and volume variation, then Gold_Bag_Finish. Fixed 50/200/500/1000 previews are for audition only.
- Gems: Gem_Collect once per actual Gem, spaced about 0.10–0.15 s apart. Gems_5_Preview is for audition only.
- Item quality: Low_Quality, Normal, Magical_A/B, Legendary_A/B. Use only if that grade exists in the current implementation.
- Codex: Lore_Fragment, Stat_Fragment, New_Entry. Reward_Other is a neutral fallback.
- Boss entrance: Boss_Intro_Normal, Hard, Epic (or Epic_Alt).
- Book: random page turn (3), opening (2), closing (3); avoid immediate repeats per category.
- Memento Mori: Inscription when recording a permanent death, separate from the death cue.
- Shop: Shop_Purchase, Shop_Chest_Open, Hero_Recruit, Hero_Resurrection; Hero_Ascension and Talent_Unlock are optional future hooks.

## Unity implementation notes
Use existing SFX and music settings. Musical stingers are short one-shot cues; route to the appropriate mixer group. Use a dedicated controllable source/pool for the current results sequence, so skipping can stop its active clips and cancel any scheduled playback without affecting unrelated combat, music or book sounds. A tap completes the current animation; a later tap advances to the next reward. Reward calculation and granting remain independent.
Do not start a new musical stinger over a previous one: fade/stop the old cue before the next, or use the quick alternatives. For the book, use the existing animation events and spatial audio if appropriate.
Import settings: disable Loop; use Decompress On Load for short frequently played cues if appropriate for the platform; use Force To Mono only if needed for spatial book effects. Set volume in context; these mixes have different peak levels by design.
For dynamic Gold, 2/5/9/15 overlapping jingles are starting points for 50/200/500/1000 rewards, not literal coin counts. Keep simultaneous sources bounded; random pitch around 0.9–1.1 and variation in gain. Finish the bag sound when the visual counter reaches its final value.
The 5-Gem preview demonstrates ascending pitches; the runtime cue can be pitch-varied slightly for each Gem.
Do not import 06_Audition_Only or fixed reward previews into the runtime build unless explicitly needed.

## Source and verification
All six supplied ZIPs were reopened. Source file names, offsets, gain, pitch/tempo and processing are recorded in manifest.json; inventory.csv gives a compact list. The original source packs are not redistributed in full.
All 57 clips were decoded and checked for finite samples, stereo/44.1 kHz format and decoded sample peaks below 0 dBFS. These are signal checks, not listening tests. The designer could not audition the clips by ear; listen and choose before shipping.
No license/readme files were found in the six supplied archives. Verify the original asset licenses permit modification and game distribution before publishing. The pack is for the user's own project audition, not for redistribution as a standalone sound library.
