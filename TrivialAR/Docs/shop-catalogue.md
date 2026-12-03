# ARena: Hero Legends: Shop Catalogue (planned)

Source: the user's design notes (2026-11-30). 27 items (19 scrolls, 8 books). Prices other than the 10,000 Gold resurrection scroll are PROVISIONAL.
Our own numbers win over the notes where they differ: Scroll of Regeneration keeps the game's current (stronger) values.
Do not build an effect until the system it needs exists. Items whose effect is not built are made with "Shop Availability" OFF.
NOTE: what is actually built (9 items) is in shop-status.md. The "Built now" table below is the old 4-item state.

## Rules for every item
- Currency is Gold. All qualities of an item share one icon (pack + number from the skill icon contact sheets; the Priest pack folder is spelled "Prist").
- Quality shows in name colour, slot/icon border and (AR) the weapon quality aura. Normal: original look; Magical: subtle blue aura; Legendary: golden aura.
- THREE texts per item, kept apart: Lore (what it is, factual), Effect (what it does and how long, plain), Murray (3+ comments, his opinion). Murray never replaces the real description.
- 2D and AR shops use the same item assets. 2D: Murray comments when an item is selected. AR: he turns to the item and says it in the bubble.
- Inventory stacking vs effect stacking are separate: owning 20 Shielding scrolls is fine, activating 20 at once is not.
- AR visuals: two base models (scroll, book) differentiated by material/symbol/ribbon/seal. Combat scrolls: rolled parchment, coloured wax seals. Resurrection: black parchment, dark ribbon, golden seal. Advancement: ornate Imperial parchment. Experience: plain parchment, blue/purple ribbons. Weapon scrolls: martial insignia. Attribute tomes: coloured leather. Forgotten Manuscript: old, worn, damaged. Martial Records: reinforced leather military journal.
- Item data fields (built in Items1): id, name, Scroll/Book category, group, quality variants, lore, effect text, Murray comments, icon, AR prefab, price, effect kind, magnitude, duration, target, stackable, effect stackable, usage requirement, shop availability.

## Built at the time of the original note (4)
| Item | Icon | Qualities / strength | Price (ours) | Lasts |
|---|---|---|---|---|
| Scroll of Shielding | Paladin 29 | 25 / 50 / 75 % less damage | 200 / 600 / 1800 | one fight |
| Scroll of Empowerment | Buff 1 | +15 / 30 / 45 % damage | 200 / 600 / 1800 | one fight |
| Scroll of Regeneration | Buff 8 | 5 / 10 / 15 % max HP per second (OURS, not the notes' 0.5/1/1.5) | 250 / 750 / 2200 | one fight |
| Scroll of Resurrection | Priest 26 | Legendary now | 10,000 | instant, on a fallen hero |

## 1. Combat scrolls (one fight unless stated; Normal / Magical / Legendary)
- Scroll of Bloodlust: Blood mage 3. Life steal 5 / 10 / 15 %. 150 / 450 / 1000. Only against valid living targets, respecting immunities. Lore: borrowed from Blood magic, replenish vitality from victims. Murray: "Why bring your own vitality when your opponent has plenty to spare?"
- Scroll of Swiftness: Buff 22. +10 / 20 / 30 % movement AND attack speed. 100 / 300 / 750. Lore: inspired by martial movement techniques, lightens movements. Murray: "Perfect for running towards glory. Or away from it. I don't judge paying customers."
- Scroll of Evasion: Buff 27. +5 / 10 / 15 percentage points dodge. 100 / 300 / 750. Lore: heightens awareness and reflexes. Murray: "The finest defensive technique ever conceived: being somewhere else."
- Scroll of Death's Defiance: Paladin 43. Survive fatal damage once, recover 10 / 25 / 50 % max HP. 500 / 1500 / 3500. Consumed when combat begins even if it never triggers. Lore: temporarily anchors the bearer's essence to their form. Murray: "Cheating death? How terribly rude. Fortunately, I sell the means to do precisely that."

## 2. Attribute tomes (books, permanent, per fighter, single quality)
- Tome of Might: Buff 40, +1 Might, 500. Murray: "Muscles. A rather overrated invention, if you ask me." (Lore: physical cultivation techniques, endurance, discipline.) BUILT.
- Tome of Ego: Buff 21, +1 Ego, 500. Murray: "I wrote several chapters of this myself. As the foremost authority on greatness, naturally." (Lore: philosophy of willpower, determination, conviction.) BUILT.
- Tome of Education: Priest 38, +1 Education, 500. Murray: "Knowledge is power! Unlike ignorance, however, knowledge costs money." (Lore: preserved teachings of the Empire's academies.) BUILT.
- Tome of Insight: Buff 43, +1 Insight, 500. Murray: "Perhaps now you'll finally recognise the magnificence standing before you." (Lore: meditative exercises sharpening perception.) BUILT.
- Tome of Mastery: Buff 39, +1 selected weapon proficiency, 250. Player picks the proficiency before consuming. Murray: "All the benefits of years of training, without the embarrassing injuries." NOT BUILT (needs a picker).
- Tome of Enlightenment: Paladin 49, +1 talent point, 1000. Murray: "Enlightenment! I achieved it centuries ago. Nobody seems willing to acknowledge that." BUILT.
- All respect existing progression caps.

## 3. Restoration and advancement scrolls
- Scroll of Resurrection: Priest 26, 10,000, Legendary. Target: fallen hero from Memento Mori. Keeps level, attributes, talents, titles, quality, proficiencies; death stays recorded. Murray: "Death is temporary. Business is eternal!" / "Death is a temporary inconvenience. Poverty, however, is considerably more difficult to cure!"
- Scroll of Rebirth: Priest 47, Normal, 750. Refunds spent level-up attribute points only (not natural attributes, not tome improvements). Murray: "Made some questionable life decisions, have we? Fortunately, regret is a profitable business."
- Scroll of Rediscovery: Priest 37, Normal, 750. Refunds allocated talent points; innate archetype abilities unaffected. Murray: "Decided your previous talents were utterly useless? How wonderfully self-aware of you."
- Scroll of Ascension: Buff 12. Raises fighter quality one tier, permanently; scroll quality = upgrade step: Normal 2500 (Pathetic to Normal), Magical 5000 (Normal to High Quality), Legendary 10,000 (High Quality to Elite). Grants extra attribute points for the new tier without rerolling stats. Murray: "Nature made a mistake when it created you. Fortunately, I offer corrections."

## 4. Experience and resource scrolls (last a SET of three fights)
- Scroll of Experience: Buff 12 (shares the icon with Ascension). +25 / 50 / 100 % XP. 75 / 200 / 500. Murray: "Growing stronger through actual experience? How terribly inefficient."
- Scroll of Understanding: Buff 39 (shares with Tome of Mastery). +25 / 50 / 100 % weapon proficiency gain. 75 / 200 / 500. Murray: "Try holding the pointy end away from yourself. That's usually an excellent start."
- Scroll of Fortune: Buff 25. +25 / 50 / 100 % Gold earned. Price to be balanced against combat rewards (must pay for itself). Murray: "Spend Gold to acquire Gold! A magnificent economic principle, particularly when I'm involved."

## 5. Knowledge books (belong to the PLAYER's Codex, not a fighter)
- Forgotten Manuscript: Blood mage 40. Reveals 1 / 2 / 4 lore fragments of a chosen discovered archetype with incomplete lore; never wastes on known words. 100 / 250 / 500. Murray: "Ancient knowledge! Some of it might even be accurate."
- Martial Records: Paladin 28. Reveals 1 / 2 / 3 archetype modifiers; the archetype's lore must be fully discovered. 150 / 350 / 750. Murray: "Know your enemy, they say. Personally, I prefer knowing their financial situation."

## 6. Weapon scrolls (interact with weapon spawning; enemies may pick the weapon up too)
- Scroll of Armament: Swordsman 30, Normal, 100. One additional weapon spawns in the next encounter. Murray: "More weapons! Surely nothing could possibly go wrong."
- Scroll of Enchantment: Swordsman 42, Magical, 300. At least one Magical weapon spawns. Murray: "A perfectly ordinary weapon, but with significantly more expensive sparkles."
- Scroll of Legends: Swordsman 41, Legendary, 1000. At least one Legendary weapon spawns. Murray: "Imagine your opponent picking it up first! A horrifying thought, isn't it?"
- Scroll of Preservation: Swordsman 44, Magical, 250. Keep the wielded weapon (identity and quality) for the next encounter if the fighter survives. Murray: "Getting emotionally attached to your belongings? How very mortal."
- Scroll of Preference: Swordsman 39, Normal, 150. At least one weapon of a chosen category spawns (swords, axes, hammers, daggers, spears). Murray: "A warrior who actually knows what weapon they want? Astonishing!"

## Counts
Scrolls 19 (combat 7, restoration/advancement 4, experience/resource 3, weapon 5), books 8 (attribute 6, knowledge 2). About 53 purchasable variants counting the three Ascension steps.

## Icon quick list
Paladin 29 Shielding | Buff 1 Empowerment | Buff 8 Regeneration | Blood mage 3 Bloodlust | Buff 22 Swiftness | Buff 27 Evasion | Paladin 43 Death's Defiance
Buff 40 Might | Buff 21 Ego | Priest 38 Education | Buff 43 Insight | Buff 39 Mastery and Understanding | Paladin 49 Enlightenment
Priest 26 Resurrection | Priest 47 Rebirth | Priest 37 Rediscovery | Buff 12 Ascension and Experience | Buff 25 Fortune
Blood mage 40 Forgotten Manuscript | Paladin 28 Martial Records
Swordsman 30 Armament | 42 Enchantment | 41 Legends | 44 Preservation | 39 Preference
