#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using Game;
using UnityEditor;
using UnityEngine;
using Weaponary;

// Put in Assets/Scripts/Editor/
// Menu: Tools > Kaiju > Book > Rebuild Armoury (single weapons)
//
// The Armoury of the Book used to list every weapon-and-shield combination. This lists every weapon and every shield on its own instead:
//   1. one entry per part of the loadout pool (Assets/Data/Weapons/LoadoutPool.asset), saved as a Weapon Definition in Assets/Data/Armoury
//      (name, model, damage, reach, attack clips and moves come from the pool; the descriptions are written here)
//   2. the Armoury list of the BookStage prefab is replaced by those entries, in this order:
//      one-handed weapons, two-handed weapons, shields, magic one-handed (off-hand), magic two-handed
// Descriptions you have already written are never touched. Delete an entry in Assets/Data/Armoury and run this again to get a fresh one.
// The weapon definitions the fights use (Assets/Data/Weapons) are not changed.
namespace KaijuTools
{
    public static class ArmourySetup
    {
        const string PoolPath = "Assets/Data/Weapons/LoadoutPool.asset";
        const string ArmouryFolder = "Assets/Data/Armoury";

        enum Group { OneHand = 0, TwoHand = 1, Shield = 2, MagicOne = 3, MagicTwo = 4 }

        sealed class Entry
        {
            public LoadoutPool.Part part;
            public Group group;
            public bool fist;
            public bool book;
            public string name;
            public WeaponDefinition def;
        }

        [MenuItem("Tools/Kaiju/Book/Rebuild Armoury (single weapons)")]
        public static void Run() { RunCore(); }

        static List<Entry> RunCore()
        {
            var pool = AssetDatabase.LoadAssetAtPath<LoadoutPool>(PoolPath);
            if (pool == null)
            {
                Debug.LogError("[Armoury] No loadout pool at " + PoolPath + ". Run Tools > Kaiju > Weapons > Create Random Loadouts first.");
                return null;
            }

            if (!AssetDatabase.IsValidFolder("Assets/Data")) AssetDatabase.CreateFolder("Assets", "Data");
            if (!AssetDatabase.IsValidFolder(ArmouryFolder)) AssetDatabase.CreateFolder("Assets/Data", "Armoury");

            var entries = CollectEntries(pool);

            int created = 0, written = 0;
            foreach (var e in entries)
            {
                string path = ArmouryFolder + "/" + SafeFile(e.part.prefab.name) + ".asset";
                var def = AssetDatabase.LoadAssetAtPath<WeaponDefinition>(path);
                if (def == null)
                {
                    def = ScriptableObject.CreateInstance<WeaponDefinition>();
                    AssetDatabase.CreateAsset(def, path);
                    created++;
                }
                Fill(def, e, pool);
                if (string.IsNullOrEmpty(def.description)) { def.description = Describe(e); written++; }
                EditorUtility.SetDirty(def);
                e.def = def;
            }

            bool stage = PlugIntoBookStage(entries);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            var count = new int[5];
            foreach (var e in entries) count[(int)e.group]++;
            Debug.Log("[Armoury] Done. " + entries.Count + " entries (" + created + " new, " + written + " descriptions written): "
                      + count[0] + " one-handed, " + count[1] + " two-handed, " + count[2] + " shields, " + count[3] + " magic one-handed, " + count[4] + " magic two-handed. "
                      + "BookStage: " + (stage ? "OK" : "NOT DONE (see warnings)"));
            return entries;
        }

        // every weapon and shield of the pool as an Armoury entry, in book order, with unique names
        static List<Entry> CollectEntries(LoadoutPool pool)
        {
            var entries = new List<Entry>();
            foreach (var p in pool.oneHand) Add(entries, p, p.isMagic ? Group.MagicOne : Group.OneHand, false);
            foreach (var p in pool.twoHand) Add(entries, p, p.isMagic ? Group.MagicTwo : Group.TwoHand, false);
            foreach (var p in pool.shields) Add(entries, p, Group.Shield, false);
            foreach (var p in pool.books) Add(entries, p, Group.MagicOne, true);

            MakeNamesUnique(entries);

            entries.Sort((a, b) =>
            {
                int c = ((int)a.group).CompareTo((int)b.group);
                if (c != 0) return c;
                c = a.fist.CompareTo(b.fist);          // fist weapons after the other one-handed ones
                if (c != 0) return c;
                c = a.book.CompareTo(b.book);          // books after wands
                return c != 0 ? c : string.CompareOrdinal(a.name, b.name);
            });
            return entries;
        }

        static void Add(List<Entry> list, LoadoutPool.Part p, Group g, bool book)
        {
            if (p == null || p.prefab == null) return;
            list.Add(new Entry { part = p, group = g, book = book, fist = p.prefab.name.ToLowerInvariant().StartsWith("fist"), name = p.name });
        }

        // "Sword" is both a one-handed and a two-handed weapon: the big one is the Greatsword, anything else gets "(two-handed)" and so on.
        static void MakeNamesUnique(List<Entry> list)
        {
            var count = new Dictionary<string, int>();
            foreach (var e in list) { int n; count.TryGetValue(e.name, out n); count[e.name] = n + 1; }
            foreach (var e in list)
            {
                if (count[e.name] < 2) continue;
                if (e.group == Group.TwoHand || e.group == Group.MagicTwo)
                {
                    if (e.name == "Sword") e.name = "Greatsword";
                    else if (e.name == "Axe") e.name = "Greataxe";
                    else e.name += " (two-handed)";
                }
                else if (e.group == Group.Shield) e.name += " (shield)";
            }
            // still the same name twice (two models called alike): number them
            var seen = new Dictionary<string, int>();
            foreach (var e in list)
            {
                int n; seen.TryGetValue(e.name, out n);
                seen[e.name] = n + 1;
                if (n > 0) e.name += " " + (n + 1);
            }
        }

        static void Fill(WeaponDefinition def, Entry e, LoadoutPool pool)
        {
            var p = e.part;
            def.displayName = e.name;
            def.visualPrefab = p.prefab;
            def.offhandVisualPrefab = null;
            def.baseDamage = Mathf.Max(1f, p.damage);
            def.reach = Mathf.Max(0.01f, p.reach);
            def.hideStats = e.group == Group.Shield || e.book;
            def.armouryType = TypeLine(e);
            def.largeOnly = p.bossOnly;
            def.bossOnly = p.bossOnly;
            if (p.bossOnly)
            {
                string baseType = !string.IsNullOrEmpty(def.armouryType) ? def.armouryType : Game.WeaponInfoPageView.ClassLabel(def.weaponClass);
                def.armouryType = baseType + ", boss weapon";
            }

            switch (e.group)
            {
                case Group.TwoHand:
                case Group.MagicTwo:
                    def.weaponClass = WeaponClass.TwoHand; break;
                case Group.Shield:
                    def.weaponClass = WeaponClass.ShieldOnly; break;
                default:
                    def.weaponClass = WeaponClass.OneHand; break;
            }

            // attack clips and moves for the Damage / Reach / Speed bars and the "Moves" line
            WeaponDefinition tpl = p.template;
            if (tpl == null)
                tpl = def.weaponClass == WeaponClass.TwoHand ? pool.twoHandTemplate : pool.oneHandTemplate;
            if (e.group != Group.Shield && !e.book && tpl != null)
            {
                def.attackClips = new List<AnimationClip>(tpl.attackClips);
                def.moveset = tpl.moveset;
                def.damageScalar = tpl.damageScalar;
            }
        }

        static string TypeLine(Entry e)
        {
            switch (e.group)
            {
                case Group.Shield:   return "Shield, off-hand";
                case Group.MagicOne: return "Magic, one-handed (off-hand)";
                case Group.MagicTwo: return "Magic, two-handed";
                default:             return e.fist ? "Fist weapon" : "";
            }
        }

        // ------------------------------------------------------------------ descriptions
        const string NoteWithAnother = "Can be used with another weapon.";
        const string NoteFist = "Worn as a pair, one on each hand.";
        const string NoteOffhand = "Off-hand weapon: held in the left hand next to a one-handed weapon.";
        const string NoteShield = "Off-hand: carried with a one-handed weapon.";

        static string NoteFor(Entry e)
        {
            switch (e.group)
            {
                case Group.OneHand:  return e.fist ? NoteFist : NoteWithAnother;
                case Group.Shield:   return NoteShield;
                case Group.MagicOne: return NoteOffhand;
            }
            return null;
        }

        static string WithNote(Entry e, string text)
        {
            string note = NoteFor(e);
            return note != null ? text.TrimEnd() + "\n\n<i>" + note + "</i>" : text.TrimEnd();
        }

        static string StripNote(string description)
        {
            if (string.IsNullOrEmpty(description)) return "";
            int i = description.IndexOf("\n\n<i>");
            return (i >= 0 ? description.Substring(0, i) : description).Trim();
        }

        static string Describe(Entry e)
        {
            string n = e.part.prefab.name.ToLowerInvariant();
            string text = Body(e, n);
            string flavour = Flavour(n);
            if (flavour.Length > 0) text += " " + flavour;

            string note = null;
            switch (e.group)
            {
                case Group.OneHand:  note = e.fist ? NoteFist : NoteWithAnother; break;
                case Group.Shield:   note = NoteShield; break;
                case Group.MagicOne: note = NoteOffhand; break;
            }
            return note != null ? text + "\n\n<i>" + note + "</i>" : text;
        }

        static string Body(Entry e, string n)
        {
            switch (e.group)
            {
                case Group.Shield:   return ShieldBody(n);
                case Group.MagicOne: return e.book ? BookBody(n) : "A short wand that crackles at the tip. Light, quick and a little mysterious.";
                case Group.MagicTwo: return n.Contains("druid")
                        ? "A gnarled staff cut from a living tree. It hums when the wielder is angry."
                        : "A tall staff humming with magic. It keeps enemies at a distance and leaves the other hand free for the spell.";
            }

            bool two = e.group == Group.TwoHand;
            if (e.fist) return "Heavy knuckles made to punch through armour. Punches hurt more than they should.";
            if (n.Contains("katana")) return "A slender curved blade from far away. Fast, precise and elegant.";
            if (n.Contains("wardrum")) return "A drumstick for a very big drum. It keeps time, and order.";
            if (n.Contains("club")) return "A lump of wood with ambitions. It does not need to be clever to work.";
            if (n.Contains("hammer")) return two ? "A huge hammer that needs both hands and a good run-up. Armour is only a suggestion." : "A hammer built to crack armour and skulls alike. The hardest hitter of the one-handed weapons.";
            if (n.Contains("dagger") || n.Contains("knife")) return "Short, light and quick. Easy to carry, easy to hide, best used up close.";
            if (n.Contains("woodcutter")) return "A woodcutter's axe that found a better job. It chops through anything that stands still.";
            if (n.Contains("halberd")) return "An axe blade on a long pole. It reaches far and hits hard.";
            if (n.Contains("scythe")) return "A farmer's tool with a darker purpose. Its long curved blade sweeps wide.";
            if (n.Contains("spear")) return "Reach is the whole idea: hit them before they can hit you.";
            if (n.Contains("axe")) return two ? "A two-handed axe. One good swing can end a fight." : "A sturdy axe. It hits a little harder than a sword and comes down with a heavy chop.";
            if (n.Contains("sword")) return two ? "A big blade for strong arms. It hits hard and keeps enemies at a distance." : "A balanced blade. Quick, reliable and easy to learn.";
            return two ? "A two-handed weapon: slow but heavy." : "A one-handed weapon, ready for anything.";
        }

        static string ShieldBody(string n)
        {
            if (n.Contains("badge")) return "A small badge shield with a sinister reputation. Nobody remembers who owned it first.";
            if (n.Contains("barbarian")) return "A rough round shield for people who do not plan to retreat.";
            if (n.Contains("large")) return "A tall dark shield. When it blocks, it rings.";
            if (n.Contains("blackknight")) return "Dark steel for a cold fighter. It rings when it blocks.";
            if (n.Contains("paladin")) return "A wooden shield with a holy mark. It soaks up what the sword misses.";
            if (n.Contains("rectangle")) return "A tall rectangular shield. A small wall you can carry.";
            if (n.Contains("spike")) return "A round shield with a spike in the middle, to keep them honest.";
            if (n.Contains("round")) return "A wooden round shield that turns a blow aside with a dull thud.";
            return "A shield for the off hand. It turns blows aside for whoever stands behind it.";
        }

        static string BookBody(string n)
        {
            if (n.Contains("paladin")) return "A prayer book with a heavy cover. Words of comfort for friends, and a firm slam for everyone else.";
            return "A thick spellbook, full of things nobody should read out loud.";
        }

        // one extra sentence for the weapons of a certain people
        static string Flavour(string n)
        {
            if (n.Contains("orc")) return "Orc work: crude, heavy and made to last.";
            if (n.Contains("caveman")) return "Made with stone age patience.";
            if (n.Contains("blackknight")) return "Forged in dark steel.";
            if (n.Contains("vampire")) return "Thin, dark and older than it looks.";
            if (n.Contains("tiefling")) return "Warm to the touch, for reasons nobody mentions.";
            if (n.Contains("ninja")) return "From a land where silence is a skill.";
            if (n.Contains("combatmech")) return "Built for a machine that does not tire.";
            return "";
        }

        // ------------------------------------------------------------------ all names and descriptions in one text file
        const string TextsPath = ArmouryFolder + "/WeaponTexts.txt";

        [MenuItem("Tools/Kaiju/Book/Export Weapon Texts")]
        public static void ExportTexts()
        {
            var pool = AssetDatabase.LoadAssetAtPath<LoadoutPool>(PoolPath);
            if (pool == null) { Debug.LogError("[Armoury] No loadout pool at " + PoolPath + "."); return; }
            if (!AssetDatabase.IsValidFolder("Assets/Data")) AssetDatabase.CreateFolder("Assets", "Data");
            if (!AssetDatabase.IsValidFolder(ArmouryFolder)) AssetDatabase.CreateFolder("Assets/Data", "Armoury");

            var sb = new System.Text.StringBuilder();
            sb.AppendLine("# ARena weapon texts. Change the name: and description: lines of any weapon. Keep the [key] lines and the field names as they are.");
            sb.AppendLine("# A description may be several lines long. It ends at the next [key] line. Do not write the grey 'Can be used with another weapon' note: it is added by itself.");
            sb.AppendLine("# type: and looks: are only there to help you; they are ignored when the file is read back.");
            sb.AppendLine();

            var entries = CollectEntries(pool);
            foreach (var e in entries)
            {
                var def = AssetDatabase.LoadAssetAtPath<WeaponDefinition>(ArmouryFolder + "/" + SafeFile(e.part.prefab.name) + ".asset");
                string name = e.name;
                string desc = def != null && !string.IsNullOrEmpty(def.description) ? StripNote(def.description) : Describe0(e);
                sb.AppendLine("[" + e.part.prefab.name + "]");
                sb.AppendLine("type: " + (string.IsNullOrEmpty(TypeLine(e)) ? (e.group == Group.TwoHand ? "Two-handed" : "One-handed") : TypeLine(e)));
                sb.AppendLine("looks: " + e.part.prefab.name.Replace('_', ' '));
                sb.AppendLine("name: " + name);
                sb.AppendLine("description: " + desc);
                sb.AppendLine();
            }

            File.WriteAllText(TextsPath, sb.ToString());
            AssetDatabase.Refresh();
            var obj = AssetDatabase.LoadAssetAtPath<Object>(TextsPath);
            if (obj != null) EditorGUIUtility.PingObject(obj);
            Debug.Log("[Armoury] Wrote " + entries.Count + " weapons to " + TextsPath + ". Edit it, then run Tools > Kaiju > Book > Import Weapon Texts.");
        }

        [MenuItem("Tools/Kaiju/Book/Import Weapon Texts")]
        public static void ImportTexts()
        {
            if (!File.Exists(TextsPath)) { Debug.LogError("[Armoury] No file at " + TextsPath + ". Run Tools > Kaiju > Book > Export Weapon Texts first."); return; }
            var pool = AssetDatabase.LoadAssetAtPath<LoadoutPool>(PoolPath);
            if (pool == null) { Debug.LogError("[Armoury] No loadout pool at " + PoolPath + "."); return; }

            // read: [key] / name: / description: (to the next [key])
            var names = new Dictionary<string, string>();
            var descs = new Dictionary<string, string>();
            string key = null; bool inDesc = false;
            var desc = new System.Text.StringBuilder();
            System.Action flush = () =>
            {
                if (key != null && inDesc) descs[key] = desc.ToString().Trim();
                desc.Length = 0; inDesc = false;
            };
            foreach (var raw in File.ReadAllLines(TextsPath))
            {
                string line = raw.TrimEnd();
                if (line.StartsWith("#") && !inDesc) continue;
                if (line.StartsWith("[") && line.EndsWith("]") && line.Length > 2)
                {
                    flush();
                    key = line.Substring(1, line.Length - 2).Trim();
                    continue;
                }
                if (key == null) continue;
                if (!inDesc && line.StartsWith("name:")) { names[key] = line.Substring(5).Trim(); continue; }
                if (!inDesc && (line.StartsWith("type:") || line.StartsWith("looks:"))) continue;
                if (!inDesc && line.StartsWith("description:")) { inDesc = true; desc.AppendLine(line.Substring(12).Trim()); continue; }
                if (inDesc) desc.AppendLine(line);
            }
            flush();

            // the names go into the pool (and stay there), then the Armoury entries are rebuilt, then the descriptions are put in
            int renamed = 0;
            foreach (var list in new[] { pool.oneHand, pool.twoHand, pool.shields, pool.books, pool.offhandOnly })
                foreach (var p in list)
                {
                    string n;
                    if (p == null || p.prefab == null || !names.TryGetValue(p.prefab.name, out n) || string.IsNullOrEmpty(n)) continue;
                    if (p.name != n) renamed++;
                    p.name = n;
                    p.nameLocked = true;
                }
            EditorUtility.SetDirty(pool);
            AssetDatabase.SaveAssets();

            var entries = RunCore();
            if (entries == null) return;

            int written = 0, unknown = 0;
            foreach (var e in entries)
            {
                string d;
                if (e.def == null || !descs.TryGetValue(e.part.prefab.name, out d) || string.IsNullOrEmpty(d)) continue;
                e.def.description = WithNote(e, d);
                EditorUtility.SetDirty(e.def);
                written++;
            }
            foreach (var k in descs.Keys)
            {
                bool found = false;
                foreach (var e in entries) if (e.part.prefab.name == k) { found = true; break; }
                if (!found) unknown++;
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[Armoury] Imported: " + renamed + " names changed, " + written + " descriptions written" + (unknown > 0 ? ", " + unknown + " [key] lines did not match any weapon (check the spelling)" : "") + ".");
        }

        // the standard description without the note at the bottom (for the export)
        static string Describe0(Entry e) { return StripNote(Describe(e)); }

        // ------------------------------------------------------------------ plug into the BookStage prefab
        static bool PlugIntoBookStage(List<Entry> entries)
        {
            string path = FindPrefab("BookStage");
            if (path == null)
            {
                Debug.LogWarning("[Armoury] No BookStage prefab found. Run Tools > Kaiju > Game > Create Book Prefabs first.");
                return false;
            }

            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var stage = root.GetComponent<BookStage>();
                if (stage == null) { Debug.LogWarning("[Armoury] No BookStage component on " + path); return false; }

                var so = new SerializedObject(stage);
                var list = so.FindProperty("weapons");
                if (list == null) { Debug.LogWarning("[Armoury] BookStage has no 'weapons' list. Did the scripts get replaced?"); return false; }

                list.arraySize = entries.Count;
                for (int i = 0; i < entries.Count; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = entries[i].def;
                so.ApplyModifiedPropertiesWithoutUndo();

                PrefabUtility.SaveAsPrefabAsset(root, path);
                return true;
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        static string FindPrefab(string name)
        {
            foreach (var guid in AssetDatabase.FindAssets(name + " t:Prefab"))
            {
                var p = AssetDatabase.GUIDToAssetPath(guid);
                if (p.EndsWith("/" + name + ".prefab")) return p;
            }
            return null;
        }

        static string SafeFile(string s)
        {
            foreach (var c in Path.GetInvalidFileNameChars()) s = s.Replace(c, '_');
            return s;
        }
    }
}
#endif
