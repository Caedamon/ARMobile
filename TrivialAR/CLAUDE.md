# ARena: Hero Legends

Android AR auto-battler. Unity 6000.3.28f1, URP, AR Foundation / ARCore 6.3.5, TextMeshPro, KayKit art, EndlessBook asset.
Input System package ONLY (never the legacy Input class).

## Read first
- **Read `PROJECT_MAP.md` (project root) first.** It maps every script, animation clip per rig, model, prop, sound, prefab and editor menu. Search it, then the folder itself, before saying an asset, clip or system does not exist.
Docs/ holds the design notes (shop, Murray, death history, icon map). Read the one that matches the task before changing related code.

## Code layout and rules
- Namespaces: Economy, Game, Fighters, Combat, Weaponary (sic), AR, KaijuTools (editor scripts, in Editor/).
- GameController is a sealed partial class (GameController.Shop.cs = shop part). ShopUI is partial: ShopUI.cs, .Shop.cs, .Murray.cs, .Ar.cs, .Settings.cs, .Resurrect.cs.
- UI is built in code on a 1080x1920 reference canvas with the helpers Img / Txt / FitTxt / Btn / Place / ShopButton. Follow the existing patterns.
- Saves go through SaveSystem. Deaths go through GraveLedger / DeathLegacy; epitaph texts are frozen when written, never regenerated.
- Settings-screen rows follow the pattern in ShopUI.Settings.cs (+ a PlayerPrefs-backed static settings class with a Changed event).
- Editor tools live under Tools > Kaiju and must be safe to run twice. Never overwrite values the designer changed in assets.
- Before editing a file, read its CURRENT version here. Never rebuild from memory or from an old package.
- Before adding a local variable or member, check for name clashes in the same method/class (a past compile error came from this).
- Player-facing text is British English. Murray (shopkeeper) voice: pompous, dry, obsessed with Gold.
- Keep changes small, list the files changed, and say what could not be tested.

## Working notes
- Claude on claude.ai could not compile or run Unity; everything it delivered before this repo was untested. Compile in batch mode or read Editor.log when you can.
- Known harmless warnings: WeaponInfoPageView.attacksFormat unused; "self-intersecting polygon" (book, Druid, Rogue FBX); Rig_* animation import warnings; Unity Version Control plugin message.
- One FBX reports "Rig Error: Required human bone 'RightHand' not found" (Humanoid rig on a model without it): find it and set the Rig to Generic.
