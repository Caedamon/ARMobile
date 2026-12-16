// File: Assets/Scripts/Editor/HallOfLegendsSetup.cs
using System.Collections.Generic;
using System.IO;
using System.Text;
using Fighters;
using Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Weaponary;

namespace KaijuTools
{
    /// <summary>
    /// Tools > Kaiju > Shop > Hall of Legends. Safe to run again: it only ever ADDS what is missing and never changes what is already there.
    ///  Set Up Hall of Legends:
    ///   1. runs Tools > Kaiju > Art > Set Up White Marble Material when the WhiteMarble textures are not set up yet (the same textures, no second copy),
    ///   2. makes Assets/Art/Materials/HallOfLegends/ HallStatue.mat (the marble), HallPedestal.mat (greyer stone) and HallGlow.mat, if missing;
    ///      an existing material only gets textures put into slots that are still empty (your colours and vein scale stay),
    ///   3. makes Assets/Resources/HallOfLegends.asset if missing, fills its material fields only when empty, and adds a package for every
    ///      archetype on offer in ExpansionCharacters that has none yet: its models, a first statue pose for each, a place on the shared pedestal
    ///      and its signature weapon for show. Packages already in the asset (poses, positions, pedestal sizes, everything) are left exactly as they are.
    ///  Open Preview Scene: opens (and the first time makes) Assets/Scenes/HallOfLegendsPreview.unity, with the hall built from the asset,
    ///   rebuilt as soon as the asset changes. That scene is a workbench only: it is not added to the build.
    /// </summary>
    public static class HallOfLegendsSetup
    {
        const string Tag = "[Hall of Legends]";
        const string DataPath = "Assets/Resources/" + HallOfLegendsData.ResourcePath + ".asset";
        const string MatDir = "Assets/Art/Materials/HallOfLegends";
        const string StatueMatPath = MatDir + "/HallStatue.mat";
        const string PedestalMatPath = MatDir + "/HallPedestal.mat";
        const string GlowMatPath = MatDir + "/HallGlow.mat";
        const string MarbleDir = "Assets/Art/Materials/white-marble-unity";
        const string CatalogPath = "Assets/Data/FighterCatalog.asset";
        const string WeaponDir = "Assets/Data/Weapons/Expansion";
        const string RigMedium = "Assets/Animations/Animations/Rig_Medium";
        const string RigLarge = "Assets/Animations/Animations/Rig_Large";
        const string ScenePath = "Assets/Scenes/HallOfLegendsPreview.unity";
        // Carl's home for the purchasable characters (the copies in Prefabs/Player and Prefabs/Enemy are gone)
        static readonly string[] BuyableDirs = { "Assets/Prefabs/Buyable Characters/Normal", "Assets/Prefabs/Buyable Characters/Large" };
        const string SpaceRangerHelmet = "Assets/Art/Characters/New-Additions/Space Ranger/SpaceRanger_Helmet.fbx";

        // A first statue pose for every model (clip name, time 0..1), its place on a shared pedestal, and how its display weapon sits in the hand
        // (the turns and shifts Carl found in the preview scene). Pairs get poses that answer each other.
        sealed class Pose
        {
            public string label, clip; public float time, x, yaw;
            public Vector3 weaponEuler, weaponOffset, offhandEuler, offhandOffset;
            public string oldClip; public float oldTime;    // the version 1 default, replaced only where it was never changed
        }

        const int DefaultsVersion = 2;

        static readonly Dictionary<string, Pose> Poses = new Dictionary<string, Pose>
        {
            // the Farmers: he stands guard with the pitchfork, she holds hers in front of her
            { "Male_Farmer",    new Pose { label = "Male Farmer",   clip = "Melee_2H_Idle", time = 0.0f, x = -0.55f, yaw = -12f } },
            { "Female_Farmer",  new Pose { label = "Female Farmer", clip = "Holding_B",     time = 0.4f, x =  0.55f, yaw =  12f, oldClip = "Digging", oldTime = 0.3f } },
            // 4GTN: Pristine on guard, Forgotten slumped at rest
            { "4GTN",           new Pose { label = "Pristine",  clip = "Melee_2H_Idle", time = 0.0f, x = -0.95f, yaw = -10f,
                                           weaponEuler = new Vector3(0f, 180f, 83.594f), weaponOffset = new Vector3(-0.212f, 0.309f, 0f) } },
            { "4GTN_Forgotten", new Pose { label = "Forgotten", clip = "Idle_B",        time = 0.3f, x =  0.95f, yaw =  10f,
                                           weaponEuler = new Vector3(0f, 180f, 102.625f), weaponOffset = new Vector3(-0.118f, 0.35f, 0f) } },
            { "OrcBrute",       new Pose { label = "Orc Brute", clip = "Flexing", time = 0.5f, weaponEuler = new Vector3(0f, 180f, 0f) } },
            { "Cleric",         new Pose { label = "Cleric",    clip = "Melee_Blocking", time = 0.2f, oldClip = "Ranged_Magic_Raise", oldTime = 0.5f,
                                           offhandEuler = new Vector3(45.115f, 0f, 0f), offhandOffset = new Vector3(0f, -0.135f, 0.167f) } },
            { "Engineer",       new Pose { label = "Engineer",  clip = "Holding_A", time = 0.4f, oldClip = "Hammering", oldTime = 0.3f,
                                           weaponEuler = new Vector3(0f, 180f, 0f) } },
            { "Lorekeeper",     new Pose { label = "Lorekeeper", clip = "Ranged_Magic_Spellcasting", time = 0.4f } },
            { "Monstrosity",    new Pose { label = "Monstrosity", clip = "Melee_Unarmed_Idle", time = 0.0f,
                                           weaponEuler = new Vector3(0f, 180f, 0f), weaponOffset = new Vector3(-0.256f, 0f, 0f),
                                           offhandEuler = new Vector3(0f, 77.125f, 0f), offhandOffset = new Vector3(0.429f, -0.029f, 0.3f) } },
            { "SpaceRanger",    new Pose { label = "Space Ranger", clip = "Ranged_2H_Aiming", time = 0.0f } },
        };

        // Brings an asset made by an older version of this tool up to the current defaults, touching only values nobody changed:
        // a statue pose still at the old default clip and time, and weapon turns and shifts that are all still zero.
        static int UpgradeDefaults(HallOfLegendsData data, ClipIndex clips, StringBuilder log)
        {
            if (data.defaultsVersion >= DefaultsVersion) return 0;
            int changed = 0;
            foreach (var pkg in data.packages)
            {
                if (pkg == null) continue;
                foreach (var m in pkg.models)
                {
                    Pose pose;
                    if (m == null || !Poses.TryGetValue(m.modelId, out pose)) continue;
                    if (!string.IsNullOrEmpty(pose.oldClip) && m.statueClip != null && m.statueClip.name == pose.oldClip && Mathf.Abs(m.statueTime - pose.oldTime) < 0.001f)
                    {
                        var c = clips.Find(pose.clip, m.large);
                        if (c != null) { m.statueClip = c; m.statueTime = pose.time; changed++; log.AppendLine("  " + m.label + ": new pose " + pose.clip + " at " + pose.time + "."); }
                    }
                    bool untouched = m.weaponEuler == Vector3.zero && m.weaponOffset == Vector3.zero && m.offhandEuler == Vector3.zero && m.offhandOffset == Vector3.zero;
                    bool any = pose.weaponEuler != Vector3.zero || pose.weaponOffset != Vector3.zero || pose.offhandEuler != Vector3.zero || pose.offhandOffset != Vector3.zero;
                    if (untouched && any)
                    {
                        m.weaponEuler = pose.weaponEuler; m.weaponOffset = pose.weaponOffset;
                        m.offhandEuler = pose.offhandEuler; m.offhandOffset = pose.offhandOffset;
                        changed++;
                        log.AppendLine("  " + m.label + ": weapon grip set.");
                    }
                }
            }
            data.defaultsVersion = DefaultsVersion;
            return changed;
        }

        // ------------------------------------------------------------------ Set Up
        [MenuItem("Tools/Kaiju/Shop/Hall of Legends/Set Up Hall of Legends")]
        public static void Run()
        {
            var log = new StringBuilder();

            EnsureMarbleTextures(log);
            Directory.CreateDirectory(MatDir);
            var statueMat = EnsureStatueMaterial(StatueMatPath, Color.white, 1.0f, 0.8f, 1f, log);
            var pedestalMat = EnsureStatueMaterial(PedestalMatPath, Color.white, 0.6f, 0.6f, 1f, log);
            // materials made by the first version still carry its values, which left the veins invisible: move those (and only those) on
            Upgrade(statueMat, "_VeinScale", 0.45f, 1.0f, log); Upgrade(statueMat, "_VeinStrength", 0.55f, 0.8f, log); Upgrade(statueMat, "_Smoothness", 0.45f, 0.7f, log);
            Upgrade(pedestalMat, "_VeinScale", 0.3f, 0.6f, log); Upgrade(pedestalMat, "_VeinStrength", 0.35f, 0.6f, log); Upgrade(pedestalMat, "_Smoothness", 0.25f, 0.45f, log);
            // Carl's choice: the White Marble textures exactly as supplied, no vein effects, on the statues, pedestals and floor (once per material)
            UsePlainMarble(statueMat, log);
            UsePlainMarble(pedestalMat, log);
            var glowMat = EnsureGlowMaterial(log);

            var expansion = FindExpansion();
            if (expansion == null) { Debug.LogError(Tag + " No ExpansionCharacters asset found (Tools > Kaiju > Expansion first)."); return; }

            var data = EnsureData(log);
            if (data.statueMaterial == null) { data.statueMaterial = statueMat; log.AppendLine("  Statue material set."); }
            if (data.pedestalMaterial == null) { data.pedestalMaterial = pedestalMat; log.AppendLine("  Pedestal material set."); }
            if (data.glowMaterial == null) { data.glowMaterial = glowMat; log.AppendLine("  Glow material set."); }

            var clips = new ClipIndex();
            int upgraded = UpgradeDefaults(data, clips, log);
            if (upgraded > 0) log.AppendLine("  " + upgraded + " value(s) brought up to the new defaults (only ones you had not changed).");
            int added = 0;
            foreach (var offer in expansion.offers)
            {
                if (offer == null || string.IsNullOrEmpty(offer.archetypeId)) continue;
                var existing = data.packages.Find(p => p != null && p.archetypeId == offer.archetypeId);
                if (existing != null)
                {
                    if (existing.archetype == null) existing.archetype = FindArchetype(offer.archetypeId);   // an empty field only
                    RelinkModels(existing, clips, log);
                    continue;
                }
                var pkg = MakePackage(offer.archetypeId, expansion, clips, log);
                if (pkg == null) continue;
                data.packages.Add(pkg);
                added++;
            }

            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssets();
            EditorGUIUtility.PingObject(data);
            log.AppendLine("  " + added + " package(s) added, " + (data.packages.Count - added) + " already there and left as they were.");
            log.AppendLine("  Development preview: " + data.developmentPreview + " (editor and development builds only; a release build shows only what is on sale or bought).");
            log.AppendLine("  Next: Tools > Kaiju > Shop > Hall of Legends > Open Preview Scene to see the statues.");
            Debug.Log(Tag + " Set up.\n" + log, data);
        }

        static void EnsureMarbleTextures(StringBuilder log)
        {
            var normal = AssetImporter.GetAtPath(MarbleDir + "/white-marble_normal-ogl.png") as TextureImporter;
            bool ready = normal != null && normal.textureType == TextureImporterType.NormalMap &&
                         AssetDatabase.LoadAssetAtPath<Material>(MarbleDir + "/WhiteMarble.mat") != null;
            if (ready) return;
            WhiteMarbleSetup.Run();
            log.AppendLine("  Ran Set Up White Marble Material (texture imports).");
        }

        static Texture2D MarbleTex(string file)
        {
            var t = AssetDatabase.LoadAssetAtPath<Texture2D>(MarbleDir + "/" + file);
            if (t != null) return t;
            string bare = Path.GetFileNameWithoutExtension(file);
            foreach (var guid in AssetDatabase.FindAssets(bare + " t:Texture2D"))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                if (Path.GetFileName(p) == file) return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
            }
            return null;
        }

        static Material EnsureStatueMaterial(string path, Color tint, float veinScale, float veinStrength, float smoothness, StringBuilder log)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                var shader = Shader.Find("Kaiju/Statue");
                if (shader == null) { Debug.LogError(Tag + " Shader Kaiju/Statue not found (Assets/Shaders/KaijuStatue.shader)."); return null; }
                mat = new Material(shader) { name = Path.GetFileNameWithoutExtension(path) };
                mat.SetColor("_BaseColor", tint);
                mat.SetFloat("_VeinScale", veinScale);
                mat.SetFloat("_VeinStrength", veinStrength);
                mat.SetFloat("_Smoothness", smoothness);
                mat.SetFloat("_NormalStrength", 1f);
                SetPlain(mat);
                AssetDatabase.CreateAsset(mat, path);
                log.AppendLine("  Made " + path + ".");
            }
            // textures only into empty slots
            Fill(mat, "_MarbleMap", MarbleTex("white-marble_albedo.png"));
            Fill(mat, "_MarbleNormal", MarbleTex("white-marble_normal-ogl.png"));
            Fill(mat, "_MarbleMask", MarbleTex("white-marble_metallic.psd"));
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static void Upgrade(Material m, string prop, float old, float now, StringBuilder log)
        {
            if (m == null || !m.HasProperty(prop) || Mathf.Abs(m.GetFloat(prop) - old) > 0.0001f) return;
            m.SetFloat(prop, now);
            EditorUtility.SetDirty(m);
            log.AppendLine("  " + m.name + ": " + prop + " " + old + " -> " + now + ".");
        }

        // Plain marble = what the White Marble material shows: albedo x white, its normal map at full strength, smoothness = map alpha x 1.
        static void SetPlain(Material m)
        {
            m.SetFloat("_CarvedVeins", 0f); m.DisableKeyword("_CARVED_VEINS");
            m.SetFloat("_PlainMarble", 1f); m.EnableKeyword("_PLAIN_MARBLE");
        }

        static void UsePlainMarble(Material m, StringBuilder log)
        {
            if (m == null || !m.HasProperty("_PlainMarble") || m.IsKeywordEnabled("_PLAIN_MARBLE")) return;   // done before: leave any later edits alone
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Smoothness", 1f);
            m.SetFloat("_NormalStrength", 1f);
            SetPlain(m);
            EditorUtility.SetDirty(m);
            log.AppendLine("  " + m.name + ": now plain White Marble (textures as supplied, no vein effects).");
        }

        static void UpgradeColor(Material m, string prop, Color old, Color now, StringBuilder log)
        {
            if (m == null || !m.HasProperty(prop)) return;
            Color c = m.GetColor(prop);
            if (Mathf.Abs(c.r - old.r) > 0.002f || Mathf.Abs(c.g - old.g) > 0.002f || Mathf.Abs(c.b - old.b) > 0.002f) return;
            m.SetColor(prop, now);
            EditorUtility.SetDirty(m);
            log.AppendLine("  " + m.name + ": " + prop + " brought up to the new default.");
        }

        static void Fill(Material m, string slot, Texture tex)
        {
            if (m.HasProperty(slot) && m.GetTexture(slot) == null && tex != null) m.SetTexture(slot, tex);
        }

        static Material EnsureGlowMaterial(StringBuilder log)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(GlowMatPath);
            if (mat != null) return mat;
            var shader = Shader.Find("Kaiju/HallGlow");
            if (shader == null) { Debug.LogError(Tag + " Shader Kaiju/HallGlow not found (Assets/Shaders/KaijuHallGlow.shader)."); return null; }
            mat = new Material(shader) { name = "HallGlow" };
            AssetDatabase.CreateAsset(mat, GlowMatPath);
            log.AppendLine("  Made " + GlowMatPath + ".");
            return mat;
        }

        static HallOfLegendsData EnsureData(StringBuilder log)
        {
            var data = AssetDatabase.LoadAssetAtPath<HallOfLegendsData>(DataPath);
            if (data != null) return data;
            Directory.CreateDirectory(Path.GetDirectoryName(DataPath));
            data = ScriptableObject.CreateInstance<HallOfLegendsData>();
            data.defaultsVersion = DefaultsVersion;
            AssetDatabase.CreateAsset(data, DataPath);
            log.AppendLine("  Made " + DataPath + ".");
            return data;
        }

        static ExpansionCharacters FindExpansion()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<FighterCatalog>(CatalogPath);
            if (catalog != null && catalog.expansion != null) return catalog.expansion;
            foreach (var guid in AssetDatabase.FindAssets("t:ExpansionCharacters"))
            {
                var e = AssetDatabase.LoadAssetAtPath<ExpansionCharacters>(AssetDatabase.GUIDToAssetPath(guid));
                if (e != null) return e;
            }
            return null;
        }

        static ArchetypeDefinition FindArchetype(string id)
        {
            foreach (var guid in AssetDatabase.FindAssets("t:ArchetypeDefinition"))
            {
                var a = AssetDatabase.LoadAssetAtPath<ArchetypeDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                if (a != null && a.Id == id) return a;
            }
            return null;
        }

        // The model prefab for a catalog id, from Prefabs/Buyable Characters: <id>.prefab, or else a form of it (SpaceRanger -> SpaceRanger_FlightMode).
        static GameObject FindBuyable(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            foreach (var dir in BuyableDirs)
            {
                var exact = AssetDatabase.LoadAssetAtPath<GameObject>(dir + "/" + id + ".prefab");
                if (exact != null) return exact;
            }
            foreach (var dir in BuyableDirs)
            {
                if (!AssetDatabase.IsValidFolder(dir)) continue;
                foreach (var guid in AssetDatabase.FindAssets(id + " t:Prefab", new[] { dir }))
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    if (Path.GetFileNameWithoutExtension(path).StartsWith(id + "_", System.StringComparison.Ordinal)) return AssetDatabase.LoadAssetAtPath<GameObject>(path);
                }
            }
            return null;
        }

        // Statues whose model prefab has gone (deleted or moved) get the one in Buyable Characters. Only empty or missing fields are filled.
        static void RelinkModels(LegendPackage pkg, ClipIndex clips, StringBuilder log)
        {
            foreach (var m in pkg.models)
            {
                if (m == null || m.prefab != null) continue;
                var found = FindBuyable(m.modelId);
                if (found == null) { log.AppendLine("  " + m.label + ": its model prefab is missing and there is none called " + m.modelId + " in Buyable Characters."); continue; }
                m.prefab = found;
                log.AppendLine("  " + m.label + ": model relinked to " + AssetDatabase.GetAssetPath(found) + ".");
            }
            foreach (var m in pkg.models) { AddDefaultProps(m, log); FillPresentationClips(m, clips, log); }
            FillKneelLines(pkg, log);
            FillKneelVoices(pkg, log);
        }

        // The lines a legend says as it kneels, per appearance (the Male and Female Farmer each have their own). Into empty lists only, so
        // hand edits are kept. The package's shared list is cleared only while it still holds exactly the first-draft lines (never edited);
        // if it holds lines of your own, the appearances are left empty so those keep being used.
        static void FillKneelLines(LegendPackage pkg, StringBuilder log)
        {
            if (pkg == null) return;
            if (pkg.kneelLines == null) pkg.kneelLines = new List<string>();
            if (LegendLines.IsFirstDraft(pkg.kneelLines, pkg.archetypeId))
            {
                pkg.kneelLines.Clear();
                if (pkg.kneelVoices != null) pkg.kneelVoices.Clear();
                log.AppendLine("  " + pkg.Name + ": first-draft shared lines removed (each appearance gets its own).");
            }
            foreach (var l in pkg.kneelLines)
                if (!string.IsNullOrEmpty(l) && l.Trim().Length > 0) { log.AppendLine("  " + pkg.Name + ": keeps its own shared lines."); return; }
            foreach (var m in pkg.models)
            {
                if (m == null) continue;
                if (m.kneelLines == null) m.kneelLines = new List<string>();
                bool any = false;
                foreach (var l in m.kneelLines) if (!string.IsNullOrEmpty(l) && l.Trim().Length > 0) { any = true; break; }
                if (any) continue;
                m.kneelLines.Clear();
                m.kneelLines.AddRange(LegendLines.For(m.modelId, pkg.archetypeId));
                log.AppendLine("  " + m.label + ": spoken lines added (" + m.kneelLines.Count + ").");
            }
        }

        // Recorded voices for the lines, into empty slots only: Assets/Audio/Legends/<id>/<id>_Kneel_01.wav (or .ogg / .mp3) is line 1, and so on.
        const string VoiceDir = "Assets/Audio/Legends";
        static readonly string[] VoiceExtensions = { ".wav", ".ogg", ".mp3" };

        static void FillKneelVoices(LegendPackage pkg, StringBuilder log)
        {
            if (pkg == null || string.IsNullOrEmpty(pkg.archetypeId) || pkg.kneelLines == null) return;
            if (pkg.kneelVoices == null) pkg.kneelVoices = new List<AudioClip>();
            while (pkg.kneelVoices.Count < pkg.kneelLines.Count) pkg.kneelVoices.Add(null);
            int found = 0;
            for (int i = 0; i < pkg.kneelLines.Count; i++)
            {
                if (pkg.kneelVoices[i] != null) continue;
                string stem = VoiceDir + "/" + pkg.archetypeId + "/" + pkg.archetypeId + "_Kneel_" + (i + 1).ToString("00");
                foreach (var ext in VoiceExtensions)
                {
                    var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(stem + ext);
                    if (clip == null) continue;
                    pkg.kneelVoices[i] = clip;
                    found++;
                    break;
                }
            }
            if (found > 0) log.AppendLine("  " + pkg.Name + ": " + found + " recorded voice line(s) linked.");
        }

        // The presentation clips (Phase B), into empty fields only: break free (the skeletons' standing awakening), walk, and a kneel
        // (the pick-up clip held at its lowest point: Kneel Time), with a plain idle as the fallback.
        static void FillPresentationClips(LegendModel m, ClipIndex clips, StringBuilder log)
        {
            if (m == null) return;
            var filled = new List<string>();
            if (m.awakenClip == null) { m.awakenClip = clips.Find("Skeletons_Awaken_Standing", m.large); if (m.awakenClip != null) filled.Add("awaken"); }
            if (m.walkClip == null) { m.walkClip = clips.Find("Walking_A", m.large); if (m.walkClip != null) filled.Add("walk"); }
            if (m.acknowledgeClip == null) { m.acknowledgeClip = clips.Find("PickUp", m.large); if (m.acknowledgeClip != null) filled.Add("kneel"); }
            if (m.presentIdleClip == null) { m.presentIdleClip = clips.Find("Idle_A", m.large); if (m.presentIdleClip != null) filled.Add("idle"); }
            if (filled.Count > 0) log.AppendLine("  " + m.label + ": presentation clips set (" + string.Join(", ", filled.ToArray()) + ").");
        }

        // Things a model wears that are separate files (the Space Ranger's helmet), added only while the statue has no props of its own.
        static void AddDefaultProps(LegendModel m, StringBuilder log)
        {
            if (m == null || m.modelId != "SpaceRanger" || (m.props != null && m.props.Count > 0)) return;
            var helmet = AssetDatabase.LoadAssetAtPath<GameObject>(SpaceRangerHelmet);
            if (helmet == null) { log.AppendLine("  Space Ranger: no helmet at " + SpaceRangerHelmet + "."); return; }
            if (m.props == null) m.props = new List<LegendProp>();
            m.props.Add(new LegendProp { model = helmet, attachTo = "head" });
            log.AppendLine("  Space Ranger: helmet added (Props, on the head bone).");
        }

        static LegendPackage MakePackage(string archetypeId, ExpansionCharacters expansion, ClipIndex clips, StringBuilder log)
        {
            var pkg = new LegendPackage { archetypeId = archetypeId, archetype = FindArchetype(archetypeId) };
            var weapon = AssetDatabase.LoadAssetAtPath<WeaponDefinition>(WeaponDir + "/Sig_" + archetypeId + ".asset");
            var missingClips = new List<string>();
            var used = new HashSet<GameObject>();
            foreach (var e in expansion.characters)
            {
                if (e == null || e.archetypeId != archetypeId) continue;
                var prefab = FindBuyable(e.id);
                if (prefab == null) prefab = e.prefab;
                if (prefab == null || !used.Add(prefab)) continue;   // no model of its own, or the same model as an earlier entry
                Pose pose;
                if (!Poses.TryGetValue(e.id, out pose)) pose = new Pose { label = e.id.Replace('_', ' '), clip = "Idle_A" };
                var m = new LegendModel
                {
                    label = pose.label,
                    modelId = e.id,
                    prefab = prefab,
                    large = e.large,
                    statueClip = clips.Find(pose.clip, e.large),
                    statueTime = pose.time,
                    pedestalPosition = new Vector2(pose.x, 0f),
                    yaw = pose.yaw,
                    displayWeapon = weapon,
                    weaponEuler = pose.weaponEuler,
                    weaponOffset = pose.weaponOffset,
                    offhandEuler = pose.offhandEuler,
                    offhandOffset = pose.offhandOffset,
                };
                if (m.statueClip == null) missingClips.Add(pose.clip);
                AddDefaultProps(m, log);
                FillPresentationClips(m, clips, log);
                pkg.models.Add(m);
            }
            FillKneelLines(pkg, log);
            FillKneelVoices(pkg, log);
            if (pkg.models.Count == 0) { log.AppendLine("  " + archetypeId + ": no model prefab in Buyable Characters or ExpansionCharacters, so no package."); return null; }
            // a single model stands in the middle of its pedestal
            if (pkg.models.Count == 1) { pkg.models[0].pedestalPosition = Vector2.zero; pkg.models[0].yaw = 0f; }
            var labels = new List<string>();
            foreach (var m in pkg.models) labels.Add(m.label);
            log.AppendLine("  Added " + pkg.Name + ": " + string.Join(", ", labels.ToArray()) + (weapon != null ? " (holding " + weapon.name + ")" : "") +
                           (missingClips.Count > 0 ? ". Clip(s) not found, left empty: " + string.Join(", ", missingClips.ToArray()) : "") + ".");
            return pkg;
        }

        // Every clip in the KayKit rig files, by name. Large models look in Rig_Large first (their own proportions), then Rig_Medium (Humanoid clips
        // work on every Humanoid model).
        sealed class ClipIndex
        {
            readonly Dictionary<string, AnimationClip> _medium = new Dictionary<string, AnimationClip>();
            readonly Dictionary<string, AnimationClip> _large = new Dictionary<string, AnimationClip>();

            public ClipIndex()
            {
                Load(RigMedium, _medium);
                Load(RigLarge, _large);
            }

            static void Load(string folder, Dictionary<string, AnimationClip> into)
            {
                if (!AssetDatabase.IsValidFolder(folder)) return;
                foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { folder }))
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    foreach (var o in AssetDatabase.LoadAllAssetsAtPath(path))
                    {
                        var c = o as AnimationClip;
                        if (c == null || c.name.StartsWith("__preview__")) continue;
                        if (!into.ContainsKey(c.name)) into.Add(c.name, c);
                    }
                }
            }

            public AnimationClip Find(string name, bool large)
            {
                if (string.IsNullOrEmpty(name)) return null;
                AnimationClip c;
                if (large && _large.TryGetValue(name, out c)) return c;
                if (_medium.TryGetValue(name, out c)) return c;
                if (_large.TryGetValue(name, out c)) return c;
                return null;
            }
        }

        // ------------------------------------------------------------------ the preview scene
        [MenuItem("Tools/Kaiju/Shop/Hall of Legends/Open Preview Scene")]
        public static void OpenPreviewScene()
        {
            var data = AssetDatabase.LoadAssetAtPath<HallOfLegendsData>(DataPath);
            if (data == null)
            {
                if (!EditorUtility.DisplayDialog("Hall of Legends", "There is no Hall of Legends asset yet. Run Set Up Hall of Legends first?", "Set Up", "Cancel")) return;
                Run();
                data = AssetDatabase.LoadAssetAtPath<HallOfLegendsData>(DataPath);
                if (data == null) return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            bool exists = File.Exists(ScenePath);
            var scene = exists ? EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single)
                               : EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            HallOfLegendsPreview preview = null;
            foreach (var root in scene.GetRootGameObjects())
            {
                preview = root.GetComponentInChildren<HallOfLegendsPreview>(true);
                if (preview != null) break;
            }
            bool changed = false;
            if (preview == null)
            {
                var go = new GameObject("Hall of Legends Preview");
                preview = go.AddComponent<HallOfLegendsPreview>();
                changed = true;
                var cam = Camera.main;
                if (cam != null)
                {
                    cam.transform.position = new Vector3(0f, 7f, -12f);
                    cam.transform.rotation = Quaternion.LookRotation(new Vector3(0f, 1.5f, 4f) - cam.transform.position, Vector3.up);
                    cam.fieldOfView = 50f;
                }
            }
            // only empty fields are filled; the show mode, group and highlight you picked stay
            if (preview.data == null) { preview.data = data; changed = true; }
            if (preview.expansion == null) { preview.expansion = FindExpansion(); changed = true; }

            if (!exists)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
                EditorSceneManager.SaveScene(scene, ScenePath);
            }
            else if (changed)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
            preview.Rebuild();
            Selection.activeObject = data;
            Debug.Log(Tag + " Preview scene open. Select the HallOfLegends asset and change any statue's clip, time, position or the layout: the hall rebuilds at once. " +
                      "On the 'Hall of Legends Preview' object: Show (Everything / ReleasedModels / Off), Group, Highlight.", preview);
        }
    }
}
