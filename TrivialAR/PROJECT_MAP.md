# PROJECT_MAP.md: TrivialAR / Kaiju AR fighter

Reference map of the whole Unity project, written 4 Dec 2026 from a full read of the folder (scripts, assets, .meta files, FBX clip tables, scenes, logs, git).
**Before saying something does not exist (an animation, model, prop, sound, script or menu), search this file and then the folder itself.** Search tips: clip names (e.g. `Fishing_`), prop names (e.g. `book_`), `GAP:` for known gaps, `BROKEN:` for things that look wrong.

Contents
1. Overview and folder layout
2. Known gaps and broken items
3. Game loop, modes and save data
4. Animation: rigs, every clip, controllers, which clips the code uses
5. Characters, catalog and archetypes (with skills)
6. Weapons, shields and the Armoury
7. Props and KayKit packs (summary; full list in Appendix B)
8. UI art, icons, audio, EndlessBook, branding
9. AR / XR setup, scenes and prefabs
10. Editor tools (Tools > Kaiju)
11. Git history
Appendix A: every clip per rig file
Appendix B: every prop model per folder
Appendix C: every script (namespace, types, menus, doc comment)

---

## 1. Overview and folder layout

- Git root: `ARMobile\` (remote github.com/Caedamon/ARMobile, branches `master`, `endlessbook`). Unity project: `ARMobile\TrivialAR\`.
- Unity 6000.3.28f1, URP 17.3.0, AR Foundation + ARCore 6.3.5, OpenXR 1.16.1 (installed, not assigned to Android), Input System 1.20.1, ugui 2.0 (TMP inside), XR sim environments from `ContentPackages/com.unity.xr-content.xr-sim-environments-2.0.1.tgz`.
- `TrivialAR/CLAUDE.md` (short) and `TrivialAR/Docs/`: 00-INDEX.md, ar-height.md, death-history.md, murray-and-shop-icons.md, shop-catalogue.md, shop-status.md, skill-icon-map.md, Game Design Report PDF (2026-11-15).
- Assets top level: Animations, Art, Audio, Data, EndlessBook, FrostLake Games, InputSystem_Actions.inputactions, Materials, Prefabs, Readme.asset, Resources, Scenes, Scripts, Settings, TextMesh Pro, TutorialInfo, UnityXRContent, XR.

| Folder | What is in it |
|---|---|
| Assets/Animations/Animations/Rig_Large, Rig_Medium | KayKit animation rig FBX files (see section 4) |
| Assets/Animations (controllers) | Animator/BaseMelee.controller (live), Combat/Combat_Base + 9 KayKit_* override controllers (legacy), Knight_Animator.controller (old) |
| Assets/Art/Characters | Humans, Monsters, Robots, Undead FBX + ExtraTextures + New-Additions |
| Assets/Art/Stuff | KayKit props: root props, Dungeon, Fix (medieval hex), Graveyard, Items, Stuff, ExtraTextures |
| Assets/Art/Stuff 2 | Character-specific weapons and shields |
| Assets/Art/Weapons/1 | KayKit weapons pack (folder `2` is empty) |
| Assets/Art/Icons | 20 RPG skill icon sets |
| Assets/Art/UI | Citadel RPG GUI (750 png) + Interface/Options, Interface/Stats |
| Assets/Art/Portals Pack | portal meshes, 43 materials, 2k textures |
| Assets/Art/Shop | MurrayPortrait.png |
| Assets/Audio | Music, BookSounds, BrianPost voice, Combat SFX |
| Assets/Data | ScriptableObject data: AnimationPack, ArchetypeLibrary, Archetypes, Armoury, CombatSounds, CombatTuning, ExpansionCharacters, FighterCatalog, Movesets, Shop items, Skills, old Weapons loadouts |
| Assets/Resources | MerchantDialogue, ShopConfig, ShopSkin, WeaponQualityConfig (+ stray murray-and-shop-icons.md) |
| Assets/Prefabs | AR, ArShop, Book, Buyable Characters, Enemy, Game, Origins, Player, Quality, Weapons |
| Assets/Scripts | 197 .cs files (Appendix C) + Scripts/Art (shop icons, ShopModelTextures) + Scripts/EndlessBook |
| Assets/Scenes | Battler.unity (main), StudioIntro.unity (logo video) |
| Assets/XR | Loaders, Resources, Settings, XRGeneralSettingsPerBuildTarget |
| Assets/Settings | Mobile_Renderer/RPAsset, PC_Renderer/RPAsset, volume profiles, URP global settings |

## 2. Known gaps and broken items

- BROKEN: **ArHeight1 is not installed.** `Logs/pre-revert-backup/` holds ARStagePlacer, ArStageSettings, DeviceDebugOverlay and ShopUI.Settings `.cs.txt` copies; current Scripts/AR has no ArStageSettings, HeightTrim or `[AR]` logging. Any note saying it is installed is wrong.
- BROKEN: compile state is unknown. Last batch compile (`Logs/batch-compile.log`, 2–3 Dec) passed with one warning (WeaponInfoPageView.attacksFormat CS0414). Scripts changed after that have not been compiled outside the editor.
- BROKEN: `BookPrefabBuilder` looks for sounds in `Assets/EndlessBook/Book/Sounds/`, which does not exist. Real sounds: `Assets/Audio/Effects/BookSounds/` (BookClose, BookOpen, PagesFlipping, PageTurn). Only causes a warning.
- BROKEN: `ShopArSetup` looks for a model called `journal_open`, which is not in the project.
- GAP: AR shop shows every item, tomes included, with one `scrollModel` (map_rolled) in `ArShopStage`. Book models that DO exist: Dungeon/Props `book_brown`, `book_grey`, `book_tan`; Art/Stuff `paladin_book`; Weapons/Magic/Offhand `Spellbook`, `Spellbook_open`; New-Additions `Cleric_Tome`, `Lorekeeper_Tome`; Dungeon/Furniture `shelf_small_books`.
- GAP: New-Additions characters (4GTN, 4GTN_Forgotten, OrcBrute, Cleric, Lorekeeper, Monstrosity) are imported as **Generic** rigs (animationType 2, no avatar). They will not play the humanoid KayKit clips until switched to Humanoid. Their prefabs in Prefabs/Buyable Characters have no Animator controller. ExpansionCharacters.asset lists them all with available 0, price 0. No .mat files in New-Additions (textures are png beside the FBX; ArShop materials exist for cleric, lorekeeper, orcbrute_A).
- GAP: Ranged is not used. Bows, arrows, crossbows, Minigun, Shuriken and Throwable have prefabs but no Armoury entry; all `Ranged_*` clips are unused.
- GAP: `Art/Weapons/1/sword_A.fbx` has no prefab and no Armoury entry.
- GAP: no shop, coin, UI click or Murray voice sounds exist.
- GAP: ExtraTextures include skins for characters whose models are not in the project (avianswordsman, farmer, hiker, hoarder, magical_girl, marksman, plantcreatures, protagonist, spaceranger, superhero, survivalist, toy_soldier).
- Models with Origins prefabs but no fighter use: Druid, Engineer, Knight, Mage, Paladin, Rogue, Witch, Werewolf_Man, CombatMech, Robot_Two, Skeleton_Mage.
- Junk / bloat: 26 duplicate `barbarian_texture 1..26.mat` in Art/Characters/ExtraTextures/Materials; Art/Stuff/ExtraTextures/Materials has " 1" duplicates; `GameTest_loop.wav` duplicates the .ogg; two 76 MB EndlessBook .unitypackage files inside Assets/EndlessBook; duplicate skeleton_texture_A.mat under Undead/assets; legacy Combat_Base + override controllers and Knight_Animator.controller unused by code; Archer icon set has garbled file names; `murray-and-shop-icons.md` sits inside Resources (gets built into the player).
- Note: BaseMelee's Walk state uses **Rig_Large** `Walking_A`, not the Medium one.
- Note: all uncommitted work since 3 Dec (roster camp, talent ranks, expansion characters, revive) exists only on disk; last commit is "AR Fuckery Gone Wrong." (2026-12-03).

## 3. Game loop, modes and save data

- `GameState { Title, Placing, Roster, Hub, Fight, Result, Book, Schedule }` (Game namespace; GameFlow drives it).
- `FightMode { DeathMatch, Duel, Boss, Group, GroupDeathMatch, LastHero }`.
- Flow: StudioIntro scene (FrostLake logo video) → Battler scene → Title → Placing (one AR anchor via ARStagePlacer; stages swap at that spot) → Roster (RosterStage / roster camp) → Hub → Fight → Result (TombstoneStage for deaths) ; Book = EndlessBook UI (index, fighter, grave, weapon pages, codex); Schedule = fight schedule.
- Roster camp activities (RosterCampSetup): Chopping food, Chopping wood, Fishing, Picking a lock, Resting by the fire, Sleeping, Training dummy.
- Save files (persistentDataPath):
  - `save.json` (SaveData, version 2, RosterMax 4): hasFighter, fighter, totalWins, fallen, run, runsWon, reserve.
  - `shop.json` (ShopState) and `codex.json` (CodexStore).
- PlayerPrefs keys: `kaiju.shopLook`, `kaiju.musicVolume`, `kaiju.effectsVolume`, `kaiju.merchant.visits`, `kaiju.arshop.flipFacing`.
- Shop: Murray (`Data/Archetypes/Murray.asset`: "Murray, the Magnificent", classLabel "Merchant of Questionable Morality", portrait model Skeleton_Minion). Items: Scroll of Empowerment, Regeneration, Resurrection, Shielding; Tome of Education, Ego, Enlightenment, Insight, Might. Config in Resources (ShopConfig, ShopSkin, MerchantDialogue). Two looks: AR stall (ArShopStall prefab) and 2D menu.

## 4. Animation

All KayKit rig FBX files in `Assets/Animations/Animations/` are **Humanoid** (animationType 3). `Rig_*_CombatMelee` creates the avatar, the others copy it. Old KayKit character FBX files (Humans/Monsters/Robots/Undead) are Humanoid with their own avatar and importAnimation 0, so every clip below retargets onto them. Clip names were read out of the FBX files (the .meta files do not list them). Full list per file: Appendix A.

**Quick index by activity** (Medium rig unless stated):
- Fishing: Fishing_Cast, Fishing_Idle, Fishing_Reeling, Fishing_Bite, Fishing_Tug, Fishing_Struggling, Fishing_Catch (Rig_Medium_Tools). Prop: `Art/Stuff/fishing_rod`.
- Tools / work: Chop, Chopping, Dig, Digging, Hammer, Hammering, Pickaxe, Pickaxing, Saw, Sawing, Lockpick, Lockpicking, Work_A/B/C, Working_A/B/C, Holding_A/B/C (Rig_Medium_Tools).
- Rest / social: Sit_Chair_Down/Idle/StandUp, Sit_Floor_Down/Idle/StandUp, Lie_Down, Lie_Idle, Lie_StandUp, Cheering, Waving, Push_Ups, Sit_Ups (Rig_Medium_Simulation); Flexing (Rig_Large_Simulation).
- Melee: see Rig_Medium_CombatMelee (22) and Rig_Large_CombatMelee (16).
- Ranged / magic: Ranged_1H_*, Ranged_2H_*, Ranged_Bow_*, Ranged_Magic_Raise/Shoot/Spellcasting/Spellcasting_Long/Summon (Rig_Medium_CombatRanged).
- Hit / death / idle / spawn: Rig_Medium_General (Death_A/B, Hit_A/B, Idle_A/B, Interact, PickUp, Spawn_Air, Spawn_Ground, Throw, Use_Item); Rig_Large_General (Death_A, Hit_A, Idle_A/B).
- Movement: Rig_Medium_MovementBasic (Jump_*, Running_A/B, Walking_A/B/C); Rig_Medium_MovementAdvanced (Crawling, Crouching, Dodge_*, Running_Holding*, Running_Strafe_*, Sneaking, Walking_Backwards); Rig_Large_MovementBasic/Advanced.
- Undead specials: Skeletons_Awaken_*, Skeletons_Death(_Pose/_Resurrect), Skeletons_Idle, Skeletons_Inactive_*, Skeletons_Spawn_Ground, Skeletons_Taunt(_Longer), Skeletons_Walking (Rig_Medium_Special).
- Transform: EXPERIMENTAL_Medium_Transform, EXPERIMENTAL_Large_Transform.

**Rig file GUIDs (first 8 chars):** Large_CombatMelee aacba81d, Large_General f2872536, Large_MovementAdvanced e4f28ce0, Large_MovementBasic f92472c5, Large_Simulation 5c5a885a, Large_Special 2c49ee5f, Medium_CombatMelee 96e4fd5c, Medium_CombatRanged 50a43842, Medium_General d207b6c4, Medium_MovementAdvanced 228c0026, Medium_MovementBasic 81ab174f, Medium_Simulation 1a6cbf20, Medium_Special 66219e17, Medium_Tools 261ef755.

**Animator controllers**
- `Animator/BaseMelee.controller` (guid 27f03e38…): the one every fighter uses. States: Blocking, Pickup, Idle, Walk, Dodge, Spawn, Cheer, Hit, Attack_Light, Die, Attack_Heavy. Parameters: Speed, Attack, Heavy, Block, Hit, Die, Dodge, Pickup, Spawn, BlockStart, Cheer. Motions from Rig_Large CombatMelee/General/MovementAdvanced/MovementBasic and Rig_Medium Simulation/CombatMelee/General. Clips are swapped at runtime through override controllers built in code.
- `Combat/Combat_Base.controller` (guid 78bfcef8) + Overrides KayKit_{1H_Melee_Stab, 1H_Melee, 2H_Melee, Bow, DualWield, Magic, Ranged_1H, Ranged_2H, Unarmed}: legacy, not referenced by code.
- `Knight_Animator.controller` (guid 19b63739): old.
- EndlessBook: BookController.controller, PageController.controller.

**`Data/AnimationPack.asset` slots** (filled by Tools > Kaiju > Combat > Setup Animation Pack): idle/dodge/hit/death originals; idleUnarmed, idleTwoHand; hitClips + deathClips (Medium_General); yieldClip + cheerClip (Simulation); dodgeBack/Left/Right (Medium_MovementAdvanced); pickupClip, spawnClip, spawnAirClip (Medium_General); blockClip, blockHitClip (Medium_CombatMelee).

**Clips the code uses**
- Attacks (MovesetSetup, AttackSetup): picked by name prefix `Melee_1H_Attack*`, `Melee_2H_Attack*`, `Melee_Dualwield_Attack*`, `Melee_Unarmed_Attack*`; `Melee_Block_Attack` = shield bash. Movesets: DualWield, OneHand, OneHandShield, TwoHand, Unarmed.
- Roster camp (RosterCampSetup): Chopping/Chop, Working_A/Work_A, Melee_1H_Attack_Chop (training dummy), Sit_Floor_Idle/Sit_Chair_Idle, Lie_Idle/Lie_Down, Fishing_Idle/Fishing_Reeling/Fishing_Cast (with fishing_rod in hand), Lockpick/Lockpicking.

**Clips not used anywhere yet:** all Ranged_*; Jump_*; Skeletons_*; EXPERIMENTAL_*; Flexing, Push_Ups, Sit_Ups, Waving, Interact, Use_Item, Throw; Crawling, Crouching, Sneaking, Running_Strafe_*, Running_Holding*, Walking_B/C, Walking_Backwards; the *_StandUp clips; Dig(ging), Hammer(ing), Saw(ing), Pickaxe/Pickaxing, Holding_A/B/C, Work_B/C, Working_B/C; Fishing_Bite, Fishing_Catch, Fishing_Struggling, Fishing_Tug; most Rig_Large combat clips.

## 5. Characters, catalog and archetypes

**Character models (Assets/Art/Characters)**
- Humans: Barbarian, BlackKnight, Caveman, Druid, Engineer, Knight, Mage, Ninja, Paladin, Paladin_with_Helmet, Rogue, RogueHooded, Witch.
- Monsters: FrostGolem, OrcRaider, Tiefling, Vampire, Werewolf_Man, Werewolf_Wolf.
- Robots: Clanker, CombatMech, Robot_One, Robot_Two.
- Undead: Necromancer, Skeleton_Golem, Skeleton_Mage, Skeleton_Minion, Skeleton_Rogue, Skeleton_Warrior.
- New-Additions (Generic rigs, see section 2): 4GTN/{4GTN, 4GTN_Forgotten, 4GTN_Katana}; Brute/{OrcBrute, Orc_Axe(_Large), Orc_Banner(_Large)}; Cleric/{Cleric, Cleric_Font, Cleric_Mace, Cleric_Shield, Cleric_Tome}; LoreKeeper/{Lorekeeper, Lorekeeper_Staff, Lorekeeper_Tome}; Monstrosity/{Monstrosity, Monstrosity_BarndoorShield(_Large), Monstrosity_Pitchfork(_Large)}.
- Alternate skins (ExtraTextures): barbarian A/B/C, blackknight alt, caveman, clanker alt, combatmech alt, druid A–C, engineer A–C, frostgolem, knight A–C, mage A–C, ninja A–D, orc A/B, paladin A/B, robot alt, rogue A–C, skeleton A/B, tiefling b, vampire, werewolf A/B, witch A/B.

**FighterCatalog.asset**
- Playable (Player + Enemy prefabs): Barbarian, Ninja, OrcRaider, Paladin_with_Helmet, Robot_One, RogueHooded, Skeleton_Warrior, Tiefling, Vampire.
- Enemy only: Caveman, Necromancer, Skeleton_Minion, Skeleton_Rogue, Werewolf_Wolf, Fallen_Paladin.
- Enemy only, Large: BlackKnight, Clanker, FrostGolem, Skeleton_Golem.
- Expansion (ExpansionCharacters.asset, not live): 4GTN, 4GTN_Forgotten, Monstrosity, OrcBrute (Large); Cleric, Lorekeeper.

**Archetypes and skills** (`SkillSetup.cs` Archetypes; * = innate; 80 skill defs in Data/Skills/Defs; icons via Data/Skills/SkillIcons.asset and Docs/skill-icon-map.md)
| Archetype | Skills |
|---|---|
| OrcRaider | Orcish Constitution*, Warrior's Momentum*, Thick Skin, War Cry, Relentless Assault |
| Barbarian | Blood Rage*, Frenzy*, Unyielding, Brutal Strike, Battle Hunger |
| Ninja | Shadow Step*, Counterstrike*, First Blood, Elusive Presence, Fatal Precision |
| RogueHooded | Opportunist*, Backstab*, Dirty Fighting, Resourceful, Cheap Shot |
| Paladin_with_Helmet | Sacred Conviction*, Divine Protection*, Last Stand, Guardian's Oath, Purifying Strike |
| Robot_One | Mechanical Body*, Combat Analysis*, Emergency Repairs, Overclock, Reinforced Chassis |
| Skeleton_Warrior | Fleshless*, Reassemble*, Deathless Endurance, Tireless, Forgotten Technique |
| Tiefling (4) | Infernal Touch*, Hellish Retaliation*, Inner Flame, Soul Resonance |
| Vampire | Blood Thirst*, Blood Frenzy*, Sanguine Feast, Ancient Blood, Predatory Instinct |
| Werewolf_Wolf | Beast Regeneration*, Savage Claws*, Blood Scent, Feral Rage, Predator's Feast |
| Fallen_Paladin | Profaned Conviction*, Blackened Blade*, Corrupted Protection, Oathbreaker, Defiance of Death |
| Caveman | Primal Strength*, Wild Swing*, Survival Instinct, Primitive Fury, Natural Toughness |
| Necromancer | Withering Touch*, Soul Harvest*, Death Affinity, Undead Communion, Curse of Mortality |
| Skeleton_Minion | Fleshless*, Strength in Numbers*, Mindless Obedience, Lingering Death, Brittle Bones |
| Skeleton_Rogue | Fleshless*, Grave Ambush*, Silent Death, Unnatural Reflexes, Bone Counter |
| BlackKnight | Heavy Armour*, Crushing Blow*, Unstoppable, Martial Supremacy, Unbroken Resolve |
| Clanker | Mechanical Body*, Overheating*, Reinforced Plating, Hydraulic Strike, Emergency Protocol |
| FrostGolem | Chilling Presence*, Ice Armour*, Frozen Core, Freezing Strike, Shattering Body |
| Skeleton_Golem | Bone Fortress*, Harvest Remains*, Fleshless, Bone Reconstruction, Deathly Presence |

## 6. Weapons, shields and the Armoury

- `Data/Armoury` (66 WeaponDefinition assets + WeaponTexts.txt): 1H_Axe, 1H_Sword, 1H_Wand, 2H_Axe, 2H_Staff, 2H_Sword, axe_A–D, Badge_Shield, Barbarian_Round_Shield, BlackKnight_Shield(_Large), BlackKnight_Sword(_Large), Caveman_Axe, Caveman_Club, Caveman_Spear, CombatMech_Axe, dagger_A–C, Druid_Staff, fistweapon_A, fistweapon_B, fistweapon_C_right, halberd, hammer_A–D, Knife, Ninja_Katana, Orc_Axe, Orc_Club, Orc_WardrumStick, paladin_book, paladin_hammer, paladin_shield, Rectangle_Shield, Round_Shield, scythe, shield_A–D, spear_A, spear_B, Spellbook, Spike_Shield, staff_A–D, sword_B–G, Tiefling_Sword, Vampire_Sword, wand_A, wand_B, Woodcutters_Axe.
- Weapon prefabs (Prefabs/Weapons): Magic/1H {1H_Wand, wand_A, wand_B}, 2H {2H_Staff, Druid_Staff, staff_A–D}, Offhand {paladin_book, Spellbook, Spellbook_open}; Mele/1H {1H_Axe, 1H_Sword, axe_A/C/D, BlackKnight_Sword, Caveman_Axe, dagger_A–C, Knife, Ninja_Katana, Orc_Axe, Orc_Club, Orc_WardrumStick, paladin_hammer, sword_B/D/F, Tiefling_Sword, Vampire_Sword, Woodcutters_Axe}, 2H {2H_Axe, 2H_Sword, axe_B, BlackKnight_Sword_Large, Caveman_Club, Caveman_Spear, CombatMech_Axe, halberd, hammer_A–D, scythe, spear_A/B, sword_C/E/G}, Fist {fistweapon_A(_stacked), B(_stacked), C_left, C_right, C_stacked}, Offhand {1H_Axe_Offhand, 1H_Sword_Offhand, Knife_Offhand}; Range {arrow_A–C, 1H_Crossbow, 2H_Crossbow, bow_A/B/C(_withString), CombatMech_Minigun}; Throwing {Ninja_Shuriken, Throwable}; Shields {Badge_Shield, Barbarian_Round_Shield, BlackKnight_Shield(_Large), paladin_shield, Rectangle_Shield, Round_Shield, shield_A–D, Spike_Shield}.
- Old loadouts (`Data/Weapons`): Axe & Barbarian Shield, Axe, Black Knight Sword & Shield, Club & Spike Shield, Dual Knives, Greataxe, Greatsword, Hammer & Paladin Shield, Knight's Sword & Tower Shield, Spear, Sword & Round Shield, Sword, Vampire Sword & Badge Shield, Warhammer, LoadoutPool.asset.
- Quality: WeaponQualityConfig (Resources), Prefabs/Quality {Aura_Legendary, Aura_Magical, QualityGlow.mat, SoftDot.png}.
- Hand placement groups live on the player prefabs (Player/Barbarian.prefab is 358 KB because of them).

## 7. Props and KayKit packs

Summary (full model list per folder in Appendix B):
- `Art/Stuff/` root: Basket, Basket_Mushrooms, Broom, Campfire_Base, Campfire_Logs, Cauldron, fishing_rod, Gem_Large/Medium/Small, Gems_Chest_Empty, log_A, log_B, log_split, log_stacks, map_empty, map_rolled, Mortar, Mushroom, Orc_Backpack, Orc_DrinkingHorn, Orc_Wardrum, paladin_book, paladin_statue, Pestle, Potionstation(_decorated), Robot_ChargingStation, Table_Small, Tiefling_SwordsBackpack, Trainingdummy_Base, Vampire_Goblet, Vampire_Throne.
- `Dungeon/` (dungeon_texture.png): structure 37, Banners 42, Furniture 88, Props 44 (books, coins, keys, torches, pickaxe, bottles, plates…), Traps 7, Walls 38, floor 27.
- `Fix/` (hexagons_medieval.png): 35 medieval hex props. `Graveyard/` (halloweenbits_texture.png): 102. `Stuff/Items`: potions, mugs, arrows, quiver. `Stuff/Stuff`: 25.
- `Art/Stuff/ExtraTextures`: 85 png incl. resource_bits, tools_bits (+ _blueprint/_map/_map_empty); Materials 56 (with " 1" duplicates).
- Materials/: ArShop {cleric, lorekeeper, orcbrute_A, resource_bits, survivalist, tools_bits}, Book/WeaponFlat, Game {StageFloor, TombstoneBase, TombstoneStone}. Data/StageMaterial.mat.
- `Art/Portals Pack`: Flower_Bellflower, Glare, Glare_Rising, Grass, Mist, Portal_Circle, Portal_Door, Portal_Door_Archway, Portal_Futuristic-Black/White, Portal_Pillar, Portal_Pool, Portal_StonePlatform, Rune.

## 8. UI art, icons, audio, EndlessBook, branding

- Icons (`Art/Icons`, about 50 png each): 0 Class/{Swordsman, Archer (garbled names), Bard, Berserker, Crossbowman, Monk, Paladin, Pirate, Spearman}; 0 Magic/{Blood mage, Buff, Cryomancer, DeBuff, Druid, Earth magician, illusionist, Lightning mage, Prist, Pyromancer, Summoner (27)}.
- UI: Citadel RPG GUI (Ability Book, Character Sheet, Crafting, Inventory, Loot, Merchant, Quest Log, Main Menu, frames, cursors, minimap, tooltips…), Interface/Options, Interface/Stats. Shop icons in Scripts/Art. Murray portrait Art/Shop/MurrayPortrait.png.
- Audio: Music/GameTest_loop (.ogg + duplicate .wav); Effects/BookSounds {BookClose, BookOpen, PagesFlipping, PageTurn}; Effects/BrianPost Action Sounds {Player_Attack_Grunt_01–03, Player_Breathing_Heavy, Player_Hit_Death_01–03, Player_Hit_Grunt_01–03, Player_Jump_1, Player_Land_01}; Effects/Combat {Blacksmithing 1-1, Draw Weapon Metal 1-1, Hit Generic 2-1, Hit Generic 5-1, Punch 2-1, Shield Metal Impact 1-3, Shield Wood Impact 2-1, Stab 4-1, Whoosh 1-1, Whoosh 4-1}. Voices picked per fighter from Fighter Gender Tag (CombatSounds.asset).
- EndlessBook (Assets/EndlessBook): Controllers, Materials, Models {BookAnimated, BookStandin*, Page}, Prefabs/Book.prefab, Resources {BookStandinOpenMiddle_High/Low/Medium, Page}. Scripts in Scripts/EndlessBook (EndlessBook, Page, PageData, BookAnimationCompleted, PageAnimationCompleted, Unpack). Game page prefabs: Prefabs/Book {BlankPage, BookStage, FighterPage, GravePage, IndexPage, TextPage, WeaponInfoPage, WeaponPicturePage}.
- FrostLake Games: app icons (adaptive + legacy + Play Store 512 icon and 1024×500 feature graphic), Video/Logo.mp4 (StudioIntro).

## 9. AR / XR setup, scenes and prefabs

- XR loaders: **Android = ARCoreLoader** (guid 96fd8914…), **Standalone = SimulationLoader** (84595ae6…). OpenXRLoader (20cc6192…) exists but is not assigned to any platform. `OpenXR Package Settings.asset` was modified 4 Dec.
- Battler.unity XR Origin: RequestedTrackingOriginMode 1 (Device), CameraYOffset 0. Objects: XR Origin, Camera Offset, Main Camera, AR Session, Global Volume, EventSystem, Directional Light, Canvas, BattleManager, enemy and HUD objects.
- AR placement: `AR/ARStagePlacer.cs` (one anchor, stages swapped at that spot; replaces ARPlaceArena). Prefabs/AR {AR Default Plane, GameController, KaijuArenaAR, Prefab_Parent}. Docs/ar-height.md covers the height work.
- Other prefabs: ArShop/ArShopStall; Game {GameUI (607 KB), RosterStage, TombstoneStage}; Origins (one per model); Player and Enemy fighters (section 5).
- Build: Tools > Kaiju > Build > Android (OpenGLES3 only, or Vulkan then GLES3). App bundle has been uploaded to Google Play (commits 24–27 Nov).

## 10. Editor tools (Tools > Kaiju)

- Build: Android OpenGLES3 only / Vulkan then GLES3
- Combat: Setup Animation Pack, Add Missing Attack Animations, Balance Simulator, Create Combat Tuning, Create Starter Movesets
- Book: Rebuild Armoury, Export/Import Weapon Texts, Set Up Index Stats and Armoury, Set Up Book Flip Sound, Reset Book Texts, Set Up Codex, Set Up Hero Pages
- Arrival: Set Up Arrival
- Audio: Set Up Audio
- Game: Create Book Prefabs (+ overwrite), Repair GameController Prefab, Setup Game Flow, Create Game Prefabs (+ overwrite), Set Up Roster Camp, Create Stage Material, Add Stat Info Popup
- Duel: Set Up Duel
- Fighters: Register Expansion Characters, Setup Fighter Generation, Set Up / Check Gender Tags
- Weapons: Create Random Loadouts, Rebuild Weapon Quality Effects, Set Up Weapon Quality, Create Shield Loadouts, Setup Weapon Scramble
- Shop: Set Up Murray, Remake Murray Portrait, Set Up AR Shop, AR Shop/{Fix Missing Model Materials, Turn Props Around, Use The Box Stall, Look: AR Stall, Look: 2D Menu}, Set Up Item Texts, Set Up Shop, Testing/{Give 10,000 Gold, Give One Of Every Scroll, Reset Shop Save}, Set Up Tomes
- Schedule: Set Up Fight Schedule
- Skills: Fill/Rebuild Skill Icon Library, Create Skills, Reset Skill Values To Defaults
- Older menus outside Kaiju: Tools/Animator/Validate…, Assets/Create/Weaponary…, GameObject/Weaponary…

## 11. Git history (ARMobile repo, 2025-11-04 → 2026-12-03)

- 2025-11-10 Unity 6 rebuild.
- 2026-11-13 rigs and animations; 11-14 T-pose fix with per-character avatars.
- 11-20 / 11-24 EndlessBook; 11-24 to 11-27 AAB on Google Play; 11-25 Duel working.
- 11-29 skills and icons; 11-30 shop started; 12-01 AR assets and Murray shop.
- 12-03 last commit "AR Fuckery Gone Wrong." Everything after (roster camp, talent ranks, expansion characters, revive) is uncommitted.

---

## Appendix A: every clip per rig file
(Assets/Animations/Animations/…)

### Rig_Large/Rig_Large_CombatMelee.fbx (16)
Melee_1H_Slash, Melee_1H_Stab, Melee_2H_Attack, Melee_2H_Idle, Melee_2H_Slam, Melee_Block, Melee_Block_Attack, Melee_Block_Hit, Melee_Blocking, Melee_Dualwield_Slash, Melee_Dualwield_SlashCombo, Melee_Unarmed_Idle, Melee_Unarmed_Kick, Melee_Unarmed_Punch, Melee_Unarmed_Smash, T-Pose

### Rig_Large/Rig_Large_General.fbx (6)
Death_A, Death_A_Pose, Hit_A, Idle_A, Idle_B, T-Pose

### Rig_Large/Rig_Large_MovementAdvanced.fbx (5)
Dodge_Backwards, Dodge_Forward, Dodge_Left, Dodge_Right, T-Pose

### Rig_Large/Rig_Large_MovementBasic.fbx (3)
Running_A, T-Pose, Walking_A

### Rig_Large/Rig_Large_Simulation.fbx (2)
Flexing, T-Pose

### Rig_Large/Rig_Large_Special.fbx (2)
EXPERIMENTAL_Large_Transform, T-Pose

### Rig_Medium/Rig_Medium_CombatMelee.fbx (22)
Melee_1H_Attack_Chop, Melee_1H_Attack_Jump_Chop, Melee_1H_Attack_Slice_Diagonal, Melee_1H_Attack_Slice_Horizontal, Melee_1H_Attack_Stab, Melee_2H_Attack_Chop, Melee_2H_Attack_Slice, Melee_2H_Attack_Spin, Melee_2H_Attack_Spinning, Melee_2H_Attack_Stab, Melee_2H_Idle, Melee_Block, Melee_Block_Attack, Melee_Block_Hit, Melee_Blocking, Melee_Dualwield_Attack_Chop, Melee_Dualwield_Attack_Slice, Melee_Dualwield_Attack_Stab, Melee_Unarmed_Attack_Kick, Melee_Unarmed_Attack_Punch_A, Melee_Unarmed_Idle, T-Pose

### Rig_Medium/Rig_Medium_CombatRanged.fbx (20)
Ranged_1H_Aiming, Ranged_1H_Reload, Ranged_1H_Shoot, Ranged_1H_Shooting, Ranged_2H_Aiming, Ranged_2H_Reload, Ranged_2H_Shoot, Ranged_2H_Shooting, Ranged_Bow_Aiming_Idle, Ranged_Bow_Draw, Ranged_Bow_Draw_Up, Ranged_Bow_Idle, Ranged_Bow_Release, Ranged_Bow_Release_Up, Ranged_Magic_Raise, Ranged_Magic_Shoot, Ranged_Magic_Spellcasting, Ranged_Magic_Spellcasting_Long, Ranged_Magic_Summon, T-Pose

### Rig_Medium/Rig_Medium_General.fbx (15)
Death_A, Death_A_Pose, Death_B, Death_B_Pose, Hit_A, Hit_B, Idle_A, Idle_B, Interact, PickUp, Spawn_Air, Spawn_Ground, T-Pose, Throw, Use_Item

### Rig_Medium/Rig_Medium_MovementAdvanced.fbx (13)
Crawling, Crouching, Dodge_Backward, Dodge_Forward, Dodge_Left, Dodge_Right, Running_HoldingBow, Running_HoldingRifle, Running_Strafe_Left, Running_Strafe_Right, Sneaking, T-Pose, Walking_Backwards

### Rig_Medium/Rig_Medium_MovementBasic.fbx (11)
Jump_Full_Long, Jump_Full_Short, Jump_Idle, Jump_Land, Jump_Start, Running_A, Running_B, T-Pose, Walking_A, Walking_B, Walking_C

### Rig_Medium/Rig_Medium_Simulation.fbx (14)
Cheering, Lie_Down, Lie_Idle, Lie_StandUp, Push_Ups, Sit_Chair_Down, Sit_Chair_Idle, Sit_Chair_StandUp, Sit_Floor_Down, Sit_Floor_Idle, Sit_Floor_StandUp, Sit_Ups, T-Pose, Waving

### Rig_Medium/Rig_Medium_Special.fbx (15)
EXPERIMENTAL_Medium_Transform, Skeletons_Awaken_Floor, Skeletons_Awaken_Floor_Long, Skeletons_Awaken_Standing, Skeletons_Death, Skeletons_Death_Pose, Skeletons_Death_Resurrect, Skeletons_Idle, Skeletons_Inactive_Floor_Pose, Skeletons_Inactive_Standing_Pose, Skeletons_Spawn_Ground, Skeletons_Taunt, Skeletons_Taunt_Longer, Skeletons_Walking, T-Pose

### Rig_Medium/Rig_Medium_Tools.fbx (29)
Chop, Chopping, Dig, Digging, Fishing_Bite, Fishing_Cast, Fishing_Catch, Fishing_Idle, Fishing_Reeling, Fishing_Struggling, Fishing_Tug, Hammer, Hammering, Holding_A, Holding_B, Holding_C, Lockpick, Lockpicking, Pickaxe, Pickaxing, Saw, Sawing, T-Pose, Work_A, Work_B, Work_C, Working_A, Working_B, Working_C


---

## Appendix B: every prop model per folder

**Assets/Art/Stuff/** (33): Basket, Basket_Mushrooms, Broom, Campfire_Base, Campfire_Logs, Cauldron, fishing_rod, Gem_Large, Gem_Medium, Gem_Small, Gems_Chest_Empty, log_A, log_B, log_split, log_stacks, map_empty, map_rolled, Mortar, Mushroom, Orc_Backpack, Orc_DrinkingHorn, Orc_Wardrum, paladin_book, paladin_statue, Pestle, Potionstation, Potionstation_decorated, Robot_ChargingStation, Table_Small, Tiefling_SwordsBackpack, Trainingdummy_Base, Vampire_Goblet, Vampire_Throne

**Assets/Art/Stuff/Dungeon** (37): barrier, barrier_colum_half, barrier_column, barrier_corner, barrier_half, ceiling_tile, column, pillar, pillar_decorated, post, scaffold_beam_corner, scaffold_beam_wall, scaffold_beams_connected, scaffold_frame_large, scaffold_frame_small, scaffold_pillar_corner, scaffold_pillar_wall, scaffold_pillar_wall_cross, scaffold_pillar_wall_cross_top, scaffold_pillar_wall_torch, scaffold_pillars_connected, scaffold_pillars_connected_torch, stairs, stairs_long, stairs_long_modular_center, stairs_long_modular_left, stairs_long_modular_right, stairs_modular_center, stairs_modular_left, stairs_modular_right, stairs_narrow, stairs_wall_left, stairs_wall_right, stairs_walled, stairs_wide, stairs_wood, stairs_wood_decorated

**Assets/Art/Stuff/Dungeon/Banners** (42): banner_blue, banner_brown, banner_green, banner_patternA_blue, banner_patternA_brown, banner_patternA_green, banner_patternA_red, banner_patternA_white, banner_patternA_yellow, banner_patternB_blue, banner_patternB_brown, banner_patternB_green, banner_patternB_red, banner_patternB_white, banner_patternB_yellow, banner_patternC_blue, banner_patternC_brown, banner_patternC_green, banner_patternC_red, banner_patternC_white, banner_patternC_yellow, banner_red, banner_shield_blue, banner_shield_brown, banner_shield_green, banner_shield_red, banner_shield_white, banner_shield_yellow, banner_thin_blue, banner_thin_brown, banner_thin_green, banner_thin_red, banner_thin_white, banner_thin_yellow, banner_triple_blue, banner_triple_brown, banner_triple_green, banner_triple_red, banner_triple_white, banner_triple_yellow, banner_white, banner_yellow

**Assets/Art/Stuff/Dungeon/Furniture** (88): bar_innercorner, bar_outercorner, bar_straight_A, bar_straight_A_short, bar_straight_B, bar_straight_B_short, bar_straight_C, bar_straight_C_short, barrel_large, barrel_large_decorated, barrel_small, barrel_small_stack, bartop_A_large, bartop_A_medium, bartop_A_small, bartop_B_large, bartop_B_medium, bartop_B_small, bed_A_double, bed_A_single, bed_A_stacked, bed_B_double, bed_B_single, bed_decorated, bed_floor, bed_frame, bench, bookcase_double, bookcase_double_decoratedA, bookcase_double_decoratedB, bookcase_single, bookcase_single_decoratedA, bookcase_single_decoratedB, box_large, box_small, box_small_decorated, box_stacked, bucket, bucket_pickaxes, chair, chest, chest_gold, chest_large, chest_large_gold, chest_mimic, crate_large, crate_large_decorated, crate_small, crates_stacked, keg, keg_decorated, shelf_large, shelf_small, shelf_small_books, shelf_small_candles, shelves, shelves_decorated, stool, stool_round, table_long, table_long_broken, table_long_decorated_A, table_long_decorated_B, table_long_decorated_C, table_long_tablecloth, table_long_tablecloth_decorated_A, table_medium, table_medium_broken, table_medium_decorated_A, table_medium_decorated_B, table_medium_tablecloth, table_medium_tablecloth_decorated_B, table_round_large, table_round_medium, table_round_small, table_small, table_small_decorated_A, table_small_decorated_B, table_small_decorated_C, trunk_large_A, trunk_large_B, trunk_large_C, trunk_medium_A, trunk_medium_B, trunk_medium_C, trunk_small_A, trunk_small_B, trunk_small_C

**Assets/Art/Stuff/Dungeon/Props** (44): book_brown, book_grey, book_tan, bottle_A_brown, bottle_A_green, bottle_A_labeled_brown, bottle_A_labeled_green, bottle_B_brown, bottle_B_green, bottle_C_brown, bottle_C_green, candle, candle_lit, candle_melted, candle_thin, candle_thin_lit, candle_triple, coin, coin_stack_large, coin_stack_medium, coin_stack_small, key, key_gold, keyring, keyring_hanging, pickaxe, pickaxe_gold, plate, plate_food_A, plate_food_B, plate_small, plate_stack, rocks, rocks_decorated, rocks_gold, rocks_small, rubble_half, rubble_large, sword_shield, sword_shield_broken, sword_shield_gold, torch, torch_lit, torch_mounted

**Assets/Art/Stuff/Dungeon/Traps** (7): floor_tile_big_grate, floor_tile_big_grate_open, floor_tile_big_spikes, floor_tile_extralarge_grates, floor_tile_extralarge_grates_open, floor_tile_grate, floor_tile_grate_open

**Assets/Art/Stuff/Dungeon/Walls** (38): wall, wall_arched, wall_archedwindow_gated, wall_archedwindow_gated_scaffold, wall_archedwindow_open, wall_broken, wall_corner, wall_corner_gated, wall_corner_scaffold, wall_corner_small, wall_cracked, wall_crossing, wall_doorway, wall_doorway_scaffold, wall_doorway_sides, wall_doorway_Tsplit, wall_endcap, wall_gated, wall_half, wall_half_endcap, wall_half_endcap_sloped, wall_inset, wall_inset_candles, wall_inset_shelves, wall_inset_shelves_broken, wall_inset_shelves_decoratedA, wall_inset_shelves_decoratedB, wall_open_scaffold, wall_pillar, wall_scaffold, wall_shelves, wall_sloped, wall_Tsplit, wall_Tsplit_sloped, wall_window_closed, wall_window_closed_scaffold, wall_window_open, wall_window_open_scaffold

**Assets/Art/Stuff/Dungeon/floor** (27): floor_dirt_large, floor_dirt_large_rocky, floor_dirt_small_A, floor_dirt_small_B, floor_dirt_small_C, floor_dirt_small_corner, floor_dirt_small_D, floor_dirt_small_weeds, floor_foundation_allsides, floor_foundation_corner, floor_foundation_diagonal_corner, floor_foundation_front, floor_foundation_front_and_back, floor_foundation_front_and_sides, floor_tile_large, floor_tile_large_rocks, floor_tile_small, floor_tile_small_broken_A, floor_tile_small_broken_B, floor_tile_small_corner, floor_tile_small_decorated, floor_tile_small_weeds_A, floor_tile_small_weeds_B, floor_wood_large, floor_wood_large_dark, floor_wood_small, floor_wood_small_dark

**Assets/Art/Stuff/Fix** (35): anchor, barrel, boat, boatrack, bucket_arrows, bucket_empty, bucket_water, cannonball_pallet, crate_A_big, crate_A_small, crate_B_big, crate_B_small, crate_long_A, crate_long_B, crate_long_C, crate_long_empty, crate_open, flag_blue, flag_green, flag_red, flag_yellow, haybale, icon_combat, icon_range, ladder, pallet, resource_lumber, resource_stone, sack, target, tent, trough, trough_long, weaponrack, wheelbarrow

**Assets/Art/Stuff/Graveyard** (102): arch, arch_gate, bench, bench_decorated, bone_A, bone_B, bone_C, candle, candle_melted, candle_thin, candle_triple, candy_blue_A, candy_blue_B, candy_brown_A, candy_brown_B, candy_brown_C, candy_bucket_A, candy_bucket_A_decorated, candy_bucket_B, candy_bucket_B_decorated, candy_green_A, candy_green_B, candy_green_C, candy_orange_A, candy_orange_B, candy_orange_C, candy_pink_A, candy_pink_B, candy_purple_A, candy_purple_B, candycorn, coffin, coffin_decorated, crypt, fence, fence_broken, fence_gate, fence_pillar, fence_pillar_broken, fence_seperate, fence_seperate_broken, floor_dirt, floor_dirt_grave, floor_dirt_small, grave_A, grave_A_destroyed, grave_B, gravemarker_A, gravemarker_B, gravestone, haybale, lantern_hanging, lantern_standing, lollipop_blue, lollipop_brown, lollipop_green, lollipop_orange, lollipop_pink, lollipop_purple, maize_short, maize_tall, path_A, path_B, path_C, path_D, pillar, pitchfork, plaque, plaque_candles, post, post_lantern, post_skull, pumpkin_orange, pumpkin_orange_jackolantern, pumpkin_orange_small, pumpkin_yellow, pumpkin_yellow_jackolantern, pumpkin_yellow_small, ribcage, scarecrow, shrine, shrine_candles, sign_both, sign_left, sign_right, skull, skull_candle, tractor, tree_dead_large, tree_dead_large_decorated, tree_dead_medium, tree_dead_small, tree_pine_orange_large, tree_pine_orange_medium, tree_pine_orange_small, tree_pine_yellow_large, tree_pine_yellow_medium, tree_pine_yellow_small, wagon, wagon_hay, wooden_gate, wooden_gate_halloween

**Assets/Art/Stuff/Stuff/Items** (23): arrow, arrow_bundle, mug_empty, mug_full, Pestle, potion_huge_blue, potion_huge_green, potion_huge_orange, potion_huge_red, potion_large_blue, potion_large_green, potion_large_orange, potion_large_red, potion_medium_blue, potion_medium_green, potion_medium_orange, potion_medium_red, potion_small_blue, potion_small_green, potion_small_orange, potion_small_red, quiver, Vampire_Goblet

**Assets/Art/Stuff/Stuff/Stuff** (25): ammo_crate, ammo_crate_withLid, Campfire_Base, Campfire_Logs, Cauldron, Cleric_Font, Gem_Large, Gem_Medium, Gem_Small, log_A, log_B, log_split, log_stacks, Lorekeeper_Tome, Mortar, Orc_Banner, Orc_Banner_Large, paladin_statue, Potionstation, Potionstation_decorated, Robot_ChargingStation, stopsign, Table_Small, turret_base, Vampire_Throne


---

## Appendix C: every script
(path under Assets/Scripts, size, namespace, types, CreateAssetMenu/MenuItem, doc comment)

### AR/ARPlaceArena.cs (5KB) ns=AR
types: class ARPlaceArena : MonoBehaviour

### AR/ARStagePlacer.cs (16KB) ns=AR
types: class ARStagePlacer : MonoBehaviour; enum Quality
doc: Replaces ARPlaceArena. The player places ONE anchor on the table; after that, "stages" (roster, hub, arena...) are swapped in and out at that same spot. No re-aiming between screens. 

### Animation/WeaponAnimationLibrary.cs (3KB) ns=Animation
types: class WeaponAnimationLibrary : MonoBehaviour; class AnimationSet

### Animation/WeaponAnimatorBinder.cs (4KB) ns=Animation
types: class WeaponAnimatorBinder : MonoBehaviour

### Characters/CharacterStats.cs (1KB) ns=Characters
types: class CharacterStats : MonoBehaviour

### Combat/AiTier.cs (4KB) ns=Combat
types: enum AiTier; class AiTuning
doc: How a fighter thinks. Basic = grab a weapon and rush. Smart = circles, punishes mistakes, defends when it matters. Boss = Smart plus phases.

### Combat/AnimationPack.cs (2KB) ns=Combat
types: class AnimationPack : ScriptableObject
CreateAssetMenu: fileName = "AnimationPack", menuName = "Kaiju/Animation Pack"
doc: The extra animations the real-time fighters use: class stances, directional dodges, hit/death variants, pickup and spawn. Filled in by Tools > Kaiju > Combat > Setup Animation Pack. 

### Combat/AutoEquipController.cs (2KB) ns=Combat
types: class AutoEquipController : MonoBehaviour

### Combat/BattleManager.cs (5KB) ns=Combat
types: class BattleManager : MonoBehaviour

### Combat/CombatSounds.cs (10KB) ns=Combat
types: enum VoiceStyle; class VoiceLook; class CombatSounds : ScriptableObject; class Slot
CreateAssetMenu: menuName = "Kaiju/Combat Sounds", fileName = "CombatSounds"
doc: How a fighter's voice sounds. Picked per fighter from the Fighter Gender Tag on its prefab (see FighterBrain).

### Combat/CombatTokens.cs (0KB) ns=Combat
types: enum Intent; enum Team

### Combat/CombatTuning.cs (5KB) ns=Combat
types: struct StyleTuning; class CombatTuning : ScriptableObject
CreateAssetMenu: fileName = "CombatTuning", menuName = "Kaiju/Combat Tuning"
doc: Per-fighting-style multipliers, applied on top of each weapon's own damage and its moveset.

### Combat/DamageCalculator.cs (1KB) ns=Combat
types: class DamageCalculator

### Combat/FighterAnimation.cs (7KB) ns=Combat
types: class FighterAnimation : MonoBehaviour; enum DodgeDir
doc: Swaps in the right clips for the situation (via the fighter's AnimatorOverrideController): combat stance by weapon class, directional dodge, hit/death variants, plus pickup and spawn. Added at runtime by ArenaFighterSpawner next to the FighterBrain. 

### Combat/FighterArrival.cs (9KB) ns=Combat
types: class FighterArrival : MonoBehaviour
doc: How a fighter arrives at the start of a fight: a small flat portal opens in the air above it and the fighter drops out of it to the ground, playing the "Spawn_Air" clip (an animation of falling and landing). Added by the ArenaFighterSpawner next to the FighterBrain; FighterAnimation.PlaySpawn hands 

### Combat/FighterBrain.Archetype.cs (1KB) ns=Combat
types: class FighterBrain
doc: Reads the archetype modifiers (ArchetypeEffects, put on the fighter by FighterIdentity). Every value is neutral (x1 or +0) when the fighter has none, so fighters without a configured archetype fight exactly as before. 

### Combat/FighterBrain.Skills.cs (4KB) ns=Combat
types: class FighterBrain
doc: The link between the fight and the skills (SkillRunner, put on the fighter by FighterIdentity). Every value is neutral (x1 or +0) when the fighter has no skills, so a fighter without any fights exactly as before. 

### Combat/FighterBrain.Tactics.cs (10KB) ns=Combat
types: class FighterBrain
doc: The Smart and Boss behaviour of the FighterBrain (the Basic fighter ignores all of this). See AiTuning for every number. Smart: circles the enemy between swings, hits it while it recovers, defends only swings that can reach, strikes back after a defence, steps away after some swings, picks weak targ

### Combat/FighterBrain.cs (34KB) ns=Combat
types: class FighterBrain : MonoBehaviour; enum State
doc: Real-time fighter AI. Every fighter runs its own state machine every frame (no shared rounds): Spawn -> SeekWeapon/Pickup -> Approach -> Engage -> Attack (wind-up, strike, recovery) -> Hit / Dodge -> Dead. Damage lands at the strike frame of the animation, not when the swing starts. Switched on per 

### Combat/MeleeAI.cs (7KB) ns=Combat
types: class MeleeAI : MonoBehaviour
doc: Would these two fighters fight each other? Different teams, or a free-for-all.

### Combat/MeleeAnimator.cs (7KB) ns=Combat
types: class MeleeAnimator : MonoBehaviour

### Combat/MeleeAnimatorCompat.cs (1KB) ns=Combat
types: class MeleeAnimatorCompat : MonoBehaviour

### Combat/MeleeAnimatorExtensions.cs (0KB) ns=Combat
types: class MeleeAnimatorExtensions

### Combat/MeleeCombat.cs (2KB) ns=Combat
types: class MeleeCombat : MonoBehaviour

### Combat/MeleeMotor.cs (5KB) ns=Combat
types: class MeleeMotor : MonoBehaviour

### Combat/Moveset.cs (2KB) ns=Combat
types: class AttackMove; class Moveset : ScriptableObject
CreateAssetMenu: fileName = "NewMoveset", menuName = "Kaiju/Moveset"
doc: One attack a fighter can perform. Timings are fractions (0-1) of the clip.

### Combat/PersonalSpace.cs (2KB) ns=Combat
types: class PersonalSpace : MonoBehaviour

### Combat/WeaponSeeker.cs (7KB) ns=Combat
types: class WeaponSeeker : MonoBehaviour
doc: Decides whether this fighter should grab a weapon this round, and walks toward it. Called by MeleeAI (PlanSeek) and BattleManager (via MeleeAI.ResolveSeek). Score of a weapon = affinity / (distance + epsilon); preferred class has a higher affinity. A weapon the enemy is clearly closer to is penalise

### Core/BattleEvents.cs (0KB) ns=Core
types: class BattleEvents

### Core/Health.cs (2KB) ns=Core
types: class Health : MonoBehaviour
doc: Optional: asked just before damage is applied; may return less (a skill that survives a killing blow). Set by SkillRunner.

### Core/KaijuBody.cs (1KB) ns=Core
types: class KaijuBody : MonoBehaviour

### Economy/GoldRewards.cs (2KB) ns=Economy
types: class GoldRewards
doc: How much Gold a fight pays. Every number is in the ShopConfig asset.

### Economy/LootDrops.cs (6KB) ns=Economy
types: class LootDrops; class Result; struct Candidate
doc: What defeated opponents drop besides Gold for the fight and Codex lore: a scroll or tome (any item that is for sale) and a purse of Gold. One roll of each per defeated opponent, like the lore fragments. All numbers are on the ShopConfig asset. The Scroll of Resurrection has its own, far lower weight

### Economy/Resurrection.cs (5KB) ns=Economy
types: class Resurrection
doc: The Scroll of Resurrection: brings a fallen hero back. The hero returns exactly as he died (level, XP, stats, talents, weapon training, record), because the grave keeps a copy of the whole fighter taken at the moment of death. Graves from before that copy existed are rebuilt from what they recorded 

### Economy/ScrollEffects.cs (7KB) ns=Economy
types: class ScrollEffects; struct Armed; class ActiveEffect
doc: The scrolls that work in a fight (Shielding, Empowerment, Regeneration). 1. BEFORE the fight the player picks scrolls (Arm). Only one scroll of each effect can be picked. 2. When the fight begins BeginEncounter uses them up and puts each one on the hero as a timed effect of the hero's SkillRunner. T

### Economy/ShopConfig.cs (6KB) ns=Economy
types: class ShopConfig : ScriptableObject
CreateAssetMenu: fileName = "ShopConfig", menuName = "Kaiju/Shop Config"
doc: The shop's settings in one asset (Assets/Resources/ShopConfig.asset, made by Tools > Kaiju > Shop > Set Up Shop): the list of items for sale, how much Gold a fight pays, and a few shop rules. Prices and effect strengths are on the item assets. 

### Economy/ShopItemDefinition.cs (11KB) ns=Economy
types: enum ItemQuality; enum ItemEffectKind; enum ItemGroup; enum ItemDuration; enum ItemTarget; enum ItemUse; enum TomeStat; enum ShopCategory; class ItemVariant; class ShopItemDefinition : ScriptableObject; class ItemQualities
CreateAssetMenu: fileName = "ShopItem", menuName = "Kaiju/Shop Item"
doc: The quality of a consumable. Same three names and colours as the weapon qualities (WeaponQualityConfig).

### Economy/ShopService.cs (2KB) ns=Economy
types: enum PurchaseResult; class ShopService
doc: Buying. The only place that turns Gold into items.

### Economy/ShopSettings.cs (1KB) ns=Economy
types: enum ShopLook; class ShopSettings
doc: Which shop the Shop button opens.

### Economy/ShopSkin.cs (2KB) ns=Economy
types: class ShopSkin : ScriptableObject
CreateAssetMenu: fileName = "ShopSkin", menuName = "Kaiju/Shop Skin"
doc: The pictures the shop screens are drawn with (Assets/Resources/ShopSkin.asset, filled by Tools > Kaiju > Shop > Set Up Shop from the Citadel RPG GUI folder). Swap any sprite here to restyle the shop. A sprite left empty is drawn as a plain coloured box, so the shop still works. 

### Economy/ShopState.cs (7KB) ns=Economy
types: class InventoryEntry; class ShopSave; class ShopStore; class ShopState; class Wallet; class Inventory; struct Owned
doc: What is saved: the Gold and the items owned. Its own file, so it belongs to the player, not to one hero or one run.

### Economy/ShopUI.Ar.cs (11KB) ns=Economy
types: class ShopUI
doc: The on-screen part of the AR shop. The shop itself is the stall on the table (ArShopStage); this is only what must stay readable: a Leave button and the Gold at the top, and a sheet at the bottom about the scroll you tapped (name, text, quality, price, Buy). Nothing here is a full-screen window: the

### Economy/ShopUI.Murray.cs (5KB) ns=Economy
types: class ShopUI
doc: Murray in the 2D shop: his portrait, his name and title, and a dialogue box under the tabs. What he says comes from Game.MerchantTalk (the AR stall uses the same one); this file only draws it, types it out letter by letter and asks for an idle remark now and then. 

### Economy/ShopUI.Prepare.cs (5KB) ns=Economy
types: class ShopUI
doc: The "prepare for battle" window: pick the scrolls to read before the fight. They are used up when the fight begins.

### Economy/ShopUI.Resurrect.cs (5KB) ns=Economy
types: class ShopUI
doc: The "bring back a hero" window (Scroll of Resurrection): the fallen heroes, and a button to return one.

### Economy/ShopUI.Settings.cs (4KB) ns=Economy
types: class ShopUI
doc: Two additions drawn over the Settings screen of the GameUI while it is open (the GameUI itself is not touched): - a "Shop:  [<]  AR stall  [>]" picker between the sliders and the Close button, - the pixel icons from Interface/Options beside "Music" and "Effects" (a crossed icon when the slider is at

### Economy/ShopUI.Shop.cs (16KB) ns=Economy
types: class ShopUI
doc: The shop window: a Scrolls tab and a Books tab (what is for sale) and an Owned tab (what you carry; books are read from there).

### Economy/ShopUI.cs (22KB) ns=Economy
types: class ShopUI : MonoBehaviour; enum LauncherMode; enum Panel; class ListView
doc: All the shop screens, drawn in code from the sprites of the ShopSkin: the small launcher (Shop button + Gold) on the hub, the shop window, the "prepare for battle" window (pick scrolls before a fight), the "bring back a hero" window (Scroll of Resurrection), the on-screen part of the AR shop (Leave,

### Economy/ShopWidgets.cs (6KB) ns=Economy
types: class ShopButton : MonoBehaviour; class ShopWidgets
doc: A tappable picture. The shop reads taps from raw touch / mouse input (like the buttons of GameUI do), so there is no Button component and no EventSystem click: a tap that scrolls the list can never also press the button under the finger. 

### Economy/TomeEffects.cs (5KB) ns=Economy
types: class TomeEffects
doc: Reading a tome: the permanent improvements (Tome of Might / Ego / Education / Insight raise one attribute by 1, Tome of Enlightenment gives one talent point). This class only decides and changes the hero's numbers and uses the book up; it does not save the hero (the shop UI raises HeroChanged and th

### Editor/AndroidGraphicsApiSwitch.cs (1KB) ns=KaijuTools
types: class AndroidGraphicsApiSwitch
menus: Tools/Kaiju/Build/Android - use OpenGLES3 only (AR test) | Tools/Kaiju/Build/Android - use Vulkan, then OpenGLES3

### Editor/AnimationPackSetup.cs (7KB) ns=KaijuTools
types: class AnimationPackSetup
menus: Tools/Kaiju/Combat/Setup Animation Pack

### Editor/AnimatorControllerValidator.cs (4KB) ns=editor
types: class AnimatorControllerValidator
menus: Tools/Animator/Validate Base Melee Controller | Tools/Animator/Validate All Controllers

### Editor/ArmourySetup.cs (22KB) ns=KaijuTools
types: class ArmourySetup; enum Group; class Entry
menus: Tools/Kaiju/Book/Rebuild Armoury (single weapons) | Tools/Kaiju/Book/Export Weapon Texts | Tools/Kaiju/Book/Import Weapon Texts

### Editor/ArrivalSetup.cs (3KB) ns=KaijuTools
types: class ArrivalSetup
menus: Tools/Kaiju/Arrival/Set Up Arrival
doc: File: Assets/Scripts/Editor/ArrivalSetup.cs

### Editor/AttackSetup.cs (6KB) ns=KaijuTools
types: class AttackSetup
menus: Tools/Kaiju/Combat/Add Missing Attack Animations

### Editor/AudioSetup.cs (12KB) ns=KaijuTools
types: class AudioSetup
menus: Tools/Kaiju/Audio/Set Up Audio

### Editor/AutoFillWeaponAnimationLibrary.cs (5KB) ns=Editor
types: class AutoFillWeaponAnimationLibrary : MonoBehaviour

### Editor/BalanceSimulator.cs (13KB) ns=KaijuTools
types: class BalanceSimulator : EditorWindow; class Loadout; class F
menus: Tools/Kaiju/Combat/Balance Simulator

### Editor/BookArmourySetup.cs (23KB) ns=KaijuTools
types: class BookArmourySetup
menus: Tools/Kaiju/Book/Set Up Index, Stats and Armoury

### Editor/BookFlipSoundSetup.cs (2KB) ns=KaijuTools
types: class BookFlipSoundSetup
menus: Tools/Kaiju/Book/Set Up Book Flip Sound
doc: File: Assets/Scripts/Editor/BookFlipSoundSetup.cs

### Editor/BookHowToSetup.cs (3KB) ns=KaijuTools
types: class BookHowToSetup
menus: Tools/Kaiju/Book/Reset Book Texts (Arena Rules)
doc: File: Assets/Scripts/Editor/BookHowToSetup.cs

### Editor/BookInspector.cs (8KB) ns=-
types: class BookInspector : UnityEditor.Editor
doc: Handles updating most values of the Book object through wrapper methods and inspector elements 

### Editor/BookPrefabBuilder.cs (20KB) ns=KaijuTools
types: class BookPrefabBuilder
menus: Tools/Kaiju/Game/Create Book Prefabs | Tools/Kaiju/Game/Create Book Prefabs (overwrite - loses your edits)

### Editor/CodexSetup.cs (20KB) ns=KaijuTools
types: class CodexSetup; class Def
menus: Tools/Kaiju/Book/Set Up Codex
doc: File: Assets/Scripts/Editor/CodexSetup.cs

### Editor/CombatTuningSetup.cs (3KB) ns=KaijuTools
types: class CombatTuningSetup
menus: Tools/Kaiju/Combat/Create Combat Tuning

### Editor/DuelSetup.cs (7KB) ns=KaijuTools
types: class DuelSetup
menus: Tools/Kaiju/Duel/Set Up Duel

### Editor/ExpansionCharacterSetup.cs (3KB) ns=KaijuTools
types: class ExpansionCharacterSetup
menus: Tools/Kaiju/Fighters/Register Expansion Characters

### Editor/FighterSetup.cs (5KB) ns=KaijuTools
types: class FighterSetup
menus: Tools/Kaiju/Fighters/Setup Fighter Generation

### Editor/GameControllerPrefabRepair.cs (3KB) ns=KaijuTools
types: class GameControllerPrefabRepair
menus: Tools/Kaiju/Game/Repair GameController Prefab

### Editor/GameFlowSetup.cs (3KB) ns=KaijuTools
types: class GameFlowSetup
menus: Tools/Kaiju/Game/Setup Game Flow

### Editor/GamePrefabBuilder.cs (12KB) ns=KaijuTools
types: class GamePrefabBuilder
menus: Tools/Kaiju/Game/Create Game Prefabs | Tools/Kaiju/Game/Create Game Prefabs (overwrite - loses your edits)

### Editor/HeroSetup.cs (2KB) ns=KaijuTools
types: class HeroSetup
menus: Tools/Kaiju/Book/Set Up Hero Pages
doc: File: Assets/Scripts/Editor/HeroSetup.cs

### Editor/LoadoutSetup.cs (20KB) ns=KaijuTools
types: class LoadoutSetup; enum Kind
menus: Tools/Kaiju/Weapons/Create Random Loadouts

### Editor/ModelGenderSetup.cs (6KB) ns=KaijuTools
types: class ModelGenderSetup
menus: Tools/Kaiju/Fighters/Set Up Gender Tags | Tools/Kaiju/Fighters/Check Gender Tags

### Editor/MovesetSetup.cs (6KB) ns=KaijuTools
types: class MovesetSetup
menus: Tools/Kaiju/Combat/Create Starter Movesets

### Editor/MurraySetup.cs (23KB) ns=KaijuTools
types: class MurraySetup; struct IconRow; struct Scene3
menus: Tools/Kaiju/Shop/Set Up Murray | Tools/Kaiju/Shop/Remake Murray Portrait
doc: Tools > Kaiju > Shop > Set Up Murray (also part of Set Up AR Shop). Safe to run again. 1. makes Assets/Resources/MerchantDialogue.asset (Murray's name, title and every line; edit them there), 2. renders his portrait from the Skeleton Minion model (Assets/Art/Shop/MurrayPortrait.png) when the asset h

### Editor/QualitySetup.cs (10KB) ns=KaijuTools
types: class QualitySetup
menus: Tools/Kaiju/Weapons/Rebuild Weapon Quality Effects | Tools/Kaiju/Weapons/Set Up Weapon Quality
doc: Tools > Kaiju > Weapons > Set Up Weapon Quality: makes the WeaponQualityConfig asset (Assets/Resources, so builds find it) and the two reusable aura prefabs (Magical = blue, Legendary = gold) with their material, and plugs them into the config. Things that already exist or that you have already chan

### Editor/RosterCampSetup.cs (16KB) ns=KaijuTools
types: class RosterCampSetup
menus: Tools/Kaiju/Game/Set Up Roster Camp

### Editor/ScheduleSetup.cs (2KB) ns=KaijuTools
types: class ScheduleSetup
menus: Tools/Kaiju/Schedule/Set Up Fight Schedule

### Editor/ShieldSetup.cs (5KB) ns=KaijuTools
types: class ShieldSetup; struct Loadout
menus: Tools/Kaiju/Weapons/Create Shield Loadouts

### Editor/ShopArSetup.cs (29KB) ns=KaijuTools
types: class ShopArSetup
menus: Tools/Kaiju/Shop/Set Up AR Shop | Tools/Kaiju/Shop/AR Shop/Fix Missing Model Materials (selected folder or models) | Tools/Kaiju/Shop/AR Shop/Turn Props Around (rebuild) | Tools/Kaiju/Shop/AR Shop/Use The Box Stall (clear prefab) | Tools/Kaiju/Shop/AR Shop/Look: AR Stall | Tools/Kaiju/Shop/AR Shop/Look: 2D Menu
doc: Tools > Kaiju > Shop > Set Up AR Shop. Safe to run again, and safe to run before the models are imported: 1. turns the pixel icons of Interface/Options into Sprites (point filtered, so they stay crisp) and hands them to the ShopSkin, 2. sets up Murray the merchant (MurraySetup: Assets/Resources/Merc

### Editor/ShopItemTexts.cs (8KB) ns=KaijuTools
types: class ShopItemTexts; class Texts
menus: Tools/Kaiju/Shop/Set Up Item Texts
doc: Tools > Kaiju > Shop > Set Up Item Texts. Gives the four scrolls that exist (and makes the Scroll of Resurrection Legendary) (Shielding, Empowerment, Regeneration, Resurrection) their lore text, their plain effect text, Murray's comments and the new rule fields. Safe to run again: a field you alread

### Editor/ShopSetup.cs (12KB) ns=KaijuTools
types: class ShopSetup
menus: Tools/Kaiju/Shop/Set Up Shop | Tools/Kaiju/Shop/Testing/Give 10,000 Gold | Tools/Kaiju/Shop/Testing/Give One Of Every Scroll | Tools/Kaiju/Shop/Testing/Reset Shop Save (Gold and scrolls)
doc: Tools > Kaiju > Shop > Set Up Shop: 1. turns the shop pictures of the Citadel RPG GUI folder (and the four scroll icons) into Sprites, with the borders the stretchable pieces need, 2. makes Assets/Resources/ShopSkin.asset (which picture is used where), 3. makes the four scroll items (Assets/Data/Sho

### Editor/SkillIconLibraryBuilder.cs (14KB) ns=Fighters.EditorTools
types: class SkillIconLibraryBuilder; struct Row
menus: Tools/Kaiju/Skills/Fill Skill Icon Library | Tools/Kaiju/Skills/Rebuild Skill Icon Library (overwrites all)
doc: Tools > Kaiju > Skills > Fill Skill Icon Library Finds the skill icon packs in the project, picks the icons by pack and number (the numbers on the contact sheets), and puts them in one SkillIconLibrary asset (Assets/Data/Skills/SkillIcons.asset). Nothing is copied: the library points at the original

### Editor/SkillSetup.cs (33KB) ns=KaijuTools
types: class SkillSetup; class Def
menus: Tools/Kaiju/Skills/Create Skills | Tools/Kaiju/Skills/Reset Skill Values To Defaults
doc: File: Assets/Scripts/Editor/SkillSetup.cs

### Editor/StageMaterialSetup.cs (2KB) ns=KaijuTools
types: class StageMaterialSetup
menus: Tools/Kaiju/Game/Create Stage Material

### Editor/StatInfoSetup.cs (2KB) ns=KaijuTools
types: class StatInfoSetup
menus: Tools/Kaiju/Game/Add Stat Info Popup

### Editor/TomeSetup.cs (9KB) ns=KaijuTools
types: class TomeSetup; class Tome
menus: Tools/Kaiju/Shop/Set Up Tomes
doc: Tools > Kaiju > Shop > Set Up Tomes. Safe to run again. 1. makes the five tomes as shop items (Assets/Data/Shop/Items) and adds them to the catalog of the Shop Config: Tome of Might, Ego, Education, Insight (+1 of that attribute, 500 Gold each) and Tome of Enlightenment (+1 talent point, 1000 Gold),

### Editor/WeaponScrambleSetup.cs (9KB) ns=KaijuTools
types: class WeaponScrambleSetup
menus: Tools/Kaiju/Weapons/Setup Weapon Scramble

### Editor/WeaponaryBaseAnimatorFactory.cs (7KB) ns=editor
types: class WeaponaryBaseAnimatorFactory
menus: Assets/Create/Weaponary/Create Base Melee Animator | GameObject/Weaponary/Assign Base Controller & Components
doc: Editor/WeaponaryBaseAnimatorFactory.cs

### EndlessBook/BookAnimationCompleted.cs (0KB) ns=echo17.EndlessBook
types: class BookAnimationCompleted : StateMachineBehaviour
doc: Triggered at the end of the book animation cycle 

### EndlessBook/EndlessBook.cs (64KB) ns=echo17.EndlessBook
types: class EndlessBook : MonoBehaviour; class MaterialMapping; struct MaterialRendererMapping; struct TurnToPageData; struct StandinQualityQueue; enum AnimationClipName; enum StateEnum; enum StandinQualityEnum; enum MaterialEnum; enum PageTurnEnum; enum PageTurnTimeTypeEnum; enum DeltaTimeEnum
doc: State change event sent after a state change has completed. This is passed in the SetState method. 

### EndlessBook/Page.cs (7KB) ns=echo17.EndlessBook
types: class Page : MonoBehaviour; enum TurnDirectionEnum
doc: Class to control a page object that animates a turn 

### EndlessBook/PageAnimationCompleted.cs (0KB) ns=echo17.EndlessBook
types: class PageAnimationCompleted : StateMachineBehaviour
doc: Triggered at the end of the page animation cycle 

### EndlessBook/PageData.cs (0KB) ns=echo17.EndlessBook
types: class PageData
doc: The page data used by each page. Currently this is just a material, but might be expanded at a later time. 

### EndlessBook/Unpack.cs (0KB) ns=echo17.EndlessBook
types: class Unpack : MonoBehaviour

### Fighters/ArchetypeDefinition.cs (6KB) ns=Fighters
types: enum ArchetypeModifierKind; enum ArchetypeClass; struct ArchetypeModifier; enum ProfileTone; struct ProfileRow; class ArchetypeAbility : ScriptableObject; class ArchetypeDefinition : ScriptableObject
CreateAssetMenu: fileName = "Archetype", menuName = "Kaiju/Archetype"
doc: What a modifier changes. Each one is worth a small, fixed amount per point (see ArchetypeRules).

### Fighters/ArchetypeEffects.cs (4KB) ns=Fighters
types: class ArchetypeEffects : MonoBehaviour; struct Numbers
doc: Put on a fighter by FighterIdentity when its archetype has modifiers. The combat code reads these numbers (FighterBrain.Archetype.cs). A fighter without this component fights exactly as it always did. The same code path runs for the hero, allies and generated opponents, because they all come through

### Fighters/ArchetypeLibrary.cs (2KB) ns=Fighters
types: class CodexSettings; class ArchetypeLibrary : ScriptableObject
CreateAssetMenu: fileName = "ArchetypeLibrary", menuName = "Kaiju/Archetype Library"
doc: The numbers behind the Codex discovery system. Nothing is hard-coded elsewhere: change them on the ArchetypeLibrary asset. 

### Fighters/ArchetypeRules.cs (2KB) ns=Fighters
types: class ArchetypeRules
doc: The tuning sheet for archetype points: what one point of each modifier is worth. Change numbers here, nowhere else (like StatRules). A fighter with no modifiers is not touched at all. 

### Fighters/ArenaFighterSpawner.cs (18KB) ns=Fighters
types: class ArenaFighterSpawner : MonoBehaviour
doc: Put on the arena root. When the arena appears it spawns the player's fighter and a random enemy at the two spawn points, facing each other. Spawns in Awake so the fighters already exist when ARPlaceArena asks BattleManager and the UI to look for units right after instantiating the arena. 

### Fighters/CodexLore.cs (1KB) ns=Fighters
types: class CodexLore
doc: The lore text as numbered words. Shared by the rewards (which words to reveal) and the Book (how to show them).

### Fighters/CodexProgress.cs (2KB) ns=Fighters
types: class ArchetypeKnowledge; class CodexProgress
doc: What the player has learned about ONE archetype. Plain saved data, nothing else: the rules that change it are in CodexRewards, how it looks in the Book is in CodexPresenter. Keyed by the stable archetype id (never by fighter name, gender or quality tier), so it belongs to the player, not to any figh

### Fighters/CodexRewards.cs (9KB) ns=Fighters
types: enum CodexGainKind; class CodexGain; class CodexRewards
doc: What one reward gave. The game turns it into a line on the result screen.

### Fighters/CodexStore.cs (2KB) ns=Fighters
types: class CodexStore
doc: Saves the Codex progress in its own file (codex.json in the persistent data folder), separate from the run save, so it never depends on a fighter and a dead fighter can never take it along. Written every time something is learned. 

### Fighters/DeathRecord.cs (2KB) ns=Fighters
types: class DeathRecord
doc: One death of a hero. A hero who is resurrected and dies again gets another record: the old ones are never edited, removed or re-written. The texts (epitaph, legend, epithet) are written ONCE, at the moment of death, and stored here. Adding new text variations to the game later therefore never change

### Fighters/ExpansionCharacters.cs (2KB) ns=Fighters
types: enum ExpansionStore; class ExpansionCharacters : ScriptableObject; class Entry
CreateAssetMenu: fileName = "ExpansionCharacters", menuName = "Kaiju/Expansion Characters"
doc: Where an expansion character will be sold. Not decided yet.

### Fighters/FighterCatalog.cs (2KB) ns=Fighters
types: enum FighterSide; class FighterCatalog : ScriptableObject; class Model
CreateAssetMenu: fileName = "FighterCatalog", menuName = "Kaiju/Fighter Catalog"
doc: Which character models exist and which prefab to use for each side. (Player and Enemy prefabs differ in team/layer, so each model can have one of each.) Filled automatically by Tools > Kaiju > Fighters > Setup Fighter Generation. 

### Fighters/FighterData.cs (4KB) ns=Fighters
types: class ProficiencyEntry; class SkillRankEntry; class FighterData
doc: XP in one fighting style (Unarmed, OneHand, TwoHand, Dual). See ProgressionRules.

### Fighters/FighterGenderTag.cs (1KB) ns=Fighters
types: enum FighterGender; class FighterGenderTag : MonoBehaviour
doc: Which kind of name the name generator gives this model. Male / Female = a matching human first name. Either = any human name. Undead = human names and also grim ones ("Soul-Eater", "the Devourer"). Robot = machine names ("Clank the Rusty"). New values are added at the END so prefabs that were alread

### Fighters/FighterGenerator.cs (9KB) ns=Fighters
types: class FighterGenerator
doc: Rolls a random fighter. The tier is rolled FIRST and then decides the stat budget, so the tier label always matches the stats (an "Elite" is never secretly weak). LUCK is rolled separately, so luck can be good or bad at any tier. 

### Fighters/FighterIdentity.cs (4KB) ns=Fighters
types: class FighterIdentity : MonoBehaviour
doc: Put on a spawned fighter. Pushes FighterData into the components that use it.

### Fighters/FighterNameplate.cs (4KB) ns=Fighters
types: class FighterNameplate : MonoBehaviour
doc: Small billboarded label above a fighter: name, tier and level. Handy for AR testing.

### Fighters/FighterSession.cs (1KB) ns=Fighters
types: enum FightMode; class FighterSession
doc: DeathMatch: loser dies. Duel: nobody dies, the loser kneels. Boss: a death match against a much tougher fighter (the schedule's finale).

### Fighters/FighterTier.cs (2KB) ns=Fighters
types: enum FighterTier; class FighterTiers
doc: Everything about tiers in one place: label, colour, spawn chance and stat budget.

### Fighters/PortraitAnchor.cs (2KB) ns=Fighters
types: class PortraitAnchor : MonoBehaviour
doc: The object AutoPortraitBinder aims its camera at (it looks for a child called "HeadAnchor"). Always sits on the head bone and always faces the way the fighter faces, flat on the ground, so every character model frames the same way no matter how its rig/bones are oriented. 

### Fighters/ProgressionRules.cs (10KB) ns=Fighters
types: class LevelUpResult; class ProgressionRules
doc: XP, levels and stat growth in one place. All numbers here are PROPOSALS: tune freely. - XP reward = BaseXp x enemy tier x level difference x (player EDUCATION bonus) - Each level-up: +1 to one random stat below the cap 

### Fighters/SkillDefinition.cs (15KB) ns=Fighters
types: enum SkillTrigger; enum SkillCondition; enum SkillTarget; class SkillDefinition : ScriptableObject; struct ArchetypeSkill; class SkillTags; class SkillRules
CreateAssetMenu: fileName = "Skill", menuName = "Kaiju/Skill"
doc: WHEN a skill does something.

### Fighters/SkillIconLibrary.cs (2KB) ns=Fighters
types: class SkillIconLibrary : ScriptableObject; class Entry
CreateAssetMenu: fileName = "SkillIcons", menuName = "Kaiju/Skill Icon Library"
doc: The icon of every skill, by skill name (e.g. "Fleshless"). One asset for the whole game; skills that are the same on several archetypes share one entry, so they share one icon. Every icon is a Sprite field: change any of them in the Inspector, no code. Nothing reads this yet - the talent pages will 

### Fighters/SkillPopup.cs (3KB) ns=Fighters
types: class SkillPopup : MonoBehaviour
doc: The little "Blood Rage!" text (and the skill's icon) that floats up above a fighter when a skill goes off. Built in code, billboarded to the camera, sized from the fighter's body height so it reads at table scale. SkillRunner decides how often. 

### Fighters/SkillRunner.cs (37KB) ns=Fighters
types: class SkillRunner : MonoBehaviour; class Slot; class Dot; class External; struct Mods; struct StatusInfo
doc: Runs a fighter's skills in a fight. Put on every spawned fighter by FighterIdentity (it may have no skills at all: then nothing happens). FighterBrain asks it for the numbers (damage, speed, dodge ...) and tells it what just happened (a hit, a dodge, a kill ...). Every skill keeps its own cooldown, 

### Fighters/StatRules.cs (1KB) ns=Fighters
types: class StatRules
doc: The tuning sheet: how stats turn into gameplay numbers. Change numbers here, nowhere else. Already handled elsewhere (CharacterStats / DamageCalculator): MIGHT   -> +5% melee damage per point INSIGHT -> crit chance and crit multiplier LUCK    -> crit chance (hidden) EGO and EDUCATION have no effect 

### Fighters/StatSheet.cs (5KB) ns=Fighters
types: class StatSheet; struct Sheet
doc: What a fighter's four stats (and class) turn into: the numbers on the Hero pages of the Book. One function, so the page can show what a point WOULD do before it is spent. Where the fights already have a formula it is used here (CombatTuning for dodge, speed and poise, StatRules for health, Archetype

### Fighters/TalentRules.cs (4KB) ns=Fighters
types: class TalentRules
doc: The rules of the talent pages. Every skill of an archetype is a node: a skill you do not have costs LearnCost talent points to learn (innate skills are free); every skill can then be upgraded once more, up to MaxRank. A higher rank makes the skill's numbers bigger. Change numbers here, nowhere else.

### Fighters/TalentText.cs (16KB) ns=Fighters
types: class TalentText; class Part
doc: The real numbers of a skill at a given talent rank, for the Talent pages. Reads the SkillDefinition and TalentRules.RankMultiplier, so it always matches what SkillRunner does in a fight. Only the numbers SkillRunner scales by rank change; chances, cooldowns, durations, thresholds and uses stay the s

### Game/AutoTeamFromLayer.cs (0KB) ns=-
types: 
doc: using UnityEngine; using Combat;  namespace Game

### Game/BookStage.cs (104KB) ns=Game
types: class BookStage : MonoBehaviour; enum Section; enum Kind; struct Spec; enum Press
doc: The AR Book on the table (a stage, like the roster and the tombstone). It draws each page prefab (Fighter, Index, Grave, Text, WeaponPicture, WeaponInfo, Blank) into a texture, hands the textures to the EndlessBook as page materials, then opens the book. Layout lives in the prefabs; size and facing 

### Game/BookTexts.cs (9KB) ns=Game
types: class BookTextEntry; class BookTextPage; class BookTexts
doc: One heading with a paragraph under it (a stat, a rule...).

### Game/BossIntro.cs (31KB) ns=Game
types: class BossIntro : MonoBehaviour; class Label
doc: The little film before a boss fight: a portal opens, the boss walks out, the picture zooms in on it, the boss name smashes onto the screen (red, black outline), then "BOSS!" smashes in (dark purple) while the boss roars. Then the fight starts.  The phone's camera cannot be moved (it IS the phone), s

### Game/CameraPermissionGate.cs (4KB) ns=Game
types: class CameraPermissionGate : MonoBehaviour
doc: Makes sure the phone's camera permission is asked for as soon as the game starts, BEFORE the AR scene needs it, and if the player has refused it for good, shows a clear message with a button that opens this app's settings page. Creates itself (no scene setup). Does nothing in the Editor and on non-A

### Game/CodexPresenter.cs (7KB) ns=Game
types: enum CodexRowState; struct CodexRow; class CodexPageModel; class CodexPresenter
doc: Everything a Codex spread shows, already decided. CodexSpreadView only draws this; it knows no rules.

### Game/CodexSpreadView.cs (12KB) ns=Game
types: class CodexSpreadView
doc: The two Codex pages of one archetype in the Book. It only DRAWS a CodexPageModel (made by CodexPresenter): it knows nothing about discovery, lore or modifiers. Left page: name, class, portrait, where you meet it, how often. Right page: the lore and the bonuses and penalties. An archetype that is not

### Game/DeathLegacy.cs (12KB) ns=Game
types: enum LegacyKind; enum LegacyTrigger; class LegacyContext; class LegacyRule; class DeathLegacy
doc: When a Title rule is looked at.

### Game/DeviceDebugOverlay.cs (6KB) ns=Game
types: class DeviceDebugOverlay : MonoBehaviour
doc: Small on-screen readout for device testing: input devices, last tap, what the EventSystem and our own hit-test find under it, game state and the last few errors. Turned on/off by GameController.deviceDebugOverlay. 

### Game/FallenFighter.cs (11KB) ns=Game
types: enum Pronoun; enum FallenKind; class FallenFighter
doc: The memorial of ONE hero (all his deaths). Stored in the save file and shown on the graveyard pages of the Book (two pages, plus two more for the chronicle of a hero who fell more than once). The top-level fields (level, killer, mode ...) describe the LATEST death; every death, with its frozen texts

### Game/FighterBust.cs (11KB) ns=Game
types: class FighterBust
doc: Takes a head-and-shoulders picture of a fighter model for the Codex pages of the Book, the same way WeaponSnapshot does for the Armoury: the model is copied far below the table (so nothing else is in the picture), stripped of every script, collider and animator (so nothing runs), drawn flat by a tem

### Game/FighterPageView.cs (3KB) ns=Game
types: class FighterPageView : MonoBehaviour
doc: The "current fighter" page of the Book. All layout lives in the FighterPage prefab (open it and edit); this script only fills in the words and bars. Drawn to a texture by BookStage. 

### Game/GameAudio.cs (11KB) ns=Game
types: class GameAudio : MonoBehaviour; class StyledSource
doc: Background music + every sound effect goes through here, so the two Settings sliders (Music, Effects) control all of it. Put one on the GameController prefab (Tools > Kaiju > Audio > Set Up Audio does it). If none exists the first sound effect makes a silent stand-in, so effects always work. Slider 

### Game/GameController.Shop.cs (22KB) ns=Game
types: class GameController
doc: The shop's connection to the game loop (GameController is a partial class so this lives in its own file): - the Shop button on the hub and the Resurrect button on the fighter selection screen (ShopUI shows them), - the "prepare for battle" window between picking a fight and the fight (only when the 

### Game/GameController.cs (62KB) ns=Game
types: enum GameState; class GameController : MonoBehaviour; enum DebugOutcome; enum ArenaFloor
doc: The game loop:  Title -> (place on table) -> Roster (pick 1 of 3) -> Hub -> Fight Schedule (pick 1 of 3, three times, then a finale) -> Fight -> Result -> Hub / Roster. Put on one object in the scene (Tools > Kaiju > Game > Setup Game Flow does this). 

### Game/GameUI.cs (54KB) ns=Game
types: class GameUI : MonoBehaviour
doc: All menu screens, built in code (no scene editing). Screen-space overlay, portrait layout designed at 1080x1920 and scaled. Positions are given as fractions of the (safe-area) screen. 

### Game/GameUIBookTabs.cs (3KB) ns=Game
types: class GameUI
doc: The four tabs under the open Book (Index, Memoria Dies, Stats, Armoury). Part of GameUI (a partial class). Built by AddBookTabs (Tools > Kaiju > Book > Set Up Index, Stats and Armoury puts them into the GameUI prefab, where you can restyle them) and as a run-time fallback. 

### Game/GameUIDebug.cs (1KB) ns=Game
types: class GameUI

### Game/GameUIEndMatch.cs (1KB) ns=Game
types: class GameUI
doc: The "End match" button at the bottom of the screen: shown while a fight goes on after the hero has fallen (Last Hero Standing), so you can keep watching or skip to the result. Built in code the first time it is needed. 

### Game/GameUIPlaceHint.cs (0KB) ns=Game
types: class GameUI

### Game/GameUIRosterToggle.cs (3KB) ns=Game
types: class GameUI
doc: The Roster button at the bottom of the fighter selection screen: it swaps the circle between the new recruits and the waiting heroes of your roster, and then reads "Pick new hero" to swap back. Hidden while a fighter's card is open (Back sits there). Built in code under the roster panel the first ti

### Game/GameUISchedule.cs (11KB) ns=Game
types: class GameUI
doc: The fight schedule screen of the menus ("pick one of 3"). This is the second half of GameUI (a partial class), kept in its own file so GameUI.cs does not grow even more. Everything is built by AddScheduleUi (Tools > Kaiju > Schedule > Set Up Fight Schedule puts it into the GameUI prefab, where you c

### Game/GraveLedger.cs (2KB) ns=Game
types: class GraveLedger
doc: Keeps the graveyard of the save file in order: ONE memorial per hero. It runs on every load and every save (SaveSystem), so nothing else has to remember it: - an old grave (made before the death history existed) gets its history record, with the epitaph, legend and epithet frozen as the pages used t

### Game/GravePageView.cs (2KB) ns=Game
types: class GravePageView : MonoBehaviour
doc: A graveyard page of the Book: one fallen fighter (or the "nobody has fallen yet" message). All layout lives in the GravePage prefab; this script only fills in the words. 

### Game/GraveSpreadView.cs (39KB) ns=Game
types: class RosterHeroModel; struct Talent; class GraveSpreadView; class GraveText
doc: What one Roster spread shows: a living hero of the roster. Made by GameController (it knows the archetypes and the graves).

### Game/HeroSpreadView.cs (15KB) ns=Game
types: class HeroPageModel; struct Row; class HeroSpreadView
doc: Everything the two Hero pages show. Made by HeroPageModel.Build; HeroSpreadView only draws it.

### Game/IndexPageView.cs (1KB) ns=Game
types: class IndexPageView : MonoBehaviour
doc: The Index page of the Book (right page of the first spread): a title and a list of sections with their page numbers. All layout lives in the IndexPage prefab; this script only fills in the words. Drawn to a texture by BookStage. 

### Game/RosterCampLoop.cs (1KB) ns=Game
types: class RosterCampLoop : MonoBehaviour
doc: Keeps a roster hero at the camp busy: repeats their activity clip (with a short rest between repeats if the clip does not loop by itself), or plays it once and holds the last pose (lying down). Starts at a random point so two heroes never move in step. Added by RosterStage; it plays no sounds. 

### Game/RosterStage.cs (28KB) ns=Game
types: class RosterStage : MonoBehaviour; class Slot; class CampActivity
doc: The table-top display: a floor disc plus "puppet" fighters that only stand and idle. Used for the 3-fighter selection (ShowCandidates) and for the hub (ShowSingle). On the selection screen the waiting heroes of the roster pass the time at the camp spots around the edge (ShowRosterCamp); the Roster b

### Game/RunPlanner.cs (8KB) ns=Game
types: class RunPlanner
doc: Rolls the cards for the fight schedule and rates how dangerous they are. No Unity types here on purpose (plain C#), so it is easy to reason about and to test. 

### Game/RunState.cs (1KB) ns=Game
types: class FightCard; class RunState
doc: One choice on the fight schedule screen: a fight type against a specific opponent. The opponent is rolled when the card is made and saved with it, so closing the game never re-rolls your choices. 

### Game/SaveSystem.cs (2KB) ns=Game
types: class SaveData; class SaveSystem
doc: One JSON file in Application.persistentDataPath.

### Game/StageMaterials.cs (1KB) ns=Game
types: class StageMaterials
doc: Materials for the runtime-built props (roster floor, tombstone). Unity's default primitive material does not exist in an Android build (it renders magenta), so we copy a real URP material that the scene references. GameController.stageMaterial is assigned by Tools > Kaiju > Game > Create Stage Mater

### Game/StartupErrorCapture.cs (3KB) ns=Game
types: class StartupErrorCapture; class StartupWatch : MonoBehaviour
doc: Collects every error and exception from the very first moment the app runs (before any of our scripts have started), so the yellow device readout can show errors from the start-up too. If the readout itself never appears (because the game controller failed to start) a small red box with the errors i

### Game/StudioIntroController.cs (2KB) ns=-
types: class StudioIntroController : MonoBehaviour

### Game/TalentSpreadView.cs (13KB) ns=Game
types: class TalentPageModel; class Node; class TalentSpreadView
doc: Everything the two Talent pages show. Made by TalentPageModel.Build; TalentSpreadView only draws it.

### Game/TextPageView.cs (1KB) ns=Game
types: class TextPageView : MonoBehaviour
doc: A page of explanation text in the Book (the Stats pages): a title and up to three headings with a paragraph each. All layout lives in the TextPage prefab; this script only fills in the words. Drawn to a texture by BookStage. 

### Game/TombstoneStage.cs (2KB) ns=Game
types: class TombstoneStage : MonoBehaviour
doc: The tombstone shown when your fighter dies. Everything visual lives in the TombstoneStage prefab (shapes, materials, text positions and sizes). This script only fills in the words and plays the rise. 

### Game/UiGuard.cs (0KB) ns=Game
types: class UiGuard
doc: Lets world taps (placing, picking fighters) ignore taps that landed on a UI button.

### Game/WeaponInfoPageView.cs (12KB) ns=Game
types: class WeaponInfoPageView : MonoBehaviour
doc: Right page of an Armoury spread: name, kind of weapon, Damage / Reach bars (a Block bar for shields), a row of quality buttons (Low / Normal / Magical / Legendary) that show the same weapon at each quality, and the description. The page layout lives in the WeaponInfoPage prefab; the quality buttons 

### Game/WeaponPicturePageView.cs (0KB) ns=Game
types: class WeaponPicturePageView : MonoBehaviour
doc: Left page of an Armoury spread: the weapon seen from the side, flat on the page, with its name. All layout lives in the WeaponPicturePage prefab. The picture is drawn by WeaponSnapshot (a side view of the model). 

### Game/WeaponSnapshot.cs (10KB) ns=Game
types: class WeaponSnapshot
doc: Takes a flat, side-view picture of a weapon for the Armoury pages of the Book. The weapon's model is put far away from everything (so no other object or light affects it), turned so its longest side points up and you look at its broad side, drawn flat (no lighting) by a temporary camera, and copied 

### Game/ArShop/ArShopKeeper.cs (13KB) ns=Game
types: class ArShopKeeper : MonoBehaviour
doc: Murray, the skeleton behind the counter. He is one of your own fighter models (Skeleton_Minion by default), turned into a puppet: no AI, no weapon, he just idles. On top of the idle he can - play the Cheer and Pickup clips your fighters already have (through FighterAnimation, when an Animation Pack 

### Game/ArShop/ArShopSession.cs (6KB) ns=Game
types: class ArShopSession : MonoBehaviour
doc: One visit to the AR shop. It puts the stall on the table, opens the screen part (ShopUI: Leave, Gold, the sheet about the selected scroll), and passes events between the two and the shopkeeper: tap a scroll  -> the sheet shows it, the shopkeeper comments quality chip  -> the stall selects that quali

### Game/ArShop/ArShopStage.cs (26KB) ns=Game
types: class ArShopStage : MonoBehaviour; class Scroll
doc: The AR shop on the table: a counter, a shelf of scrolls, the skeleton shopkeeper and a till.  Two ways to get one: 1. A prefab built by Tools > Kaiju > Shop > Set Up AR Shop from your KayKit dungeon models. It has this component on its root plus a few marker objects (the keeper's spot, one anchor pe

### Game/ArShop/ShopBubble.cs (8KB) ns=Game
types: class ShopBubble : MonoBehaviour
doc: A small speech bubble that floats over the shopkeeper's head and always faces the camera. Built in code (a world-space canvas with a rounded box made at run time, so it needs no art): the stall asks it to Show a line and it pops up, stays a while and fades. 

### Game/Merchant/MerchantDialogue.cs (12KB) ns=Game
types: enum MerchantEvent; class MerchantDialogue : ScriptableObject; class EventLines
CreateAssetMenu: fileName = "MerchantDialogue", menuName = "Kaiju/Merchant Dialogue"
doc: Everything a merchant can react to. Both shops (the 2D window and the AR stall) speak in these events.

### Game/Merchant/MerchantTalk.cs (8KB) ns=Game
types: class MerchantTalk
doc: One visit's worth of conversation: it decides WHAT the merchant says for each thing that happens (the shop opens, the player taps a scroll, buys something, runs out of Gold, leaves ...) and remembers a little (did the player buy anything, has he been here before). It does not draw anything and it do

### Items/WeaponItem.cs (5KB) ns=Items
types: class WeaponItem : MonoBehaviour
doc: A weapon lying in the arena. Fighters find it through WeaponItem.All.

### Items/WeaponPickup.cs (1KB) ns=Items
types: class WeaponPickup : MonoBehaviour

### Items/WeaponSpawner.cs (6KB) ns=Items
types: class WeaponSpawner : MonoBehaviour; struct Entry
doc: Put on the arena root. Spawns a fully random set of weapons: random type (weighted by the table) at random positions. Positions are local to this object, in meters. Fighters start at z = +/-0.5 in KaijuArenaAR, so the default area keeps weapons between them. 

### UI/AutoPortraitBinder.cs (10KB) ns=UI
types: class AutoPortraitBinder : MonoBehaviour
doc: Show this fighter (and only this one). Used by the fight HUD, which has one portrait per fighter.

### UI/BattleUIManager.cs (12KB) ns=UI
types: class BattleUIManager : MonoBehaviour; class Slot
doc: The fight HUD: one portrait with a health bar per fighter. 1 against 1:   hero top left, opponent top right (as before). Team fights:   your team in a column on the left (you on top, teammates under you, a bit smaller), the other team in a column on the right. Last Hero Standing (everyone against ev

### UI/DebugBattleHUD.cs (0KB) ns=UI
types: class DebugBattleHUD : MonoBehaviour

### UI/HealthBarBinder.cs (1KB) ns=UI
types: class HealthBarBinder : MonoBehaviour

### UI/HealthManager.cs (0KB) ns=UI
types: class HealthManager : MonoBehaviour

### UI/StatusStrip.cs (8KB) ns=UI
types: class StatusStrip : MonoBehaviour; enum Placement; class Icon
doc: The buff / debuff icons next to a fight portrait (made by BattleUIManager, one per portrait). Upper row: buffs (War Cry, a stacked Momentum, a shield ...). Lower row: debuffs (burning, slowed, borrowed time ...). Each icon is the skill's icon with a frame (gold = buff, red = debuff), a small countdo

### Weaponry/AttackVariantPicker.cs (3KB) ns=Weaponary
types: enum VariantMode; class AttackVariantPicker : MonoBehaviour
doc: AttackVariantPicker: adds "Unarmed-until-pickup" support

### Weaponry/LoadoutPool.cs (15KB) ns=Weaponary
types: class LoadoutPool : ScriptableObject; class Part
CreateAssetMenu: fileName = "LoadoutPool", menuName = "Kaiju/Loadout Pool"
doc: A pool of weapon parts that are combined at random into loadouts: any one-hand weapon in the main hand, and in the other hand a shield, a second one-hand weapon (dual wield) or a book; or a two-hand weapon on its own. The arena's weapon spawner asks this pool for what to put on the floor. Filled by 

### Weaponry/OnEquip_ApplyAnimations.cs (0KB) ns=Weaponary
types: class OnEquip_ApplyAnimations : MonoBehaviour

### Weaponry/QualityAura.cs (10KB) ns=Weaponary
types: class QualityAura : MonoBehaviour
doc: The glow / sparkle around a Magical or Legendary weapon. Sits on the root of a reusable effect prefab (made by Tools > Kaiju > Weapons > Set Up Weapon Quality, listed per tier in the WeaponQualityConfig). The prefab is written for a weapon about one unit long: Attach measures the weapon it is put on

### Weaponry/WeaponClass.cs (0KB) ns=Weaponary
types: enum WeaponClass; interface IWeaponClassProvider

### Weaponry/WeaponClassFromPrefabName.cs (0KB) ns=Weaponary
types: class WeaponClassFromPrefabName : MonoBehaviour, IWeaponClassProvider

### Weaponry/WeaponClassFromWeaponBase.cs (0KB) ns=Weaponary
types: class WeaponClassFromWeaponBase : MonoBehaviour, IWeaponClassProvider

### Weaponry/WeaponDamage.cs (0KB) ns=Weaponary
types: class WeaponDamage : MonoBehaviour

### Weaponry/WeaponDefinition.cs (3KB) ns=Weaponary
types: class WeaponDefinition : ScriptableObject
CreateAssetMenu: fileName = "NewWeapon", menuName = "Kaiju/Weapon Definition"
doc: One weapon type. Owns its model, damage, reach and its own list of attack animations. Create via: Assets > Create > Kaiju > Weapon Definition (or use Tools > Kaiju > Weapons > Setup). 

### Weaponry/WeaponEquipResolver.cs (2KB) ns=Weaponary
types: class WeaponEquipResolver : MonoBehaviour

### Weaponry/WeaponHolder.cs (14KB) ns=Weaponary
types: class WeaponHolder : MonoBehaviour
doc: Lives on a fighter. Holds the equipped weapon: attaches the model to the hand, swaps the attack animation per attack, sets reach, and exposes damage via WeaponDamage. 

### Weaponry/WeaponPlacements.cs (11KB) ns=Weaponary
types: class WeaponPlacements; struct Place
doc: Where every weapon sits in the hand: position and rotation relative to the hand socket (handslot.r / handslot.l), by prefab name. Read from the Barbarian prefab where each weapon was placed by hand (the groups 1h.R, 2H.R, 2H.Mage.R, Fist.R and 1H.L, 1H.Mage.L, OffHand.L, Magic.OffHand.L, Shield.L, F

### Weaponry/WeaponQuality.cs (1KB) ns=Weaponary
types: enum WeaponQuality; enum QualityRole; enum AffixKind; struct WeaponAffix; class WeaponRoll
doc: How good ONE spawned piece of equipment is. (Fighters have their own, separate tiers: FighterTier.)

### Weaponry/WeaponQualityConfig.cs (9KB) ns=Weaponary
types: class WeaponQualityConfig : ScriptableObject; class Tier
CreateAssetMenu: fileName = "WeaponQualityConfig", menuName = "Kaiju/Weapon Quality Config"
doc: Every number and look of the weapon qualities in one asset (Assets/Resources/WeaponQualityConfig.asset, made by Tools > Kaiju > Weapons > Set Up Weapon Quality): chance to spawn, damage and defence multipliers, colours and the effect prefab of each tier. Without the asset the built-in defaults below

