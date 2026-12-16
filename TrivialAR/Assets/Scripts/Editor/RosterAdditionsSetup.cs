#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Combat;
using Fighters;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Weaponary;
using Object = UnityEngine.Object;

// Put in Assets/Scripts/Editor/
// Menu:  Tools > Kaiju > Fighters > Set Up Roster Additions
//
// Brings seven KayKit models that had no fighter into the game, as standard (not purchasable) characters:
//   enemies:            Druid, Knight, Mage, Witch, Robot_Two, CombatMech, Skeleton_Mage
//   also on the player side (recruits and allies): Knight, Mage, Skeleton_Mage
// What it does, in order (every step is logged in the Console under [Roster]):
//  1. Maps humanoid bones Unity's automatic mapping missed (Robot_Two's right hand, inside its cannon arm), then checks each model
//     has a valid humanoid avatar. A model without one is skipped.
//  2. Makes the fighter prefabs in Prefabs/Player and Prefabs/Enemy from the Ninja's (same components and settings, the model's own
//     avatar, hand sockets added where missing, gender set). Player prefabs keep the model's own colours; enemy prefabs use the
//     model's alternative texture where one exists (ExtraTextures), like the other enemy prefabs.
//     Witch and Skeleton_Mage enemies use colours picked by hand; enemy prefabs made before that get them on the next run.
//  3. Adds the models to the FighterCatalog (only fills empty slots).
//  4. Makes one archetype asset per model in Data/Archetypes (lore, Codex class, modifiers, creature tags) and adds it to the
//     ArchetypeLibrary (Codex), next to the other archetypes of the same class.
// It does NOT give the new archetypes skills, base stats or growth multipliers (Tools > Kaiju > Skills > Create Skills and
// Tools > Kaiju > Stats own those). Without them the new fighters use the old universal 120 HP plus their modifiers, and have no
// Talent pages.
// Safe to run twice: an existing prefab, archetype asset or catalog slot is never overwritten, and nothing is deleted.
namespace KaijuTools
{
    public static class RosterAdditionsSetup
    {
        const string CatalogPath = "Assets/Data/FighterCatalog.asset";
        const string LibraryPath = "Assets/Data/ArchetypeLibrary.asset";
        const string ArchetypeFolder = "Assets/Data/Archetypes";
        const string PlayerFolder = "Assets/Prefabs/Player";
        const string EnemyFolder = "Assets/Prefabs/Enemy";
        const string PlayerTemplate = "Assets/Prefabs/Player/Ninja.prefab";
        const string EnemyTemplate = "Assets/Prefabs/Enemy/Ninja.prefab";
        const string Art = "Assets/Art/Characters";
        const string AltMaterialFolder = Art + "/ExtraTextures/Materials";
        static readonly string[] AltSearchFolders = { Art + "/ExtraTextures", Art + "/Undead" };
        static readonly string[] AltSuffixes = { "_alt_A", "_alt", "_B", "_A" };   // first one found wins

        // Enemy colours picked by hand where the automatic search finds none (their textures are named differently).
        static readonly Dictionary<string, string> EnemyMaterial = new Dictionary<string, string>
        {
            { "Witch", "witch_texture_B" },
            { "Skeleton_Mage", "skeleton_texture_B" },
        };

        // Humanoid bones Unity's automatic mapping missed: { human bone, rig bone }. Robot_Two's right hand sits inside its cannon arm.
        static readonly Dictionary<string, string[][]> BoneFixes = new Dictionary<string, string[][]>
        {
            { "Robot_Two", new[] { new[] { "RightHand", "hand.r" }, new[] { "Chest", "chest" } } },
        };

        sealed class Spec
        {
            public string id, name, fbx, lore;
            public bool playable;
            public FighterGender gender;
            public CreatureTag tags;
            public CombatNature nature;
            public ArchetypeModifier[] mods;
        }

        static ArchetypeModifier M(ArchetypeModifierKind k, int p) { return new ArchetypeModifier(k, p); }

        // Lore: Carl's Codex texts (14 Dec). Modifiers: first drafts (points, see ArchetypeRules). Both live in the assets afterwards.
        static readonly Spec[] Specs =
        {
            new Spec { id = "Knight", name = "Knight", fbx = Art + "/Humans/Knight.fbx", playable = true, gender = FighterGender.Either,
                tags = CreatureTag.Living, nature = CombatNature.Physical,
                lore = "Trained in the disciplined arts of warfare, Knights rely on sturdy armour, unwavering resolve and reliable martial techniques. They may lack the raw ferocity of Barbarians, but few opponents can match their endurance in prolonged combat.",
                mods = new[] { M(ArchetypeModifierKind.Health, 1), M(ArchetypeModifierKind.Poise, 1), M(ArchetypeModifierKind.AttackSpeed, -1) } },
            new Spec { id = "Mage", name = "Mage", fbx = Art + "/Humans/Mage.fbx", playable = true, gender = FighterGender.Either,
                tags = CreatureTag.Living, nature = CombatNature.Magical,
                lore = "Years of studying the arcane arts have granted Mages command over destructive energies. Their greatest weapon is knowledge, although knowledge offers little comfort when an axe is descending upon one's head.",
                mods = new[] { M(ArchetypeModifierKind.Damage, 1), M(ArchetypeModifierKind.Dodge, 1), M(ArchetypeModifierKind.Health, -1) } },
            new Spec { id = "Skeleton_Mage", name = "Skeleton Mage", fbx = Art + "/Undead/Skeleton_Mage.fbx", playable = true, gender = FighterGender.Undead,
                tags = CreatureTag.Undead, nature = CombatNature.Magical,
                lore = "Death has done little to diminish the arcane knowledge of these skeletal spellcasters. Freed from the burdens of mortal flesh, they continue their studies long after their living contemporaries have turned to dust.",
                mods = new[] { M(ArchetypeModifierKind.Damage, 1), M(ArchetypeModifierKind.Poise, 1), M(ArchetypeModifierKind.Health, -1) } },
            new Spec { id = "Druid", name = "Druid", fbx = Art + "/Humans/Druid.fbx", playable = false, gender = FighterGender.Either,
                tags = CreatureTag.Living, nature = CombatNature.Magical,
                lore = "Drawing strength from the natural world, Druids command the forces of growth, renewal and decay. Their ability to restore life makes them particularly dangerous when fighting alongside other combatants.",
                mods = new[] { M(ArchetypeModifierKind.Health, 1), M(ArchetypeModifierKind.Poise, 1), M(ArchetypeModifierKind.Damage, -1) } },
            new Spec { id = "Witch", name = "Witch", fbx = Art + "/Humans/Witch.fbx", playable = false, gender = FighterGender.Female,
                tags = CreatureTag.Living, nature = CombatNature.Magical,
                lore = "Practitioners of forbidden traditions, Witches wield strange enchantments and unsettling powers. Where a Mage seeks to understand magic, a Witch is often more interested in discovering what happens when the rules are broken.",
                mods = new[] { M(ArchetypeModifierKind.Damage, 1), M(ArchetypeModifierKind.Dodge, 1), M(ArchetypeModifierKind.Poise, -1) } },
            new Spec { id = "Robot_Two", name = "Scout Automaton", fbx = Art + "/Robots/Robot_Two.fbx", playable = false, gender = FighterGender.Robot,
                tags = CreatureTag.Construct, nature = CombatNature.Mechanical,
                lore = "Designed for reconnaissance and rapid deployment, Scout Automatons sacrifice heavy plating in favour of a lighter construction. Their efficient mechanisms allow them to remain capable combatants despite their comparatively modest frames.",
                mods = new[] { M(ArchetypeModifierKind.Movement, 1), M(ArchetypeModifierKind.AttackSpeed, 1), M(ArchetypeModifierKind.Health, -1) } },
            new Spec { id = "CombatMech", name = "Combat Mech", fbx = Art + "/Robots/CombatMech.fbx", playable = false, gender = FighterGender.Robot,
                tags = CreatureTag.Construct, nature = CombatNature.Mechanical,
                lore = "Constructed for direct confrontation, Combat Mechs possess reinforced frames and powerful mechanical limbs. Subtlety was evidently not included in their original design specifications.",
                mods = new[] { M(ArchetypeModifierKind.Health, 1), M(ArchetypeModifierKind.Damage, 1), M(ArchetypeModifierKind.Movement, -1), M(ArchetypeModifierKind.Dodge, -1) } },
        };

        [MenuItem("Tools/Kaiju/Fighters/Set Up Roster Additions")]
        public static void Run()
        {
            var log = new StringBuilder();
            var warn = new List<string>();

            var catalog = AssetDatabase.LoadAssetAtPath<FighterCatalog>(CatalogPath);
            if (catalog == null)
            {
                Debug.LogWarning("[Roster] No FighterCatalog at " + CatalogPath + ". Run Tools > Kaiju > Fighters > Setup Fighter Generation first, then this again.");
                return;
            }
            if (AssetDatabase.LoadAssetAtPath<GameObject>(PlayerTemplate) == null || AssetDatabase.LoadAssetAtPath<GameObject>(EnemyTemplate) == null)
            {
                Debug.LogWarning("[Roster] Template prefab missing (" + PlayerTemplate + " / " + EnemyTemplate + "). Nothing made.");
                return;
            }

            var made = new List<Spec>();
            foreach (var s in Specs)
            {
                FixRig(s, log, warn);
                if (!CanUse(s, warn)) continue;
                GameObject player = s.playable ? BuildPrefab(s, FighterSide.Player, log, warn) : null;
                GameObject enemy = BuildPrefab(s, FighterSide.Enemy, log, warn);
                FillCatalog(catalog, s, player, enemy, log);
                made.Add(s);
            }
            EditorUtility.SetDirty(catalog);

            FillArchetypes(catalog, made, log, warn);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[Roster] Set Up Roster Additions finished.\n" + log +
                      "Not done here: skills, base stats and growth multipliers for these archetypes (they fight with the old 120 HP and their modifiers until then)." +
                      (warn.Count > 0 ? "\nWARNINGS:\n  " + string.Join("\n  ", warn) : ""));
            foreach (var w in warn) Debug.LogWarning("[Roster] " + w);
        }

        // ------------------------------------------------------------------ 1. the model
        static Avatar AvatarOf(Spec s) { return AssetDatabase.LoadAllAssetsAtPath(s.fbx).OfType<Avatar>().FirstOrDefault(); }

        static bool CanUse(Spec s, List<string> warn)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(s.fbx) == null) { warn.Add(s.id + ": model " + s.fbx + " not found; skipped."); return false; }
            var av = AvatarOf(s);
            if (av == null || !av.isValid || !av.isHuman) { warn.Add(s.id + ": " + s.fbx + " has no valid humanoid avatar; skipped (fix the Rig tab and run again)."); return false; }
            return true;
        }

        // Adds the missing humanoid mappings in BoneFixes to the model's import settings (only bones still unmapped, so safe to run twice).
        static void FixRig(Spec s, StringBuilder log, List<string> warn)
        {
            string[][] fixes;
            if (!BoneFixes.TryGetValue(s.id, out fixes)) return;
            var mi = AssetImporter.GetAtPath(s.fbx) as ModelImporter;
            if (mi == null || mi.animationType != ModelImporterAnimationType.Human) return;
            var hd = mi.humanDescription;
            if (hd.human == null || hd.skeleton == null) return;
            var bones = hd.human.ToList();
            bool changed = false;
            foreach (var f in fixes)
            {
                if (bones.Any(h => h.humanName == f[0])) continue;
                var sk = hd.skeleton.FirstOrDefault(b => string.Equals(b.name, f[1], StringComparison.OrdinalIgnoreCase));
                if (string.IsNullOrEmpty(sk.name)) { warn.Add(s.id + ": no '" + f[1] + "' bone for " + f[0] + "; not mapped."); continue; }
                bones.Add(new HumanBone { humanName = f[0], boneName = sk.name, limit = new HumanLimit { useDefaultValues = true } });
                log.AppendLine("1. " + s.id + ": mapped " + f[0] + " -> '" + sk.name + "'.");
                changed = true;
            }
            if (!changed) return;
            hd.human = bones.ToArray();
            mi.humanDescription = hd;
            mi.SaveAndReimport();
        }

        // ------------------------------------------------------------------ 2. fighter prefabs
        static GameObject BuildPrefab(Spec s, FighterSide side, StringBuilder log, List<string> warn)
        {
            string path = (side == FighterSide.Player ? PlayerFolder : EnemyFolder) + "/" + s.id + ".prefab";
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null)
            {
                if (existing.GetComponent<MeleeAI>() == null)
                {
                    warn.Add(path + " exists but is not a fighter (no MeleeAI): left as it is and not listed.");
                    return null;
                }
                log.AppendLine("2. Kept " + path + " (already there).");
                if (side == FighterSide.Enemy) RecolourIfNeeded(path, existing, s.id, log, warn);
                return existing;
            }

            string tplPath = side == FighterSide.Player ? PlayerTemplate : EnemyTemplate;
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(s.fbx);
            var avatar = AvatarOf(s);
            var tpl = PrefabUtility.LoadPrefabContents(tplPath);
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(model, scene);
                go.name = s.id;
                go.transform.localPosition = Vector3.zero;
                go.transform.localRotation = Quaternion.identity;
                go.transform.localScale = tpl.transform.localScale;
                go.layer = tpl.layer;
                go.tag = tpl.tag;

                CopyAddedChildren(tpl, go, tpl.layer);
                CopyComponents(tpl, go);
                foreach (var c in go.GetComponents<Component>()) Remap(c, tpl, go);

                var anim = go.GetComponent<Animator>();
                if (anim != null) { anim.avatar = avatar; anim.applyRootMotion = false; }

                AddHandSockets(go, tpl, anim, log, s.id);
                SetGender(go, s.gender);
                if (side == FighterSide.Enemy) UseAlternativeColours(go, s.id, log, warn);

                var saved = PrefabUtility.SaveAsPrefabAsset(go, path);
                log.AppendLine("2. Made " + path + " (from " + Path.GetFileName(tplPath) + "'s set-up).");
                return saved;
            }
            catch (Exception ex)
            {
                warn.Add(path + " failed: " + ex.Message);
                return null;
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
                PrefabUtility.UnloadPrefabContents(tpl);
            }
        }

        // Children the template added on top of its model (HeadAnchor ...), placed at the same share of the new model's height.
        static void CopyAddedChildren(GameObject tpl, GameObject go, int layer)
        {
            float tplTop = TopOf(tpl), newTop = TopOf(go);
            foreach (Transform child in tpl.transform)
            {
                if (!PrefabUtility.IsAddedGameObjectOverride(child.gameObject)) continue;
                if (go.transform.Find(child.name) != null) continue;
                var copy = Object.Instantiate(child.gameObject, go.transform);
                copy.name = child.name;
                copy.layer = layer;
                var lp = child.localPosition;
                if (tplTop > 1e-4f && newTop > 1e-4f) lp.y = lp.y / tplTop * newTop;
                copy.transform.localPosition = lp;
                copy.transform.localRotation = child.localRotation;
                copy.transform.localScale = child.localScale;
            }
        }

        static float TopOf(GameObject root)
        {
            float top = 0f;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                var b = r.bounds;
                top = Mathf.Max(top, root.transform.InverseTransformPoint(new Vector3(b.center.x, b.max.y, b.center.z)).y);
            }
            return top;
        }

        static void CopyComponents(GameObject tpl, GameObject go)
        {
            var counts = new Dictionary<Type, int>();
            foreach (var src in tpl.GetComponents<Component>())
            {
                if (src == null || src is Transform) continue;
                var type = src.GetType();
                int idx; counts.TryGetValue(type, out idx); counts[type] = idx + 1;
                var have = go.GetComponents(type);
                var dst = idx < have.Length ? have[idx] : go.AddComponent(type);
                if (dst == null) continue;
                EditorUtility.CopySerialized(src, dst);
            }
        }

        // References that pointed into the template (colliders, HeadAnchor ...) now point to the same thing in the new prefab.
        static void Remap(Component c, GameObject tpl, GameObject go)
        {
            if (c == null || c is Transform) return;
            var so = new SerializedObject(c);
            var it = so.GetIterator();
            bool changed = false;
            while (it.NextVisible(true))
            {
                if (it.propertyType != SerializedPropertyType.ObjectReference || it.name == "m_Script") continue;
                var o = it.objectReferenceValue;
                if (o == null) continue;
                Transform t = o is Component oc ? oc.transform : o is GameObject og ? og.transform : null;
                if (t == null || !t.IsChildOf(tpl.transform)) continue;
                string rel = RelPath(tpl.transform, t);
                var nt = rel.Length == 0 ? go.transform : go.transform.Find(rel);
                Object nv = null;
                if (nt != null)
                {
                    if (o is GameObject) nv = nt.gameObject;
                    else
                    {
                        var comps = t.GetComponents(o.GetType());
                        int i = Array.IndexOf(comps, o);
                        var ncomps = nt.GetComponents(o.GetType());
                        if (i >= 0 && i < ncomps.Length) nv = ncomps[i];
                    }
                }
                it.objectReferenceValue = nv;
                changed = true;
            }
            if (changed) so.ApplyModifiedPropertiesWithoutUndo();
        }

        static string RelPath(Transform root, Transform t)
        {
            var parts = new List<string>();
            while (t != null && t != root) { parts.Insert(0, t.name); t = t.parent; }
            return string.Join("/", parts);
        }

        static Transform FindDeep(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
            return null;
        }

        // WeaponHolder looks for 'handslot.r' / 'handslot.l'. KayKit models have them; any model without gets empty sockets on the hands.
        static void AddHandSockets(GameObject go, GameObject tpl, Animator anim, StringBuilder log, string id)
        {
            var holder = go.GetComponent<WeaponHolder>();
            string rName = "handslot.r", lName = "handslot.l";
            if (holder != null)
            {
                var hso = new SerializedObject(holder);
                var rp = hso.FindProperty("rightSocketName"); var lp = hso.FindProperty("leftSocketName");
                if (rp != null && !string.IsNullOrEmpty(rp.stringValue)) rName = rp.stringValue;
                if (lp != null && !string.IsNullOrEmpty(lp.stringValue)) lName = lp.stringValue;
            }
            AddSocket(go, tpl, anim, rName, HumanBodyBones.RightHand, log, id);
            AddSocket(go, tpl, anim, lName, HumanBodyBones.LeftHand, log, id);
        }

        static void AddSocket(GameObject go, GameObject tpl, Animator anim, string socket, HumanBodyBones bone, StringBuilder log, string id)
        {
            if (FindDeep(go.transform, socket) != null) return;
            Transform hand = null;
            if (anim != null && anim.avatar != null && anim.avatar.isHuman)
            {
                try { anim.Rebind(); hand = anim.GetBoneTransform(bone); } catch { hand = null; }
            }
            if (hand == null)
            {
                string sideName = bone == HumanBodyBones.RightHand ? ".r" : ".l";
                hand = FindDeep(go.transform, "hand" + sideName) ?? FindDeep(go.transform, "wrist" + sideName);
            }
            if (hand == null) { Debug.LogWarning("[Roster] " + id + ": no hand bone for " + socket + "; weapons will not attach."); return; }
            var sock = new GameObject(socket).transform;
            sock.SetParent(hand, false);
            var ts = FindDeep(tpl.transform, socket);
            if (ts != null) { sock.localPosition = ts.localPosition; sock.localRotation = ts.localRotation; }
            log.AppendLine("   " + id + ": added the '" + socket + "' socket on '" + hand.name + "' (check the grip in Unity).");
        }

        static void SetGender(GameObject go, FighterGender g)
        {
            var tag = go.GetComponent<FighterGenderTag>();
            if (tag == null) tag = go.AddComponent<FighterGenderTag>();
            var so = new SerializedObject(tag);
            var p = so.FindProperty("gender");
            if (p == null) return;
            p.enumValueIndex = (int)g;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // Enemy colours: every material whose texture has an alternative (knight_texture -> knight_texture_alt_A ...) is swapped for it.
        // An existing material of that name is used; otherwise one is made in ExtraTextures/Materials from the model's own material.
        // An enemy prefab made before its colours were picked by hand (EnemyMaterial) gets them now. Only its materials change.
        static void RecolourIfNeeded(string path, GameObject prefab, string id, StringBuilder log, List<string> warn)
        {
            string want;
            if (!EnemyMaterial.TryGetValue(id, out want)) return;
            if (prefab.GetComponentsInChildren<Renderer>(true).Any(r => r.sharedMaterials.Any(m => m != null && m.name == want))) return;
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                UseAlternativeColours(root, id, log, warn);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        static void UseAlternativeColours(GameObject go, string id, StringBuilder log, List<string> warn)
        {
            string fixedName;
            Material fixedMat = EnemyMaterial.TryGetValue(id, out fixedName) ? FindByName<Material>(fixedName, "t:Material") : null;
            if (fixedName != null && fixedMat == null) warn.Add(id + " (enemy): material '" + fixedName + "' not found.");
            var swapped = new Dictionary<Material, Material>();
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                bool any = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    var own = mats[i];
                    if (own == null) continue;
                    Material alt;
                    if (!swapped.TryGetValue(own, out alt)) { alt = fixedMat != null ? fixedMat : AlternativeOf(own); swapped[own] = alt; }
                    if (alt != null && alt != own) { mats[i] = alt; any = true; }
                }
                if (any) r.sharedMaterials = mats;
            }
            var used = swapped.Where(kv => kv.Value != null && kv.Value != kv.Key).Select(kv => kv.Value.name).Distinct().ToList();
            if (used.Count > 0) log.AppendLine("   " + id + " (enemy): alternative colours " + string.Join(", ", used) + ".");
            else warn.Add(id + " (enemy): no alternative texture found, so the enemy looks like the player version.");
        }

        static Material AlternativeOf(Material own)
        {
            var tex = own.mainTexture;
            string baseName = tex != null ? tex.name : own.name;
            foreach (var suffix in AltSuffixes)
            {
                string want = baseName + suffix;
                var mat = FindByName<Material>(want, "t:Material");
                if (mat != null && mat != own) return mat;
                var t = FindByName<Texture2D>(want, "t:Texture2D");
                if (t == null) continue;
                if (!AssetDatabase.IsValidFolder(AltMaterialFolder)) AssetDatabase.CreateFolder(Art + "/ExtraTextures", "Materials");
                string path = AltMaterialFolder + "/" + want + ".mat";
                var made = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (made != null) return made;
                made = new Material(own) { name = want };
                if (made.HasProperty("_BaseMap")) made.SetTexture("_BaseMap", t);
                if (made.HasProperty("_MainTex")) made.SetTexture("_MainTex", t);
                AssetDatabase.CreateAsset(made, path);
                return made;
            }
            return null;
        }

        static T FindByName<T>(string name, string filter) where T : Object
        {
            foreach (var g in AssetDatabase.FindAssets(name + " " + filter, AltSearchFolders))
            {
                var p = AssetDatabase.GUIDToAssetPath(g);
                if (Path.GetFileNameWithoutExtension(p) == name) return AssetDatabase.LoadAssetAtPath<T>(p);
            }
            return null;
        }

        // ------------------------------------------------------------------ 3. catalog
        static void FillCatalog(FighterCatalog catalog, Spec s, GameObject player, GameObject enemy, StringBuilder log)
        {
            var e = catalog.Find(s.id);
            if (e == null) { e = new FighterCatalog.Model { id = s.id }; catalog.models.Add(e); }
            if (e.playerPrefab == null && player != null) e.playerPrefab = player;
            if (e.enemyPrefab == null && enemy != null) e.enemyPrefab = enemy;
            log.AppendLine("3. FighterCatalog: " + s.id + (e.playerPrefab != null ? " player" : "") + (e.enemyPrefab != null ? " enemy" : "") + ".");
        }

        // ------------------------------------------------------------------ 4. archetypes and Codex
        static void FillArchetypes(FighterCatalog catalog, List<Spec> specs, StringBuilder log, List<string> warn)
        {
            if (!AssetDatabase.IsValidFolder(ArchetypeFolder)) AssetDatabase.CreateFolder("Assets/Data", "Archetypes");
            var lib = AssetDatabase.LoadAssetAtPath<ArchetypeLibrary>(LibraryPath);
            if (lib == null) warn.Add("No ArchetypeLibrary at " + LibraryPath + " (run Tools > Kaiju > Book > Set Up Codex): archetypes made but not in the Codex.");

            foreach (var s in specs)
            {
                string path = ArchetypeFolder + "/" + s.id + ".asset";
                var a = AssetDatabase.LoadAssetAtPath<ArchetypeDefinition>(path);
                var other = catalog.ArchetypeOf(s.id);
                if (a == null && other != null)
                {
                    warn.Add(s.id + " already belongs to the archetype '" + other.Id + "': no new archetype made.");
                    continue;
                }
                if (a == null)
                {
                    a = ScriptableObject.CreateInstance<ArchetypeDefinition>();
                    a.archetypeId = s.id;
                    a.displayName = s.name;
                    a.classification = s.playable ? ArchetypeClass.Playable : ArchetypeClass.EnemyOnly;
                    a.modelIds = new List<string> { s.id };
                    a.description = s.lore;
                    a.modifiers = new List<ArchetypeModifier>(s.mods);
                    a.creatureTags = s.tags;
                    a.combatNature = s.nature;
                    AssetDatabase.CreateAsset(a, path);
                    log.AppendLine("4. Made " + path + " (" + s.name + ", " + a.classification + ").");
                }
                else log.AppendLine("4. Kept " + path + " (already there).");

                if (lib == null) continue;
                if (lib.entries == null) lib.entries = new List<ArchetypeDefinition>();
                if (lib.entries.Contains(a)) continue;
                if (lib.outsideCodex != null) lib.outsideCodex.Remove(a);
                int at = lib.entries.FindLastIndex(x => x != null && !x.isCharacter && x.classification == a.classification);
                if (at < 0) lib.entries.Add(a); else lib.entries.Insert(at + 1, a);
                EditorUtility.SetDirty(lib);
                log.AppendLine("   Codex: " + s.name + " listed with the " + (s.playable ? "playable" : "enemy") + " classes.");
            }
        }
    }
}
#endif
