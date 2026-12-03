# Murray, Merchant of Questionable Morality

Original character in the ARena / Sovereign universe (personality archetype inspired by a talking-skull merchant; not a copy).
A Skeleton Minion with enormous delusions of grandeur: claims to have been a terrifying undead warlord (no evidence); the merchant job is a
temporary occupation to fund world domination. Theatrical, megalomaniacal, sarcastic, mischievous, obsessed with Gold, comically evil (never
malicious), amused by customers' mortality, extremely proud, occasionally knowledgeable about the old Empire, magic and cultivation.

## Where he appears
- 2D shop: window titled "Murray"; strip under the tabs with portrait, name, title, typed-out dialogue box.
- AR shop: Skeleton Minion behind the stall; same lines in the speech bubble.
- Hub: toast when a hero is resurrected; hero-lost line on the next shop visit.
- Codex: "Murray, the Magnificent" (Murray2), a character entry after the fighter classes. Shown as ??? until the shop has been opened once.

## Codex entry: Murray, the Magnificent
Lore: According to Murray, he is an ancient and immensely powerful being whose deeds have shaped the course of history. Unfortunately, all known records of
these achievements appear to have been written by Murray himself.
Attributes: Might Classified | Ego Immeasurable | Education Self-proclaimed | Insight Questionable | Gold Never enough
Known weaknesses: Customers who leave without purchasing anything.
Implemented as an ArchetypeDefinition with "Character entry" fields (asset Assets/Data/Archetypes/Murray.asset), no model ids, so no fight touches it.

## Dialogue architecture (Shop3)
- `Game/Merchant/MerchantDialogue.cs`: ScriptableObject DATA (name, title, portrait, modelId, lines per event). Asset: `Assets/Resources/MerchantDialogue.asset`.
- `Game/Merchant/MerchantTalk.cs`: per-visit logic (which line for which event, no immediate repeats, remembers a purchase). No UI, no buying.
- UI only displays: `Economy/ShopUI.Murray.cs` (2D) and `Game/ArShop/ArShopKeeper.cs` (AR).
- Events: ShopOpened, ReturningCustomer, Idle, Browse, Recommend, PurchaseOk, Normal/Magical/LegendaryPurchase, Resurrection/Shielding/Regeneration/Empowerment purchase,
  PermanentUpgradePurchase, HeroQualityUpgradePurchase, InsufficientGold, StackFull, ClosedWithPurchase, ClosedWithoutPurchase, PlayerLosesHero, PlayerResurrectsHero.
- Fill-ins: {item} {quality} {price} {gold}.

## Shop item icons (skill icon packs; pack + contact-sheet number; same icon for all qualities)
Note: the Priest pack's folder is spelled "RPG Prist skill icons" (sic).
Configured now (the 4 scrolls plus the 5 tomes, see shop-status.md):
- Scroll of Resurrection: Priest 26
- Scroll of Shielding: Paladin 29
- Scroll of Empowerment: Buff 1
- Scroll of Regeneration: Buff 8
- Tome of Might: Buff 40 | Ego: Buff 21 | Education: Priest 38 | Insight: Buff 43 | Enlightenment: Paladin 49

Reference for future items (NOT configured):
- Bloodlust: Blood mage 3 | Swiftness: Buff 22 | Evasion: Buff 27 | Death's Defiance: Paladin 43
- Tome of Mastery: Buff 39
- Scroll of Rebirth: Priest 47 | Scroll of Rediscovery: Priest 37 | Scroll of Ascension and Scroll of Experience: Buff 12
- Scroll of Understanding: Buff 39 | Scroll of Fortune: Buff 25 | Forgotten Manuscript: Blood mage 40 | Martial Records: Paladin 28

## Status
Shop3 and Murray2 delivered, not play-tested (no Unity in the authoring environment).
