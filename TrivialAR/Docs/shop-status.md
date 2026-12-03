# ARena: Hero Legends: Shop status (2026-12-01)

Supersedes the "Built now" table and "Status" line of shop-catalogue.md. Everything below was written without Unity. All packages up to ArHeight1 are now installed and compile (checked in Editor.log, 2026-12-01); none is play-tested yet.

## Install chain (each package replaces files of the earlier ones)
Shop3 (Murray + both shops) > Murray2 (Codex page, icon fixes) > Items1 (lore/effect/Murray texts, Books category) > Fix1 (no icon tags on the AR shelf, log spam) > Drops1 (drops, finale pay) > Tomes1 (bigger Murray, Legendary Resurrection, stat tomes) > Portrait1 (Murray portrait framing) > Revive1 (death history) > ArHeight1 (AR height trim).

## Items built (9)
| Item | Icon | Qualities | Price | Notes |
|---|---|---|---|---|
| Scroll of Shielding | Paladin 29 | Normal / Magical / Legendary: 25 / 50 / 75 % less damage | 200 / 600 / 1800 | one fight |
| Scroll of Empowerment | Buff 1 | +15 / 30 / 45 % damage | 200 / 600 / 1800 | one fight |
| Scroll of Regeneration | Buff 8 | 5 / 10 / 15 % max HP per second | 250 / 750 / 2200 | one fight |
| Scroll of Resurrection | Priest 26 | LEGENDARY only | 10,000 | used on the fighter selection screen; a Normal one already owned still works |
| Tome of Might | Buff 40 | single quality | 500 | +1 Might |
| Tome of Ego | Buff 21 | single | 500 | +1 Ego |
| Tome of Education | Priest 38 | single | 500 | +1 Education |
| Tome of Insight | Buff 43 | single | 500 | +1 Insight |
| Tome of Enlightenment | Paladin 49 | single | 1000 | +1 talent point (also counts in talentPointsEarned) |

Not built: Tome of Mastery (needs a weapon-proficiency picker), all other catalogue items.

## Reading tomes
- Owned tab > Read (2D shop), or the Read (n) button on the AR sheet of an owned book. Asks "Read it? Might 5 > 6", uses the book up, saves the hero (GameController.OnShopHeroChanged).
- Stat at ProgressionRules.StatCap (15): Read is greyed, the tap says why, nothing is used up.
- Code: Economy/TomeEffects.cs; item field `stat` (TomeStat) on ShopItemDefinition; setup tool Tools > Kaiju > Shop > Set Up Tomes (then Remake Murray Portrait).

## Drops (per defeated opponent in a won fight; ShopConfig asset)
- 20 % chance of an item (any item that is for sale), 20 % chance of a purse of Gold (50-150 % of that opponent's normal Gold value).
- Item weights: ordinary 10, stat tomes 4, Enlightenment 1.5, Scroll of Resurrection 0.5 (rarest). Quality roll 65 / 25 / 10 among the qualities an item is sold in.
- Finale (Boss, Group Death Match, Last Hero Standing) pays a flat 500 Gold for a win (half if the hero fell but the team won); a loss keeps the old formula.

## Murray's strip (2D shop)
- Strip 330 high, portrait 292 x 292, name 56 pt, his line 40 pt (shrinks to 26 for very long lines). Portrait render: head, shoulders and chest, idle pose (Portrait1: MurraySetup.cs, camera further back, head room); remake with Tools > Kaiju > Shop > Remake Murray Portrait.
- Shop window 1840 high; tabs Scrolls / Books / Owned.

## Open
Tome of Mastery, the other catalogue items, release build prep, achievements, Tiefling stand-in, Talent page polish, ranged weapons/spells. From the 2026-12-01 video review: AR speech bubble runs off the right edge and covers the Gold readout; books look like scrolls on the AR shelf; Settings screen shows hub elements through it; AR book appears sideways. Gold was 0 in the video, so buying/reading tomes is still untested.
