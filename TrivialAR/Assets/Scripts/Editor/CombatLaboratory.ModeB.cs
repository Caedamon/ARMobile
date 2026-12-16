#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Combat;
using Fighters;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Weaponary;

// Put in Assets/Scripts/Editor/   (second part of CombatLaboratory.cs)
// Combat Laboratory, Mode B (runtime): the "Run in Mode B" button of Tools > Kaiju > Testing > Combat Laboratory.
//  1. Builds the preset's encounters exactly as Mode A does, and turns each fighter into a throwaway FighterData (never a roster hero).
//  2. Opens Assets/Scenes/Lab/CombatLab.unity (made the first time: camera, light, one CombatLabRuntime object). Asks first if the open scene has
//     unsaved changes. Your game scenes are not changed.
//  3. Enters Play mode: CombatLabRuntime spawns the real arena prefab once per fight and lets FighterBrain fight, then leaves Play mode.
//  4. Back in Edit mode the raw results become LabReports/labB_<preset>_<time>.csv, _fights.csv, .json and .html (same layout as Mode A).
// Mode B never edits the StatTuning asset, so presets that change K or the weapon scaling (I, Defence Sweep, overrides) run in Mode A only.
namespace KaijuTools
{
    public sealed partial class CombatLaboratory
    {
        const string LabSceneFolder = "Assets/Scenes/Lab";
        const string LabScenePath = "Assets/Scenes/Lab/CombatLab.unity";
        const string PendingKey = "KaijuTools.CombatLab.PendingModeB";
        static readonly int[] RuntimeFightCounts = { 1, 5, 10, 25, 100 };

        [SerializeField] int _bFightsIndex = 2;
        [SerializeField] bool _bEquip = true;
        [SerializeField] bool _bNewStats = true;
        [SerializeField] bool _bStandardMagic;   // Magic1: wands and staves cast in the Standard Arena for the run (off = all melee, as before)
        [SerializeField] float _bTimeScale = 5f;   // Carl's guideline: 5x is the Mode B default
        [SerializeField] float _bTimeout = 60f;
        [SerializeField] bool _bMute = true;
        [SerializeField] bool _bTrace;
        [SerializeField] bool _bCompareA = true;
        [SerializeField] bool _b2Mirror = true;
        static readonly int[] B2Levels = { 1, 10, 20, 30, 40, 50, 60, 70, 80, 90, 100 };
        const int B2FightsPerLevel = 100;

        void ModeBGui()
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Mode B: real fights in Play mode", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Spawns the real arena in a lab scene, one fight at a time: walking, weapon pickup, AI, skills, projectiles. "
                                    + "Timing-dependent. Uses the StatTuning asset as it is. No rewards, saves, graves or Codex progress.", MessageType.None);
            _bFightsIndex = EditorGUILayout.Popup("Fights per encounter", _bFightsIndex, RuntimeFightCounts.Select(c => c.ToString()).ToArray());
            _bEquip = EditorGUILayout.Toggle("Start holding the weapon", _bEquip);
            _bNewStats = EditorGUILayout.Toggle("New stats for this run", _bNewStats);
            _bStandardMagic = EditorGUILayout.Toggle(new GUIContent("Magic in the Standard Arena", "For this run only: wands and staves cast Magical bolts (ExpansionSettings > Ranged Profiles). Off = every weapon fights in melee, as in all earlier runs. The StatTuning asset is not changed."), _bStandardMagic);
            _bTimeScale = EditorGUILayout.Slider("Time scale", _bTimeScale, 1f, 10f);
            EditorGUILayout.HelpBox("Speed guide (validated 14 Dec 2026): 5x default for combat balancing; 8x large statistical sweeps where precise timing is not essential; "
                                    + "2x timing-sensitive skill, regeneration and cooldown tests; 1x final gameplay verification; 10x experimental only, never for timing.",
                                    _bTimeScale > 8f ? MessageType.Warning : MessageType.None);
            _bTimeout = EditorGUILayout.Slider("Timeout (s)", _bTimeout, 10f, 300f);
            _bMute = EditorGUILayout.Toggle("Mute", _bMute);
            _bCompareA = EditorGUILayout.Toggle(new GUIContent("Also run Mode A on the same fighters", "Runs the mathematical estimate on exactly the same fighters and seeds and adds a Mode A against Mode B table to the report."), _bCompareA);
            _bTrace = EditorGUILayout.Toggle(new GUIContent("Event trace (big files)", "Writes every combat event of every fight, in order, into the raw results. Use it for a few fights."), _bTrace);
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
                if (GUILayout.Button("Run in Mode B (Play mode, real fights)", GUILayout.Height(24))) RunModeB();

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Mode B-2: level sweep", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(B2FightsPerLevel + " real fights at each of levels " + string.Join(", ", B2Levels.Select(l => l.ToString()).ToArray())
                                    + " (" + B2FightsPerLevel * B2Levels.Length + " fights), one combined report. Uses the hero below (and the enemy below unless Mirror is on), "
                                    + "with the time scale, weapon, new stats, timeout and mute settings above. The preset is ignored.", MessageType.None);
            _b2Mirror = EditorGUILayout.Toggle("Mirror (hero against a copy)", _b2Mirror);
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
                if (GUILayout.Button("Run Mode B-2 (level sweep)", GUILayout.Height(24))) RunModeB2();

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Speed validation", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("The hero below against a copy of itself at levels " + string.Join(", ", SpeedLevels.Select(l => l.ToString()).ToArray()) + ", the fights per encounter above at each of "
                                    + string.Join(", ", SpeedScales.Select(s => s + "x").ToArray()) + " (1x is the reference). The report compares each speed with 1x and names the fastest speed that "
                                    + "matches it at every level. 25 fights or more per encounter recommended.", MessageType.None);
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
                if (GUILayout.Button("Run speed validation", GUILayout.Height(24))) RunSpeedValidation();

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Weapon scaling comparison (A, B, E)", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("The hero below with a Low, Normal, Magical and Legendary weapon against the same fighter with a Normal one, at levels "
                                    + string.Join(", ", ScalingLevels.Select(l => l.ToString()).ToArray()) + ", under alternatives A, B and E (48 encounters x the fights above). "
                                    + "The alternative is set for the lab run only; the StatTuning asset and the game keep theirs. Repeat with other archetypes and weapon categories.", MessageType.None);
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
                if (GUILayout.Button("Run weapon scaling comparison", GUILayout.Height(24))) RunScalingComparison();

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Weapon scaling validation (B, E)", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(string.Join(", ", ValidationArchetypes) + " at levels " + string.Join(", ", ValidationLevels.Select(l => l.ToString()).ToArray())
                                    + ": Low, Magical and Legendary against Normal under B and E, " + ValidationFights + " fights each at 5x, new stats on, archetype skills off ("
                                    + ValidationArchetypes.Length * ValidationLevels.Length * 2 * 3 * ValidationFights + " fights). Both sides: the same archetype, attributes, growth and proficiency "
                                    + "(built from the same seed). Weapon, policy, history, cap and the other settings come from the hero below. The fight count and time scale above are ignored.", MessageType.None);
            _validationArchetypes = EditorGUILayout.TextField(new GUIContent("Archetypes (comma-separated)", "Archetype ids, asset names or display names. The lab ignores player-only and enemy-only rules: any archetype with a model can fill both sides."), _validationArchetypes);
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
                if (GUILayout.Button("Run weapon scaling validation", GUILayout.Height(24))) RunScalingValidation();

            CrossGui();
        }

        [SerializeField] string _validationArchetypes = "Skeleton_Warrior, Robot_One";
        string[] ValidationArchetypes { get { return (_validationArchetypes ?? "").Split(',').Select(x => x.Trim()).Where(x => x.Length > 0).ToArray(); } }
        static readonly int[] ValidationLevels = { 1, 30, 100 };
        const int ValidationFights = 25;

        /// <summary>Targeted validation of B and E on three more archetypes, skills off. Names "Ninja E L30 Legendary vs Normal" feed the scaling tables.</summary>
        void RunScalingValidation()
        {
            if (_overrideScaling || _k > 0f) { _summary = "Turn off the K and weapon-scaling overrides first: this suite sets the alternative itself, for the lab run only."; return; }
            if (!_bNewStats) { _summary = "Turn on \"New stats for this run\" first: this validation runs with the new combat statistics."; return; }
            var all = Archetypes();
            var list = new List<Encounter>();
            var missing = new List<string>();
            var oneSided = new List<string>();
            var arenaForCheck = FindArenaPrefab();
            var catalogForCheck = arenaForCheck != null ? arenaForCheck.GetComponent<ArenaFighterSpawner>().catalog : null;
            foreach (var name in ValidationArchetypes)
            {
                var arch = all.FirstOrDefault(x => string.Equals(x.name, name, System.StringComparison.OrdinalIgnoreCase) || string.Equals(x.Id, name, System.StringComparison.OrdinalIgnoreCase)
                                                    || string.Equals(x.displayName, name, System.StringComparison.OrdinalIgnoreCase));
                if (arch == null) { missing.Add(name); continue; }
                bool hasPlayer = SpawnableModel(catalogForCheck, arch, true) != null, hasEnemy = SpawnableModel(catalogForCheck, arch, false) != null;
                if (!hasPlayer || !hasEnemy) { oneSided.Add(name + (hasPlayer ? " (player only)" : hasEnemy ? " (enemy only)" : " (no model)")); continue; }
                foreach (var m in new[] { WeaponScaling.B_QualityOnSomePower, WeaponScaling.E_QualityOnAll })
                    foreach (int level in ValidationLevels)
                        foreach (var q in new[] { WeaponQuality.Low, WeaponQuality.Magical, WeaponQuality.Legendary })
                        {
                            var a = _hero.Copy(); a.archetype = arch; a.level = level; a.quality = q; a.sameSeedAsHero = false;
                            a.skills = new List<string>();
                            if (arch.skills != null) foreach (var s in arch.skills) if (s.skill != null) a.SetSkill(s.skill.Id, -1);
                            var b = a.Copy(); b.quality = WeaponQuality.Normal; b.sameSeedAsHero = true;
                            list.Add(new Encounter { name = name + " " + m.ToString().Substring(0, 1) + " L" + level + " " + q + " vs Normal", a = a, b = b, fights = ValidationFights,
                                                     overrideScaling = true, scaling = m, runtimeTimeScale = 5f });
                        }
            }
            if (missing.Count > 0 || oneSided.Count > 0)
            {
                _summary = (missing.Count > 0 ? "Archetype not found: " + string.Join(", ", missing.ToArray()) + ". " : "")
                         + (oneSided.Count > 0 ? "Cannot fill both sides: " + string.Join(", ", oneSided.ToArray()) + ". " : "") + "Nothing was run.";
                return;
            }
            StartModeB(list, "WeaponScaling_Validation_BE", ValidationFights);
        }

        static readonly int[] ScalingLevels = { 1, 20, 50, 100 };
        static readonly WeaponScaling[] ScalingAlternatives = { WeaponScaling.A_QualityOnWeapon, WeaponScaling.B_QualityOnSomePower, WeaponScaling.E_QualityOnAll };

        /// <summary>Weapon scaling comparison (A, B, E): Low, Magical and Legendary against Normal and a Normal mirror, same fighter otherwise. The asset is never changed:
        /// the runtime sets StatTuning.LabScaling for each match and clears it afterwards.</summary>
        void RunScalingComparison()
        {
            if (_overrideScaling || _k > 0f) { _summary = "Turn off the K and weapon-scaling overrides first: this suite sets the alternative itself, for the lab run only."; return; }
            int fights = Mathf.Max(10, RuntimeFightCounts[Mathf.Clamp(_bFightsIndex, 0, RuntimeFightCounts.Length - 1)]);
            var list = new List<Encounter>();
            foreach (var m in ScalingAlternatives)
                foreach (int level in ScalingLevels)
                    foreach (var q in new[] { WeaponQuality.Normal, WeaponQuality.Low, WeaponQuality.Magical, WeaponQuality.Legendary })
                    {
                        var a = _hero.Copy(); a.level = level; a.quality = q;
                        var b = _hero.Copy(); b.level = level; b.quality = WeaponQuality.Normal;
                        list.Add(new Encounter { name = m.ToString().Substring(0, 1) + " L" + level + " " + q + " vs Normal", a = a, b = b, fights = fights, overrideScaling = true, scaling = m });
                    }
            StartModeB(list, "WeaponScaling_ABE", fights);
        }

        static bool SpeedSuffixName(string n) { return n != null && n.StartsWith("mirror L") && n.EndsWith("x"); }

        static readonly int[] SpeedLevels = { 1, 30, 100 };
        static readonly float[] SpeedScales = { 1f, 2f, 5f, 8f, 10f };

        void RunSpeedValidation()
        {
            if (_overrideScaling || _k > 0f) { _summary = "Mode B uses the StatTuning asset as it is: turn off the K and weapon-scaling overrides first."; return; }
            int fights = Mathf.Max(10, RuntimeFightCounts[Mathf.Clamp(_bFightsIndex, 0, RuntimeFightCounts.Length - 1)]);
            var list = new List<Encounter>();
            foreach (int level in SpeedLevels)
                foreach (float s in SpeedScales)
                {
                    var a = _hero.Copy(); a.level = level;
                    list.Add(new Encounter { name = "mirror L" + level + " @" + s.ToString("0", System.Globalization.CultureInfo.InvariantCulture) + "x", a = a, b = a.Copy(), fights = fights, runtimeTimeScale = s });
                }
            StartModeB(list, "SpeedValidation", fights);
        }

        void RunModeB2()
        {
            if (_overrideScaling || _k > 0f) { _summary = "Mode B uses the StatTuning asset as it is: turn off the K and weapon-scaling overrides first."; return; }
            var list = new List<Encounter>();
            foreach (int level in B2Levels)
            {
                var a = _hero.Copy(); a.level = level;
                var b = _b2Mirror ? a.Copy() : _enemy.Copy();
                if (!_b2Mirror) b.level = level;
                list.Add(new Encounter { name = (_b2Mirror ? "mirror L" : "L") + level, a = a, b = b, fights = B2FightsPerLevel });
            }
            StartModeB(list, "B2_LevelSweep" + (_b2Mirror ? "_Mirror" : ""), B2FightsPerLevel);
        }

        void RunModeB()
        {
            if (_preset == Preset.I_WeaponQuality || _preset == Preset.DefenceSweep || _overrideScaling || _k > 0f)
            {
                _summary = "Mode B uses the StatTuning asset as it is and never edits it, so presets and overrides that change K or the weapon scaling "
                         + "(I, Defence Sweep) run in Mode A only. To compare them in Mode B, set the asset by hand and run Custom.";
                return;
            }
            var all = Archetypes();
            int fights = RuntimeFightCounts[Mathf.Clamp(_bFightsIndex, 0, RuntimeFightCounts.Length - 1)];
            if (all.Count == 0) { _summary = "Both archetypes need base stats."; return; }
            StartModeB(BuildPreset(_preset, all, fights), _preset.ToString(), fights);
        }

        void StartModeB(List<Encounter> encounters, string presetName, int fights)
        {
            if (encounters.Count == 0 || encounters.Any(e => e.a.archetype == null || e.b.archetype == null || !e.a.archetype.HasBaseStats || !e.b.archetype.HasBaseStats))
            { _summary = "Both archetypes need base stats."; return; }

            foreach (var e in encounters) e.fights = Mathf.Min(e.fights, fights);
            int total = encounters.Sum(e => e.fights);
            if (total > 200 && !EditorUtility.DisplayDialog("Combat Laboratory", total + " real fights at about 12 seconds of game time each (divide by the time scale) will take a while. Start?", "Start", "Cancel")) return;

            var arena = FindArenaPrefab();
            if (arena == null) { _summary = "No prefab with an ArenaFighterSpawner was found."; return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            OpenOrCreateLabScene();

            var runner = Object.FindFirstObjectByType<CombatLabRuntime>();
            if (runner == null) runner = new GameObject("CombatLab").AddComponent<CombatLabRuntime>();

            var t = StatTuning.Current;
            var p = GrowthProfile.Current;
            var qc = WeaponQualityConfig.Current;
            runner.arenaPrefab = arena;
            runner.matches.Clear();
            runner.heroCalculatedHp.Clear();
            runner.enemyCalculatedHp.Clear();
            var skipped = new List<string>();
            for (int i = 0; i < encounters.Count; i++)
            {
                var e = encounters[i];
                int seed = e.runtimeTimeScale > 0f && SpeedSuffixName(e.name) ? _seed + 7919 * (i / SpeedScales.Length) : _seed + 7919 * i;   // speed validation: the same fighters and seeds at every speed
                if (e.useSeed) seed = e.seed;   // speed check: the seed recorded by the run it replays
                var catalog = arena.GetComponent<ArenaFighterSpawner>().catalog;
                string heroModel = SpawnableModel(catalog, e.a.archetype, true), enemyModel = SpawnableModel(catalog, e.b.archetype, false);
                if (heroModel == null || enemyModel == null)   // that archetype does not exist on that side (player-only or enemy-only): never invented
                {
                    skipped.Add(e.name + " (" + (heroModel == null ? e.a.archetype.Id + " has no player version" : "") + (heroModel == null && enemyModel == null ? ", " : "")
                                + (enemyModel == null ? e.b.archetype.Id + " has no enemy version" : "") + ")");
                    continue;
                }
                var fa = Build(e.a, "Hero", t, p, qc, seed);
                var fb = Build(e.b, "Enemy", t, p, qc, EnemySeed(e.b, seed));
                runner.matches.Add(new CombatLabRuntime.Match
                {
                    name = e.name,
                    heroJson = JsonUtility.ToJson(ToData(fa, e.a, "Hero", heroModel)),
                    enemyJson = JsonUtility.ToJson(ToData(fb, e.b, "Enemy", enemyModel)),
                    heroSide = EditorJsonUtility.ToJson(e.a),
                    enemySide = EditorJsonUtility.ToJson(e.b),
                    heroWeapon = e.a.weapon, enemyWeapon = e.b.weapon,
                    heroQuality = e.a.quality, enemyQuality = e.b.quality,
                    fights = e.fights,
                    seed = seed,
                    timeScale = e.runtimeTimeScale,
                    scaling = e.overrideScaling ? (int)e.scaling : -1,
                    heroDisabledSkills = DisabledSkills(e.a),
                    enemyDisabledSkills = DisabledSkills(e.b),
                    key = ReplayKey(e),
                });
                runner.heroCalculatedHp.Add(fa.maxHp);
                runner.enemyCalculatedHp.Add(fb.maxHp);
            }
            if (runner.matches.Count == 0) { _summary = "No encounter could be set up (archetypes without models)."; return; }

            string stamp = System.DateTime.Now.ToString("yyyyMMdd_HHmmss", System.Globalization.CultureInfo.InvariantCulture);
            string dir = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "LabReports");
            runner.resultPath = Path.Combine(dir, "labB_" + presetName + "_" + stamp + "_raw.json");
            runner.equipAtStart = _bEquip;
            runner.newStats = _bNewStats;
            runner.standardMagic = _bStandardMagic;
            runner.timeScale = _bTimeScale;
            runner.timeoutSeconds = _bTimeout;
            runner.mute = _bMute;
            runner.traceEvents = _bTrace;
            runner.exitPlayModeWhenDone = true;
            EditorUtility.SetDirty(runner);
            EditorSceneManager.MarkSceneDirty(runner.gameObject.scene);
            EditorSceneManager.SaveScene(runner.gameObject.scene);

            EditorPrefs.SetString(PendingKey, string.Join("|", new[] { runner.resultPath, presetName, _seed.ToString(), stamp, _bCompareA ? "A" : "" }));
            _summary = "Mode B running: " + runner.matches.Count + " encounters, " + runner.matches.Sum(m => m.fights) + " fights. The report is written when Play mode ends."
                     + (skipped.Count > 0 ? "\nSkipped: " + string.Join("; ", skipped.ToArray()) + ". The hero side needs a player version, the enemy side an enemy version." : "");
            EditorApplication.isPlaying = true;
        }

        /// <summary>A throwaway FighterData for the runtime: the Laboratory's attributes, level, quality and growth (already initialised, so nothing is estimated or backed up).</summary>
        /// <summary>The first of the archetype's models that the catalog can spawn on that side (hero = player prefab, enemy = enemy prefab), or null.</summary>
        static string SpawnableModel(FighterCatalog catalog, ArchetypeDefinition a, bool hero)
        {
            if (catalog == null || a == null || a.modelIds == null) return null;
            foreach (var id in a.modelIds)
            {
                var m = catalog.Find(id);
                if (m != null && (m.playerPrefab != null || m.enemyPrefab != null)) return id;   // the lab ignores player-only and enemy-only rules (ArenaFighterSpawner.LabAnySidePrefab)
            }
            return null;
        }

        static FighterData ToData(LabFighter f, Side s, string label, string modelId)
        {
            var g = f.growth;
            var d = new FighterData
            {
                displayName = "Lab " + label + " " + f.archetype,
                modelId = modelId,
                tier = f.tier,
                originalTier = (int)f.tier,
                might = f.attr[0], ego = f.attr[1], education = f.attr[2], insight = f.attr[3],
                luck = f.luck,
                level = f.level,
                hasPreferredClass = true,
                preferredClass = s.weapon != null ? s.weapon.weaponClass : WeaponClass.OneHand,
                growth = new HeroGrowth
                {
                    hp = g.hp, physical = g.physical, magical = g.magical, healing = g.healing, armour = g.armour, resistance = g.resistance,
                    lastGrowthLevel = f.level, profileVersion = GrowthProfile.Current.version, origin = (int)GrowthOrigin.Native,
                },
            };
            if (f.prof > 0f) ProgressionRules.GrantProfLevel(d, f.style, Mathf.RoundToInt(f.prof));
            if (s.archetype != null && s.archetype.skills != null)   // talent ranks as set in the window (off = DisabledSkills)
                foreach (var e in s.archetype.skills)
                {
                    if (e.skill == null) continue;
                    int v = s.SkillSetting(e.skill.Id);
                    if (v >= 1) d.skillRanks.Add(new SkillRankEntry { id = e.skill.Id, rank = Mathf.Min(v, TalentRules.MaxRankOf(e.skill)) });
                }
            return d;
        }

        /// <summary>Skills switched off for the test (innate ones included): the runtime leaves them out of this fighter's SkillRunner.</summary>
        static List<string> DisabledSkills(Side s)
        {
            var l = new List<string>();
            if (s.archetype == null || s.archetype.skills == null) return l;
            foreach (var e in s.archetype.skills)
                if (e.skill != null && s.SkillSetting(e.skill.Id) == -1) l.Add(e.skill.Id);
            return l;
        }

        static GameObject FindArenaPrefab()
        {
            GameObject best = null;
            foreach (var guid in AssetDatabase.FindAssets("t:Prefab"))
            {
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
                if (go == null || go.GetComponent<ArenaFighterSpawner>() == null) continue;
                if (best == null || go.name.Contains("Arena")) best = go;
            }
            return best;
        }

        static void OpenOrCreateLabScene()
        {
            if (File.Exists(LabScenePath)) { EditorSceneManager.OpenScene(LabScenePath, OpenSceneMode.Single); return; }
            if (!AssetDatabase.IsValidFolder("Assets/Scenes")) AssetDatabase.CreateFolder("Assets", "Scenes");
            if (!AssetDatabase.IsValidFolder(LabSceneFolder)) AssetDatabase.CreateFolder("Assets/Scenes", "Lab");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);   // camera and light
            var cam = Camera.main;
            if (cam != null)
            {
                cam.transform.position = new Vector3(0f, 0.9f, -1.8f);
                cam.transform.LookAt(new Vector3(0f, 0.2f, 0f));
                cam.nearClipPlane = 0.01f;
            }
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            floor.name = "LabFloor";
            Object.DestroyImmediate(floor.GetComponent<Collider>());
            floor.transform.position = new Vector3(0f, -0.004f, 0f);
            floor.transform.localScale = new Vector3(2.5f, 0.003f, 2.5f);
            new GameObject("CombatLab").AddComponent<CombatLabRuntime>();
            EditorSceneManager.SaveScene(scene, LabScenePath);
        }

        // ------------------------------------------------------------------ back in Edit mode: the report

        [InitializeOnLoadMethod]
        static void HookModeB()
        {
            EditorApplication.playModeStateChanged -= OnPlayMode;
            EditorApplication.playModeStateChanged += OnPlayMode;
        }

        static void OnPlayMode(PlayModeStateChange s)
        {
            if (s == PlayModeStateChange.EnteredEditMode) FinishModeB();
        }

        static void FinishModeB()
        {
            string pending = EditorPrefs.GetString(PendingKey, "");
            if (string.IsNullOrEmpty(pending)) return;
            EditorPrefs.DeleteKey(PendingKey);
            var parts = pending.Split('|');
            if (parts.Length < 4) return;
            string raw = parts[0], preset = parts[1], stamp = parts[3];
            int seed;
            int.TryParse(parts[2], out seed);
            if (!File.Exists(raw)) { Debug.LogWarning("[Lab] Mode B stopped before it finished: no results to report."); return; }

            var res = JsonUtility.FromJson<CombatLabRuntime.Results>(File.ReadAllText(raw));
            var runner = Object.FindFirstObjectByType<CombatLabRuntime>();
            if (res == null || runner == null) { Debug.LogWarning("[Lab] Mode B results found but the lab scene is not open: " + raw); return; }
            if (!string.IsNullOrEmpty(res.error)) Debug.LogWarning("[Lab] Mode B: " + res.error);

            var t = StatTuning.Current;
            var p = GrowthProfile.Current;
            var qc = WeaponQualityConfig.Current;
            var list = new List<Encounter>();
            foreach (var m in runner.matches)
            {
                var e = new Encounter { name = m.name, a = new Side(), b = new Side(), seed = m.seed, overrideScaling = m.scaling >= 0, scaling = m.scaling >= 0 ? (WeaponScaling)m.scaling : WeaponScaling.A_QualityOnWeapon };
                EditorJsonUtility.FromJsonOverwrite(m.heroSide, e.a);
                EditorJsonUtility.FromJsonOverwrite(m.enemySide, e.b);
                if (e.a.archetype != null && e.b.archetype != null)
                {
                    e.fa = Build(e.a, "Hero", t, p, qc, m.seed);
                    e.fb = Build(e.b, "Enemy", t, p, qc, EnemySeed(e.b, m.seed));
                }
                list.Add(e);
            }
            foreach (var f in res.fights)
            {
                if (f.match < 0 || f.match >= list.Count) continue;
                var e = list[f.match];
                e.fights++;
                e.durations.Add(f.duration);
                if (f.timeout) e.timeouts++;
                if (f.winner == 1) { e.winsA++; e.hpLeftWinner += f.hero.hpLeft / Mathf.Max(1f, f.hero.maxHp); }
                else if (f.winner == 2) { e.winsB++; e.hpLeftWinner += f.enemy.hpLeft / Mathf.Max(1f, f.enemy.maxHp); }
                else e.draws++;
                var ta = ToTally(f.hero, f.winner == 1);
                var tb = ToTally(f.enemy, f.winner == 2);
                e.ta.Add(ta); e.tb.Add(tb);
                e.log.Add(new Fight { winner = f.winner, duration = f.duration, timeout = f.timeout, hpLeftA = f.hero.hpLeft, hpLeftB = f.enemy.hpLeft, a = ta, b = tb });
            }
            var done = list.Where(e => e.fights > 0 && e.fa != null && e.fb != null).ToList();
            if (done.Count == 0) { Debug.LogWarning("[Lab] Mode B: no fight finished. " + res.error); return; }

            string dir = Path.GetDirectoryName(raw);
            string stem = Path.Combine(dir, "labB_" + preset + "_" + stamp);
            _runtimeReport = true;
            try
            {
                string summary = Summary(done, preset, seed, 0, false)
                               + "\nTime scale " + res.timeScale + (res.timeScale > 1f ? " (not yet checked against real time)" : "") + ", new stats " + (res.newStats ? "on" : "off")
                               + ", " + (res.equipAtStart ? "fighters start holding the weapon" : "weapons picked up from the floor") + "."
                               + FirstHitLine(res)
                               + MagicLine(res)
                               + (res.newStats ? "" : "\nMax HP shows what the fighters really had. Physical, armour and resistance show the new-stats plan; this run used the old rules.");
                var names = res.matchNames != null && res.matchNames.Count > 0 ? res.matchNames : runner.matches.Select(m => m.name).ToList();
                var analysis = AnalyseB(res, names, res.heroCalculatedHp, res.enemyCalculatedHp);
                int flagged = analysis.Sum(a => a.longFights.Count), warned = analysis.Sum(a => a.warnings.Count);
                summary += "\nReport schema " + ReportSchema + ". Hits to kill (won fights only): " + HitsLine(analysis.SelectMany(a => a.WinHits).ToList())
                         + ". Fights with 20 s or more of active combat: " + flagged + "." + (warned > 0 ? " Warnings: " + warned + " (see the report)." : "");
                string compareA = "";
                if (parts.Length > 4 && parts[4] == "A")
                {
                    // Mode A on exactly the same fighters: the same sides and the same seeds Mode B built them with
                    var aList = new List<Encounter>();
                    for (int i = 0; i < runner.matches.Count; i++)
                    {
                        var src = list[i];
                        if (src.a.archetype == null || src.b.archetype == null || src.fights == 0) continue;
                        aList.Add(new Encounter { name = src.name, a = src.a.Copy(), b = src.b.Copy(), fights = Mathf.Max(src.fights, 100), seed = runner.matches[i].seed,
                                                  overrideScaling = src.overrideScaling, scaling = src.scaling });
                    }
                    string aSummary;
                    string aFile = Run(aList, "AvsB_" + preset, seed, stamp, false, true, out aSummary);
                    compareA = CompareAB(aList.Where(x => x.fa != null).ToList(), analysis, aFile);
                    if (aFile != null) summary += "\nMode A on the same fighters: " + Path.GetFileName(aFile);
                }
                Dictionary<float, bool> speedPass;
                float fastest = FastestValidated(analysis, out speedPass);
                if (fastest > 0f) summary += "\nSpeed validation: fastest speed that matches 1x at every level = " + fastest.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + "x.";
                File.WriteAllText(stem + ".csv", EncounterCsv(done, p));
                File.WriteAllText(stem + "_fights.csv", FightCsv(done));
                File.WriteAllText(stem + "_analysis.csv", AnalysisCsvB(analysis));
                File.WriteAllText(stem + ".json", "{\"reportSchema\":" + ReportSchema + ",\"analysis\":" + AnalysisJsonB(analysis, res, Path.GetFileName(raw)) + "," + Json(done, preset, seed, p, t).Substring(1));
                string speedCheck = "";
                if (preset.StartsWith(SpeedCheckPrefix))   // 2x against 5x: the same configurations and seeds as the run it replays
                {
                    string srcRaw = EditorPrefs.GetString(SpeedCheckSourceKey, "");
                    EditorPrefs.DeleteKey(SpeedCheckSourceKey);
                    string line;
                    speedCheck = SpeedCheckReport(res, srcRaw, stem, out line);
                    summary += "\n" + line;
                }
                File.WriteAllText(stem + ".html", Html(done, preset, seed, p, t, summary).Replace("<pre class=\"note\">", speedCheck + AnalysisHtmlB(analysis, res) + CrossHtml(analysis, done, LoadCrossBaseline(dir, preset), CrossBaselineFile) + compareA + "<pre class=\"note\">"));
                Debug.Log("[Lab] " + summary + "\n" + stem + ".html");
                foreach (var w in Resources.FindObjectsOfTypeAll<CombatLaboratory>()) { w._summary = summary; w.Repaint(); }
            }
            finally { _runtimeReport = false; }
            EditorUtility.RevealInFinder(stem + ".html");
        }

        // Duration counts from spawn, as the game does (arrival portal, approach, pickup). This is the part after the first blow.
        static string FirstHitLine(CombatLabRuntime.Results res)
        {
            var d = res.fights.Where(f => f.firstHitAt >= 0f).Select(f => f.duration - f.firstHitAt).OrderBy(x => x).ToList();
            if (d.Count == 0) return "";
            return "\nFrom the first blow to the end: median " + Pct(d, 0.5f).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)
                 + " s (p10 " + Pct(d, 0.1f).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + ", p90 " + Pct(d, 0.9f).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)
                 + "); first blow after a median " + Pct(res.fights.Where(f => f.firstHitAt >= 0f).Select(f => f.firstHitAt).OrderBy(x => x).ToList(), 0.5f).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " s.";
        }

        static Tally ToTally(CombatLabRuntime.SideResult s, bool won)
        {
            var t = new Tally
            {
                attempts = 0, landed = s.hits, dodged = s.dodges, blocked = s.blocks, kills = won ? 1 : 0,   // attempts are not measured: never filled with landed hits
                damage = s.damage + s.overkill, overkill = s.overkill, physical = s.damage + s.overkill,          // calculated damage: a killing blow at its full size
            };
            if (won) t.winHits.Add(s.hits);
            if (s.hits > 0) { t.minHit = s.minHit; t.maxHit = s.maxHit; }
            return t;
        }
    }
}
#endif
