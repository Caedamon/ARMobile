# ARena: Hero Legends: death and resurrection history (Revive1, 2026-12-01)

Written without Unity. Installed and compiles (after the GraveSpreadView.cs duplicate-variable fix); NOT yet play-tested.

## Rules (from the design brief)
- Resurrection never deletes or overwrites a hero's grave records. Each hero has a persistent death and resurrection history.
- Per death: level at death, battle number, killer name and archetype, encounter type, epitaph generated at the time, whether he was resurrected afterwards.
- A resurrected hero keeps identity, quality, attributes, level, experience, talents, titles and weapon proficiencies.
- Records and memorial pages show Times fallen and Times resurrected. A living resurrected hero's memorial stays in Memento Mori, marked "Resurrected". A new death is appended to the existing history.
- Special epitaphs and epithets for repeated deaths and resurrections. Epitaphs are stored permanently (new text variations never change old records). Architecture stays open for future resurrection titles and achievements.

## Design
- `Fighters/DeathRecord.cs`: one record per death (number, heroLevel, fights = battle number, winsAtDeath, battlesSurvived, killerName/Archetype/Level/IsBoss/Kind, mode, epitaph, legend, epithet, resurrected, dateUtc).
- `FighterData`: `deathHistory` (List<DeathRecord>), `resurrections`, `titles` (ids), `TimesFallen`, `TimesResurrected`. The history travels with the hero (it is in the snapshot the grave keeps).
- `FallenFighter` = ONE memorial per hero (`heroId` = FighterData.id). Top-level fields describe the latest death; `deaths` lists all of them. `EnsureHistory`, `AbsorbEarlier`, `ViewAt`.
- `GraveLedger.Normalize(save)` runs on every SaveSystem.Load and Save: gives old graves a record with frozen texts, and folds an older memorial of the same hero into the newer one. This is why GameController needed no change (it still adds a new FallenFighter on death).
- `GraveText`: `Epitaph/Legend/Epithet` read the stored text; `Generate*` are the generators; `Freeze/FreezeAt` write them once.
- `Resurrection.Perform`: marks the latest record resurrected, copies the memorial's history onto the hero, keeps the hero id, awards OnResurrection titles.
- `DeathLegacy`: data-driven rules (kind Epithet / Epitaph / Legend / Title, trigger OnDeath / OnResurrection, priority, `when(ctx)`, lines). Add new ones with `DeathLegacy.Register`. Event `TitleEarned` is the hook for achievements.

## Pages
Memorial: RESURRECTED stamp; epithet "The Returned" after the first resurrection. Legacy: rows Times fallen / Times resurrected. Chronicle spread (only if fallen more than once): latest six deaths, three per page. Hero page: Times fallen / resurrected line. BookStage `maxFallenPages` is now a page budget that includes chronicle pages.

## Default special texts
Epithets: Twice-Fallen, Thrice-Fallen, Revenant (4), Unquiet / The Grave's Regular (5+), The Slow Learner (same killer again). Titles: The Returned, Twice-Fallen, Thrice-Fallen, Revenant, Unquiet, Slow Learner.

## Open
Show a hero's full title list somewhere; show Times fallen in the "bring back a hero" window; 3D tombstone unchanged.
