// File: Assets/Scripts/Editor/CharacterAvailabilityCheck.cs
#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Fighters;
using UnityEditor;
using UnityEngine;

// Tools > Kaiju > Expansion > Check Character Availability
//   Reads the real FighterCatalog, ExpansionCharacters and ArchetypeLibrary and checks the purchasable-character rules, as if this were
//   a new account, then as if each archetype alone had been bought (and as if every model were released). It only pretends: nothing is
//   saved, no unlock is changed, no asset is touched. Safe to run any time; the result is one Console message with PASS / FAIL lines.
namespace KaijuTools
{
    public static class CharacterAvailabilityCheck
    {
        const string CatalogPath = "Assets/Data/FighterCatalog.asset";

        [MenuItem("Tools/Kaiju/Expansion/Check Character Availability")]
        public static void Run()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<FighterCatalog>(CatalogPath);
            if (catalog == null) { Debug.LogError("[Availability] No FighterCatalog at " + CatalogPath + "."); return; }
            var reg = catalog.expansion;
            var lib = catalog.archetypes;
            var log = new StringBuilder();
            int fails = 0;
            System.Action<bool, string> check = (ok, what) => { log.AppendLine((ok ? "PASS  " : "FAIL  ") + what); if (!ok) fails++; };

            try
            {
                var purchasable = catalog.models.Where(m => m != null && CharacterAvailability.IsPurchasable(catalog, m.id)).Select(m => m.id).ToList();
                var standard = catalog.models.Where(m => m != null && !CharacterAvailability.IsPurchasable(catalog, m.id)).ToList();
                var offers = reg != null ? reg.offers.Where(o => o != null && !string.IsNullOrEmpty(o.archetypeId)).Select(o => o.archetypeId).Distinct().ToList() : new List<string>();
                log.AppendLine("Purchasable models in the catalog: " + (purchasable.Count == 0 ? "none" : string.Join(", ", purchasable)));
                log.AppendLine("Purchasable archetypes (offers): " + (offers.Count == 0 ? "none" : string.Join(", ", offers)));
                log.AppendLine();

                // ---- a new account: nothing bought (as the models are now, and as if every model were released)
                foreach (bool allReleased in new[] { false, true })
                {
                    CharacterAvailability.UnlockOverride = id => false;
                    CharacterAvailability.ReleasedOverride = allReleased ? (System.Func<ExpansionCharacters.Entry, bool>)(e => true) : null;
                    string tag = allReleased ? " (every model released)" : "";
                    check(!Pool(catalog, FighterPool.Recruit).Any(purchasable.Contains), "New account: no purchasable recruits" + tag);
                    check(!Pool(catalog, FighterPool.Enemy).Any(purchasable.Contains), "New account: no purchasable opponents" + tag);
                    check(!Pool(catalog, FighterPool.Ally).Any(purchasable.Contains), "New account: no purchasable allies" + tag);
                    check(!Pool(catalog, FighterPool.Boss).Any(purchasable.Contains), "New account: no purchasable bosses" + tag);
                }
                var codexNew = CodexList(reg, lib);
                check(codexNew.All(a => !CharacterAvailability.IsPurchasableArchetype(reg, a)), "New account: the Codex lists only base-game archetypes (" + codexNew.Count + ")");

                // ---- standard characters exactly as before (a model is used on a side when it has that side's prefab)
                CharacterAvailability.UnlockOverride = id => false;
                CharacterAvailability.ReleasedOverride = null;
                var oldPlayer = standard.Where(m => m.playerPrefab != null).Select(m => m.id).ToList();
                var oldEnemy = standard.Where(m => m.enemyPrefab != null).Select(m => m.id).ToList();
                check(Same(Pool(catalog, FighterPool.Recruit), oldPlayer), "Standard recruits unchanged (" + oldPlayer.Count + ")");
                check(Same(Pool(catalog, FighterPool.Ally), oldPlayer), "Standard allies unchanged (" + oldPlayer.Count + ")");
                check(Same(Pool(catalog, FighterPool.Enemy), oldEnemy), "Standard opponents unchanged (" + oldEnemy.Count + ")");
                check(Same(Pool(catalog, FighterPool.Boss), oldEnemy), "Standard bosses unchanged (" + oldEnemy.Count + ")");

                // ---- each archetype bought on its own (models as if released, so the result does not depend on today's 'available' ticks)
                CharacterAvailability.ReleasedOverride = e => true;
                foreach (var arch in offers)
                {
                    string bought = arch;
                    CharacterAvailability.UnlockOverride = id => id == bought;
                    var expected = catalog.models.Where(m => m != null && m.playerPrefab != null && CharacterAvailability.IsPurchasable(catalog, m.id)
                                                              && CharacterAvailability.ArchetypeIdOf(catalog, m.id) == bought
                                                              && !CharacterAvailability.IsVariant(catalog, m.id)).Select(m => m.id).ToList();
                    var recruits = Pool(catalog, FighterPool.Recruit).Where(purchasable.Contains).ToList();
                    check(Same(recruits, expected), "Bought " + bought + ": recruitable purchasable models = " + (recruits.Count == 0 ? "none" : string.Join(", ", recruits)));
                    check(!Pool(catalog, FighterPool.Enemy).Any(purchasable.Contains) && !Pool(catalog, FighterPool.Boss).Any(purchasable.Contains), "Bought " + bought + ": still never an opponent or boss");
                    check(!Pool(catalog, FighterPool.Ally).Any(purchasable.Contains), "Bought " + bought + ": still never a random ally");
                    var codex = CodexList(reg, lib).Where(a => CharacterAvailability.IsPurchasableArchetype(reg, a)).Select(a => a.Id).ToList();
                    check(codex.All(id => id == bought), "Bought " + bought + ": Codex gains only " + bought + (codex.Count == 0 ? " (not in the ArchetypeLibrary yet: it joins when a model is made available)" : ""));
                }

                // ---- both Farmers through one purchase
                CharacterAvailability.UnlockOverride = id => id == "Farmer";
                var farmers = Pool(catalog, FighterPool.Recruit);
                check(farmers.Contains("Male_Farmer") && farmers.Contains("Female_Farmer"), "Buying Farmer unlocks both Male_Farmer and Female_Farmer");

                // ---- variant forms are never characters of their own, even with everything bought and released
                CharacterAvailability.UnlockOverride = id => true;
                var everyPool = new HashSet<string>();
                foreach (FighterPool p in System.Enum.GetValues(typeof(FighterPool))) foreach (var id in Pool(catalog, p)) everyPool.Add(id);
                var variants = reg != null ? reg.characters.Where(e => e != null && e.variantOnly).Select(e => e.id).ToList() : new List<string>();
                check(variants.All(v => !everyPool.Contains(v)), "Variant forms never rolled or recruited (" + (variants.Count == 0 ? "none listed" : string.Join(", ", variants)) + ")");

                // ---- a future purchasable character follows the same rules just by being registered
                var tempReg = ScriptableObject.CreateInstance<ExpansionCharacters>();
                var tempCat = ScriptableObject.CreateInstance<FighterCatalog>();
                try
                {
                    var donor = standard.FirstOrDefault(m => m.playerPrefab != null && m.enemyPrefab != null);
                    if (donor == null) log.AppendLine("SKIP  Future character: no standard model with both prefabs to borrow.");
                    else
                    {
                        tempCat.models = new List<FighterCatalog.Model>(catalog.models);
                        tempCat.models.Add(new FighterCatalog.Model { id = "FutureCheck_Model", playerPrefab = donor.playerPrefab, enemyPrefab = donor.enemyPrefab });
                        tempCat.archetypes = lib;
                        tempCat.expansion = tempReg;
                        tempReg.characters.Add(new ExpansionCharacters.Entry { id = "FutureCheck_Model", archetypeId = "FutureCheck", available = true });
                        CharacterAvailability.ReleasedOverride = null;
                        CharacterAvailability.UnlockOverride = id => false;
                        bool locked = !tempCat.ForPool(FighterPool.Recruit).Any(m => m.id == "FutureCheck_Model");
                        bool neverFoe = !tempCat.ForPool(FighterPool.Enemy).Any(m => m.id == "FutureCheck_Model") && !tempCat.ForPool(FighterPool.Boss).Any(m => m.id == "FutureCheck_Model") && !tempCat.ForPool(FighterPool.Ally).Any(m => m.id == "FutureCheck_Model");
                        CharacterAvailability.UnlockOverride = id => id == "FutureCheck";
                        bool recruitable = tempCat.ForPool(FighterPool.Recruit).Any(m => m.id == "FutureCheck_Model");
                        bool stillNoFoe = !tempCat.ForPool(FighterPool.Enemy).Any(m => m.id == "FutureCheck_Model");
                        check(locked && neverFoe && recruitable && stillNoFoe, "A newly registered purchasable character (with both prefabs) follows the same rules");
                    }
                }
                finally
                {
                    Object.DestroyImmediate(tempReg);
                    Object.DestroyImmediate(tempCat);
                }
            }
            finally
            {
                CharacterAvailability.UnlockOverride = null;
                CharacterAvailability.ReleasedOverride = null;
            }

            log.Insert(0, "[Availability] " + (fails == 0 ? "All checks passed." : fails + " check(s) FAILED.") + " (Pretend unlocks only: nothing was saved.)\n");
            if (fails == 0) Debug.Log(log.ToString()); else Debug.LogError(log.ToString());
        }

        static List<string> Pool(FighterCatalog c, FighterPool p) { return c.ForPool(p).Select(m => m.id).ToList(); }

        static bool Same(List<string> a, List<string> b) { return new HashSet<string>(a).SetEquals(b); }

        static List<ArchetypeDefinition> CodexList(ExpansionCharacters reg, ArchetypeLibrary lib)
        {
            var list = new List<ArchetypeDefinition>();
            if (lib == null || lib.entries == null) return list;
            foreach (var a in lib.entries) if (a != null && CharacterAvailability.ShowInCodex(reg, a)) list.Add(a);
            return list;
        }
    }
}
#endif
