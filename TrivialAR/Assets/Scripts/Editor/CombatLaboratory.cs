#if UNITY_EDITOR
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Combat;
using Fighters;
using UnityEditor;
using UnityEngine;
using Weaponary;

// Put in Assets/Scripts/Editor/
// Stats overhaul, Combat Laboratory, Mode A (mathematical). Menu:
//   Tools > Kaiju > Testing > Combat Laboratory
// Seeded duels between data-only fighters, using the new-stats rules whether or not New Stats In Combat is switched on:
// HitMath for the attack, the two-layer Armour and Resistance, one crit roll, the dodge, block and poise ceilings, real moveset timing.
// It is an ESTIMATE, never fight time: no walking, spacing, missed swings, weapon pickup, AI tactics or skills. Mode B (runtime) comes later.
// Isolation: every fighter is made in memory here. Nothing reads or writes save.json, the roster, graves, gold, gems, items, Codex or unlocks.
// StatTuning is copied for the run and the copy is thrown away, so the asset is never changed. Safe to run any number of times.
// Reports: LabReports/lab_<preset>_<time>.csv (one row per encounter), _fights.csv (one row per fight), .json and .html.
namespace KaijuTools
{
    public sealed partial class CombatLaboratory : EditorWindow
    {
        public enum AttackType { Physical, Penetration30, Penetration50, FlatPenetration20, IgnoresArmour, Magical, MagicalPenetration30, IgnoresResistance }

        public enum Preset
        {
            Custom, A_EqualLevel, B_OneLevelMore, C_FiveLevelsMore, D_TenLevelsMore, E_History, F_ArchetypeMatrix,
            G_Quality, I_WeaponQuality, J_LongTermScaling, K_Caps, DefenceSweep
        }

        static readonly int[] FightCounts = { 10, 100, 1000, 10000 };
        const float Dt = 0.01f;
        const float Timeout = 60f;

        [System.Serializable]
        public class Side
        {
            public ArchetypeDefinition archetype;
            public int level = 1;
            public FighterTier tier = FighterTier.Normal;
            public GrowthReportV2.Policy policy = GrowthReportV2.Policy.Archetype;
            public GrowthReportV2.History history = GrowthReportV2.History.None;
            public int cap = 15;
            public bool manualAttributes;
            public int might = 7, ego = 7, education = 7, insight = 7;
            public int luck = 5;
            public WeaponDefinition weapon;   // empty = unarmed
            public WeaponQuality quality = WeaponQuality.Normal;
            public int proficiency = -1;      // -1 = tier start + 1 every 5 levels
            public AttackType attack = AttackType.Physical;
            public bool expansionArena;       // owner-weapon bonus applies when the weapon is the archetype's own
            public int extraGrowthLevels;     // presets B-D: levels of growth on top, attributes unchanged
            public bool manualStart;          // the four attributes below are the STARTING attributes; points are then spent level by level (policy, history)
            public bool sameSeedAsHero;       // lab validation presets: this side is built with the hero's seed, so rolled attributes and growth match exactly
            public List<string> skills = new List<string>();   // Mode B only: "skillId=setting" (-1 off, 0 not learned, 1 or 2 = rank); missing = as a new fighter has it

            public Side Copy() { var c = (Side)MemberwiseClone(); c.skills = new List<string>(skills ?? new List<string>()); return c; }

            /// <summary>-2 = as a new fighter has it (innate rank 1, others not learned), -1 = switched off for the test, 0 = not learned, 1 or 2 = rank.</summary>
            public int SkillSetting(string id)
            {
                if (skills != null)
                    foreach (var e in skills)
                    {
                        int eq = e.LastIndexOf('='), v;
                        if (eq > 0 && e.Substring(0, eq) == id && int.TryParse(e.Substring(eq + 1), out v)) return v;
                    }
                return -2;
            }

            public void SetSkill(string id, int v)
            {
                if (skills == null) skills = new List<string>();
                skills.RemoveAll(e => e.StartsWith(id + "="));
                if (v != -2) skills.Add(id + "=" + v);
            }

            public string SkillsText()
            {
                if (archetype == null || archetype.skills == null) return "-";
                var parts = new List<string>();
                foreach (var e in archetype.skills)
                {
                    if (e.skill == null) continue;
                    int v = SkillSetting(e.skill.Id);
                    if (v == -2) v = e.innate ? 1 : 0;
                    parts.Add(e.skill.displayName + (v < 0 ? " off" : v == 0 ? " -" : " r" + v));
                }
                return parts.Count > 0 ? string.Join(", ", parts.ToArray()) : "-";
            }
        }

        // ------------------------------------------------------------------ window

        [SerializeField] Side _hero = new Side(), _enemy = new Side();
        [SerializeField] Preset _preset = Preset.A_EqualLevel;
        [SerializeField] int _fightsIndex = 1;
        [SerializeField] int _seed = 12345;
        [SerializeField] bool _overrideScaling;
        [SerializeField] WeaponScaling _scaling = WeaponScaling.B_QualityOnSomePower;
        [SerializeField] float _k = 0f;   // 0 = StatTuning's
        [SerializeField] bool _writeFights = true;
        Vector2 _scroll;
        string _summary = "Choose a preset and press Run. Mode A gives mathematical estimates, not fight times.";

        [MenuItem("Tools/Kaiju/Testing/Combat Laboratory")]
        public static void Open() { GetWindow<CombatLaboratory>("Combat Laboratory"); }

        void OnEnable()
        {
            var first = Archetypes().FirstOrDefault();
            if (_hero.archetype == null) _hero.archetype = first;
            if (_enemy.archetype == null) _enemy.archetype = first;
            var sword = DefaultWeapon();
            if (_hero.weapon == null) _hero.weapon = sword;
            if (_enemy.weapon == null) _enemy.weapon = sword;
        }

        void OnGUI()
        {
            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            EditorGUILayout.HelpBox("Mode A: mathematical estimate. Seeded duels with the new-stats rules (switch on or off), real moveset timing, "
                                    + "no walking, spacing, weapon pickup, AI or skills. Never touches save data.", MessageType.Info);
            _preset = (Preset)EditorGUILayout.EnumPopup("Preset", _preset);
            EditorGUILayout.LabelField(" ", PresetNote(_preset), EditorStyles.wordWrappedMiniLabel);
            _fightsIndex = EditorGUILayout.Popup("Simulations per encounter", _fightsIndex, FightCounts.Select(c => c.ToString("#,0")).ToArray());
            _seed = EditorGUILayout.IntField("Random seed", _seed);
            _overrideScaling = EditorGUILayout.Toggle("Override weapon scaling", _overrideScaling);
            if (_overrideScaling) _scaling = (WeaponScaling)EditorGUILayout.EnumPopup("  Weapon scaling (lab only)", _scaling);
            _k = EditorGUILayout.FloatField("Armour/Resistance K (0 = asset)", _k);
            _writeFights = EditorGUILayout.Toggle("Write one row per fight", _writeFights);

            EditorGUILayout.Space();
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.BeginVertical(); SideGui("Hero (row fighter)", _hero); EditorGUILayout.EndVertical();
            EditorGUILayout.BeginVertical(); SideGui("Enemy", _enemy); EditorGUILayout.EndVertical();
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Copy hero to enemy")) _enemy = _hero.Copy();
            if (GUILayout.Button("Copy enemy to hero")) _hero = _enemy.Copy();
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space();
            if (GUILayout.Button("Run (Mode A, estimate)", GUILayout.Height(28))) RunPreset();
            ModeBGui();
            EditorGUILayout.SelectableLabel(_summary, EditorStyles.textArea, GUILayout.MinHeight(260), GUILayout.ExpandHeight(true));
            EditorGUILayout.EndScrollView();
        }

        static void SideGui(string title, Side s)
        {
            EditorGUILayout.LabelField(title, EditorStyles.boldLabel);
            s.archetype = (ArchetypeDefinition)EditorGUILayout.ObjectField("Archetype", s.archetype, typeof(ArchetypeDefinition), false);
            s.level = Mathf.Clamp(EditorGUILayout.IntField("Level", s.level), 1, 1000);
            s.tier = (FighterTier)EditorGUILayout.EnumPopup("Quality", s.tier);
            s.policy = (GrowthReportV2.Policy)EditorGUILayout.EnumPopup("Allocation policy", s.policy);
            s.history = (GrowthReportV2.History)EditorGUILayout.EnumPopup("History", s.history);
            s.cap = EditorGUILayout.IntPopup("Attribute cap", s.cap, new[] { "15 (Standard)", "30 (Expansion, projection)" }, new[] { 15, 30 });
            int mode = s.manualAttributes ? 2 : s.manualStart ? 1 : 0;
            mode = EditorGUILayout.Popup(new GUIContent("Attributes", "Rolled: by quality, like a recruit. Starting: you set the starting attributes and the policy and history spend the points level by level "
                                                     + "(growth uses the attributes of each level, never retroactive). Fixed: the same attributes all life, no points spent (controlled tests only)."),
                                         mode, new[] { new GUIContent("Rolled by quality"), new GUIContent("Starting attributes set"), new GUIContent("Fixed all life (no allocation)") });
            s.manualStart = mode == 1;
            s.manualAttributes = mode == 2;
            if (mode > 0)
            {
                s.might = EditorGUILayout.IntSlider("  MIGHT", s.might, 1, 30);
                s.ego = EditorGUILayout.IntSlider("  EGO", s.ego, 1, 30);
                s.education = EditorGUILayout.IntSlider("  EDUCATION", s.education, 1, 30);
                s.insight = EditorGUILayout.IntSlider("  INSIGHT", s.insight, 1, 30);
            }
            s.luck = EditorGUILayout.IntSlider("Luck (hidden)", s.luck, 0, 10);
            s.weapon = (WeaponDefinition)EditorGUILayout.ObjectField("Weapon (empty = unarmed)", s.weapon, typeof(WeaponDefinition), false);
            s.quality = (WeaponQuality)EditorGUILayout.EnumPopup("Weapon quality", s.quality);
            s.proficiency = EditorGUILayout.IntSlider("Proficiency (-1 = auto)", s.proficiency, -1, ProgressionRules.ProfMaxLevel);
            s.attack = (AttackType)EditorGUILayout.EnumPopup("Attack type", s.attack);
            s.expansionArena = EditorGUILayout.Toggle("Expansion Arena (owner bonus)", s.expansionArena);
            if (s.archetype != null && s.archetype.skills != null && s.archetype.skills.Count > 0)
            {
                EditorGUILayout.LabelField("Skills (Mode B only; Mode A does not model skills)", EditorStyles.miniBoldLabel);
                foreach (var e in s.archetype.skills)
                {
                    if (e.skill == null) continue;
                    int max = TalentRules.MaxRankOf(e.skill);
                    int v = s.SkillSetting(e.skill.Id);
                    if (v == -2) v = e.innate ? 1 : 0;
                    var labels = new List<string> { e.innate ? "Off (lab only)" : "Not learned", "Rank 1" };
                    if (max >= 2) labels.Add("Rank 2");
                    int idx = v < 1 ? 0 : Mathf.Min(v, labels.Count - 1);
                    int pick = EditorGUILayout.Popup("  " + e.skill.displayName + (e.innate ? " (innate)" : ""), idx, labels.ToArray());
                    if (pick != idx) s.SetSkill(e.skill.Id, pick == 0 ? (e.innate ? -1 : 0) : pick);
                }
                if (GUILayout.Button("Skills as a new fighter has them")) s.skills.Clear();
            }
        }

        static string PresetNote(Preset p)
        {
            switch (p)
            {
                case Preset.Custom: return "Hero against enemy exactly as set below.";
                case Preset.A_EqualLevel: return "Test A: the hero against an exact copy of itself.";
                case Preset.B_OneLevelMore: return "Test B: the copy has 1 more level of growth, same attributes.";
                case Preset.C_FiveLevelsMore: return "Test C: the copy has 5 more levels of growth, same attributes.";
                case Preset.D_TenLevelsMore: return "Test D: the copy has 10 more levels of growth, same attributes.";
                case Preset.E_History: return "Test E: MIGHT first against MIGHT last, same final attributes, at the hero's level (use 50 or more for cap 15).";
                case Preset.F_ArchetypeMatrix: return "Test F: every archetype with base stats against every other, hero settings, at most 100 fights a pairing.";
                case Preset.G_Quality: return "Test G: Pathetic, Normal, High Quality and Elite heroes of the hero archetype against each other.";
                case Preset.I_WeaponQuality: return "Test I: Low, Magical and Legendary against Normal, at levels 1, 10, 20, 50 and 100, for weapon alternatives A to E.";
                case Preset.J_LongTermScaling: return "Test J: mirrors at levels 1, 5, 10, 20, 30, 50, 100, 250 and 500 (fight length, effective HP, saturation).";
                case Preset.K_Caps: return "Test K: cap 15 against cap 30 at levels 50 and 100, and each cap's mirror.";
                case Preset.DefenceSweep: return "Section 7: the hero's attack types against the enemy, K 100, 200, 300 and 500, levels 1, 10, 20, 50 and 100.";
                default: return "";
            }
        }

        // ------------------------------------------------------------------ assets

        static List<ArchetypeDefinition> Archetypes()
        {
            var list = new List<ArchetypeDefinition>();
            foreach (var guid in AssetDatabase.FindAssets("t:ArchetypeDefinition"))
            {
                var a = AssetDatabase.LoadAssetAtPath<ArchetypeDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                if (a != null && !a.isCharacter && a.HasBaseStats) list.Add(a);
            }
            list.Sort((x, y) => string.CompareOrdinal(x.Id, y.Id));
            return list;
        }

        static WeaponDefinition DefaultWeapon()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:WeaponDefinition"))
            {
                var d = AssetDatabase.LoadAssetAtPath<WeaponDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                if (d != null && d.moveset != null && d.weaponClass == WeaponClass.OneHand && !d.bossOnly && !d.expansionOnly) return d;
            }
            return null;
        }

        static Moveset _unarmed;
        static Moveset UnarmedMoveset()
        {
            if (_unarmed != null) return _unarmed;
            foreach (var guid in AssetDatabase.FindAssets("Unarmed t:Moveset"))
            {
                _unarmed = AssetDatabase.LoadAssetAtPath<Moveset>(AssetDatabase.GUIDToAssetPath(guid));
                if (_unarmed != null) break;
            }
            return _unarmed;
        }

        // ------------------------------------------------------------------ fighters (data only)

        public sealed class LabFighter
        {
            public string label, archetype, weaponName, style, history, policy;
            public int level, cap, luck, growthLevels;
            public FighterTier tier;
            public int[] start = new int[4], attr = new int[4];
            public GrowthGain growth;
            public ArchetypeBaseStats bs;
            public float maxHp, physical, magical, healing, armour, resistance;
            public float weaponBase, qualityMul, ownerMul, prof, profShield, profUnarmed, profTwoHand, profDual;
            public WeaponQuality quality;
            public bool shield;
            public Moveset set;
            public AttackType attack;
            public ArchetypeEffects.Numbers arch;
        }

        /// <summary>The archetype modifiers as the overhaul uses them: Health and Damage replaced by base stats, the rest at their level 1 value.</summary>
        public static ArchetypeEffects.Numbers ArchNumbers(ArchetypeDefinition a)
        {
            var n = new ArchetypeEffects.Numbers { HealthMul = 1f, DamageMul = 1f, DodgeAdd = 0f, MoveMul = 1f, AttackSpeedMul = 1f, PoiseAdd = 0f };
            if (a == null || a.modifiers == null) return n;
            foreach (var m in a.modifiers)
            {
                switch (m.kind)
                {
                    case ArchetypeModifierKind.Dodge: n.DodgeAdd += m.points * ArchetypeRules.DodgePerPoint; break;
                    case ArchetypeModifierKind.Movement: n.MoveMul += m.points * ArchetypeRules.MovementPerPoint; break;
                    case ArchetypeModifierKind.AttackSpeed: n.AttackSpeedMul += m.points * ArchetypeRules.AttackSpeedPerPoint; break;
                    case ArchetypeModifierKind.Poise: n.PoiseAdd += m.points * ArchetypeRules.PoisePerPoint; break;
                }
            }
            n.MoveMul = Mathf.Max(0.4f, n.MoveMul);
            n.AttackSpeedMul = Mathf.Max(0.4f, n.AttackSpeedMul);
            return n;
        }

        static int EnemySeed(Side b, int seed) { return b != null && b.sameSeedAsHero ? seed : seed + 1; }

        public static LabFighter Build(Side s, string label, StatTuning t, GrowthProfile p, WeaponQualityConfig qc, int seed)
        {
            var a = s.archetype;
            int[] fixedAttr = s.manualAttributes || s.manualStart ? new[] { s.might, s.ego, s.education, s.insight } : null;
            var dev = new GrowthReportV2.Development(a, s.tier, s.policy, s.cap, s.history, seed, fixedAttr);
            var f = new LabFighter { label = label, archetype = a.Id, tier = s.tier, cap = s.cap, luck = s.luck, attack = s.attack, bs = a.baseStats,
                                     history = s.history.ToString(), policy = s.manualAttributes ? "fixed" : s.manualStart ? "start set, " + s.policy : s.policy.ToString() };
            System.Array.Copy(dev.attr, f.start, 4);
            dev.To(s.level, t, p, !s.manualAttributes);
            if (s.extraGrowthLevels > 0) dev.To(s.level + s.extraGrowthLevels, t, p, false);   // growth only: the attributes stay as they are
            System.Array.Copy(dev.attr, f.attr, 4);
            f.level = dev.level;
            f.growthLevels = dev.level - 1;
            f.growth = dev.growth;

            var b = a.baseStats;
            f.maxHp = b.maxHealth + p.immediateHpPerMight * GrowthReportV2.EffP(f.attr[0], t) + f.growth.hp;
            f.physical = b.physicalPower + f.growth.physical;
            f.magical = b.magicalPower + f.growth.magical;
            f.healing = b.healingPower + f.growth.healing;
            f.armour = b.armour + f.growth.armour;
            f.resistance = b.resistance + f.growth.resistance;
            f.arch = ArchNumbers(a);

            var w = s.weapon;
            f.weaponName = w != null ? w.displayName : "Unarmed";
            f.style = w != null ? ProgressionRules.StyleKey(w.weaponClass) : ProgressionRules.Unarmed;
            f.weaponBase = w != null ? Mathf.Max(1f, w.baseDamage) * Mathf.Max(0.1f, w.damageScalar) : 25f;   // 25 = MeleeCombat's unarmed damage
            f.set = w != null && w.moveset != null ? w.moveset : UnarmedMoveset();
            f.shield = w != null && (w.weaponClass == WeaponClass.OneHandAndShield || w.weaponClass == WeaponClass.ShieldOnly);
            f.quality = w != null ? s.quality : WeaponQuality.Normal;
            f.qualityMul = w != null && qc != null ? qc.DamageMul(f.quality) : 1f;
            f.ownerMul = s.expansionArena && w != null && w.IsOwnedBy(a.Id) ? 1f + WeaponAffinity.Bonus : 1f;
            f.prof = s.proficiency >= 0 ? s.proficiency
                   : Mathf.Min(ProgressionRules.ProfMaxLevel, ProgressionRules.StartProfLevel(s.tier) + (f.level - 1) / 5);
            f.profShield = f.style == ProgressionRules.Shield ? f.prof : 0f;
            f.profUnarmed = f.style == ProgressionRules.Unarmed ? f.prof : 0f;
            f.profTwoHand = f.style == ProgressionRules.TwoHand ? f.prof : 0f;
            f.profDual = f.style == ProgressionRules.Dual ? f.prof : 0f;
            return f;
        }

        // ------------------------------------------------------------------ one duel

        public sealed class Tally
        {
            public int attempts, landed, dodged, blocked, crits, poiseResists, staggers, kills;
            public double damage, overkill, preventedArmour, preventedResistance, preventedBlock, physical, magical;
            public float minHit = float.MaxValue, maxHit;
            public List<int> winHits = new List<int>();   // landed hits of each fight this fighter won (hits to kill never counts lost fights)

            public void Add(Tally o)
            {
                winHits.AddRange(o.winHits);
                attempts += o.attempts; landed += o.landed; dodged += o.dodged; blocked += o.blocked; crits += o.crits;
                poiseResists += o.poiseResists; staggers += o.staggers; kills += o.kills;
                damage += o.damage; overkill += o.overkill; preventedArmour += o.preventedArmour; preventedResistance += o.preventedResistance;
                preventedBlock += o.preventedBlock; physical += o.physical; magical += o.magical;
                if (o.landed > 0) { minHit = Mathf.Min(minHit, o.minHit); maxHit = Mathf.Max(maxHit, o.maxHit); }
            }
        }

        sealed class F
        {
            public LabFighter d;
            public StyleTuning sty;
            public float hp, cd, nextBlock, nextDodge, until, hitT, endT, dstart;
            public char state = 'E';   // E engage, A attacking, B blocking, D dodging, H hit
            public AttackMove last, move;
            public bool hit;
            public Tally tally = new Tally();   // what this fighter did (dodged/blocked/poise/staggers are what it did as defender)
        }

        public struct Fight { public int winner; public float duration, hpLeftA, hpLeftB; public bool timeout; public Tally a, b; }

        static float Clamp(float chance, float ceiling) { return Mathf.Clamp(chance, 0f, ceiling); }
        static float Range(System.Random rng, float a, float b) { return a + (float)rng.NextDouble() * (b - a); }
        static float Ins(F f, StatTuning t) { return GrowthReportV2.EffP(f.d.attr[3], t); }

        public static Fight Duel(LabFighter da, LabFighter db, StatTuning t, CombatTuning ct, System.Random rng)
        {
            var fa = new F { d = da, sty = ct.For(da.style), hp = da.maxHp, cd = Range(rng, 0f, 0.6f) };
            var fb = new F { d = db, sty = ct.For(db.style), hp = db.maxHp, cd = Range(rng, 0f, 0.6f) };
            var fs = new[] { fa, fb };
            float now = 0f;
            for (; now < Timeout; now += Dt)
            {
                for (int i = 0; i < 2; i++)
                {
                    var a = fs[i];
                    var d = fs[1 - i];
                    if (a.hp <= 0f) continue;
                    switch (a.state)
                    {
                        case 'E':
                            a.cd -= Dt;
                            if (a.cd <= 0f && d.hp > 0f) StartAttack(a, d, now, t, ct, rng);
                            break;
                        case 'A':
                            if (!a.hit && now >= a.hitT) { a.hit = true; ResolveHit(a, d, now, t, ct, rng); }
                            if (a.state == 'A' && now >= a.endT)
                            {
                                float insightFactor = Mathf.Clamp(1f + 0.04f * (Ins(a, t) - 5f), 0.6f, 1.6f);
                                var range = a.d.set != null ? a.d.set.cooldownRange : new Vector2(0.3f, 0.6f);
                                a.cd = Range(rng, range.x, range.y) * a.sty.cooldownMul / insightFactor;
                                a.state = 'E';
                            }
                            break;
                        default:
                            if (now >= a.until) { if (a.state == 'H') a.cd = Mathf.Max(a.cd, 0.15f); a.state = 'E'; }
                            break;
                    }
                }
                if (fa.hp <= 0f || fb.hp <= 0f) break;
            }
            var r = new Fight { duration = Mathf.Min(now, Timeout), a = fa.tally, b = fb.tally, hpLeftA = Mathf.Max(0f, fa.hp), hpLeftB = Mathf.Max(0f, fb.hp) };
            r.timeout = fa.hp > 0f && fb.hp > 0f;
            r.winner = fa.hp <= 0f && fb.hp <= 0f ? 0 : fb.hp <= 0f ? 1 : fa.hp <= 0f ? 2 : 0;   // a timeout is a draw
            return r;
        }

        static float AttackSpeed(F a, StatTuning t, CombatTuning ct)
        {
            float bonus = (1f + ct.attackSpeedPerInsight * (Ins(a, t) - 5f)) * (1f + ct.profAttackSpeedPerLevel * a.d.profDual) * a.d.arch.AttackSpeedMul;
            return Mathf.Min(bonus, t.attackSpeedCeiling);
        }

        static void StartAttack(F a, F d, float now, StatTuning t, CombatTuning ct, System.Random rng)
        {
            var atk = a.d.set != null ? a.d.set.attacks : null;
            var cand = new List<AttackMove>();
            float total = 0f;
            if (atk != null)
                foreach (var m in atk)
                    if (m != null && m.weight > 0f && !(m == a.last && atk.Count > 1)) { cand.Add(m); total += m.weight; }
            if (cand.Count == 0) { a.cd = 0.5f; return; }
            float r = Range(rng, 0f, total);
            var move = cand[cand.Count - 1];
            foreach (var m in cand) { r -= m.weight; if (r <= 0f) { move = m; break; } }

            a.last = a.move = move;
            a.tally.attempts++;
            float clip = move.clip != null ? move.clip.length : 0.7f;
            float speed = Mathf.Max(0.3f, move.speed * a.sty.speedMul * AttackSpeed(a, t, ct));
            float dur = clip / speed;
            a.hitT = now + dur * move.hitAt;
            a.endT = now + dur * move.endAt;
            a.hit = false;
            a.state = 'A';

            if (d.state != 'E') return;   // the defender reacts only when free
            float hitDelay = dur * move.hitAt;
            if (d.d.shield && now >= d.nextBlock && (float)rng.NextDouble() <= Clamp(ct.BlockChance(Ins(d, t)) + ct.profBlockPerLevel * d.d.profShield, t.blockCeiling))
            {
                float bs = Mathf.Max(0.5f, hitDelay + 0.4f);
                d.nextBlock = now + bs + ct.blockCooldown;
                d.state = 'B';
                d.until = now + bs;
                return;
            }
            if (now >= d.nextDodge && (float)rng.NextDouble() <= Clamp(ct.DodgeChance(Ins(d, t)) + ct.profDodgePerLevel * d.d.profUnarmed + d.d.arch.DodgeAdd, t.dodgeCeiling))
            {
                d.nextDodge = now + ct.dodgeCooldown;
                d.state = 'D';
                d.dstart = now;
                d.until = now + 0.55f;
            }
        }

        static bool IsMagical(AttackType k) { return k == AttackType.Magical || k == AttackType.MagicalPenetration30 || k == AttackType.IgnoresResistance; }

        /// <summary>The hit before crit and defences, with the new-stats pipeline (HitMath).</summary>
        public static float RawHit(LabFighter a, StatTuning t, float moveMul, float styleMul, CombatTuning ct)
        {
            bool magical = IsMagical(a.attack);
            float attr = GrowthReportV2.EffP(magical ? a.attr[2] : a.attr[0], t);
            float weaponPart = a.weaponBase * a.qualityMul
                             * (1f + t.experimentalWeaponLevelScale * (Mathf.Max(1, a.level) - 1)) * (1f + t.weaponPerAttribute * attr);
            float power = magical ? a.magical : a.physical;
            float coef = magical ? t.magicalCoefficient : t.physicalCoefficient;
            float baseHit = HitMath.AttackBase(weaponPart, a.qualityMul, power, coef, magical ? ProgressionRules.Magic : a.style, a.prof, t);
            return baseHit * a.ownerMul * moveMul * styleMul * a.arch.DamageMul * (1f + ct.profDamagePerLevel * a.prof);   // owner bonus on the whole hit, before defences (as DamageCalculator)
        }

        public static float DefenceFactor(LabFighter attacker, LabFighter defender, StatTuning t)
        {
            switch (attacker.attack)
            {
                case AttackType.Penetration30: return StatTuning.ArmourFactor(defender.armour, attacker.level, 0.3f, 0f, false, t);
                case AttackType.Penetration50: return StatTuning.ArmourFactor(defender.armour, attacker.level, 0.5f, 0f, false, t);
                case AttackType.FlatPenetration20: return StatTuning.ArmourFactor(defender.armour, attacker.level, 0f, 20f, false, t);
                case AttackType.IgnoresArmour: return StatTuning.ArmourFactor(defender.armour, attacker.level, 0f, 0f, true, t);
                case AttackType.Magical: return StatTuning.ResistanceFactor(defender.resistance, attacker.level, 0f, 0f, false, t);
                case AttackType.MagicalPenetration30: return StatTuning.ResistanceFactor(defender.resistance, attacker.level, 0.3f, 0f, false, t);
                case AttackType.IgnoresResistance: return StatTuning.ResistanceFactor(defender.resistance, attacker.level, 0f, 0f, true, t);
                default: return StatTuning.ArmourFactor(defender.armour, attacker.level, 0f, 0f, false, t);
            }
        }

        static void ResolveHit(F a, F d, float now, StatTuning t, CombatTuning ct, System.Random rng)
        {
            if (d.state == 'D' && now - d.dstart < 0.45f) { d.tally.dodged++; return; }   // FighterBrain.dodgeInvulnSeconds

            float dmg = RawHit(a.d, t, a.move.damageMul, a.sty.damageMul, ct) * Range(rng, 0.9f, 1.1f);
            float defence = DefenceFactor(a.d, d.d, t);
            float prevented = dmg * (1f - defence);
            if (IsMagical(a.d.attack)) a.tally.preventedResistance += prevented; else a.tally.preventedArmour += prevented;
            dmg *= defence;

            bool blocking = d.state == 'B';
            float block = ct.IncomingFactor(blocking, d.d.shield);
            a.tally.preventedBlock += dmg * (1f - block);
            dmg *= block;
            if (blocking) d.tally.blocked++;

            // one crit roll for every source (stats, one-handed proficiency), capped as in FighterBrain.RollCrit
            float ins = Ins(a, t);
            float chance = Mathf.Min(t.critChanceCap, 0.05f + 0.005f * (ins + GrowthReportV2.EffP(a.d.luck, t))
                                     + (a.d.style == ProgressionRules.OneHand ? ct.profCritPerLevel * a.d.prof : 0f));
            if ((float)rng.NextDouble() < chance)
            {
                dmg *= Mathf.Min(t.critMultiplierCap, 1.5f + 0.01f * ins);
                a.tally.crits++;
            }

            a.tally.landed++;
            a.tally.damage += dmg;
            if (IsMagical(a.d.attack)) a.tally.magical += dmg; else a.tally.physical += dmg;
            a.tally.minHit = Mathf.Min(a.tally.minHit, dmg);
            a.tally.maxHit = Mathf.Max(a.tally.maxHit, dmg);
            if (dmg >= d.hp && d.hp > 0f) { a.tally.overkill += dmg - d.hp; a.tally.kills++; }
            d.hp -= dmg;

            if (d.hp > 0f && !blocking)
            {
                float poise = Clamp(GrowthReportV2.EffP(d.d.attr[1], t) * ct.egoPoisePerPoint + ct.profPoisePerLevel * d.d.profTwoHand + d.d.arch.PoiseAdd, t.poiseCeiling);
                if (d.state == 'A' && (float)rng.NextDouble() < poise) d.tally.poiseResists++;
                else
                {
                    d.tally.staggers++;
                    d.state = 'H';
                    d.until = now + 0.35f * Mathf.Max(0.2f, a.move.stagger);
                }
            }
        }

        // ------------------------------------------------------------------ encounters

        public sealed class Encounter
        {
            public string name;
            public Side a, b;
            public float k;                 // 0 = tuning's
            public bool overrideScaling;
            public WeaponScaling scaling;
            public int fights;
            public float runtimeTimeScale;  // Mode B speed validation only: this encounter's time scale (0 = the window's)
            public bool useSeed;            // Mode B replay (speed check): use 'seed' below as given instead of the window's seed + 7919 x position

            // results
            public LabFighter fa, fb;
            public int winsA, winsB, draws, timeouts, seed;
            public List<float> durations = new List<float>();
            public Tally ta = new Tally(), tb = new Tally();
            public double hpLeftWinner;
            public List<Fight> log = new List<Fight>();
        }

        List<Encounter> BuildPreset(Preset p, List<ArchetypeDefinition> all, int fights)
        {
            var list = new List<Encounter>();
            System.Func<string, Side, Side, Encounter> E = (n, a, b) => new Encounter { name = n, a = a, b = b, k = _k, overrideScaling = _overrideScaling, scaling = _scaling, fights = fights };
            var h = _hero;
            switch (p)
            {
                case Preset.Custom:
                    list.Add(E("custom", h.Copy(), _enemy.Copy()));
                    break;
                case Preset.A_EqualLevel:
                    list.Add(E("mirror L" + h.level, h.Copy(), h.Copy()));
                    break;
                case Preset.B_OneLevelMore:
                case Preset.C_FiveLevelsMore:
                case Preset.D_TenLevelsMore:
                {
                    int extra = p == Preset.B_OneLevelMore ? 1 : p == Preset.C_FiveLevelsMore ? 5 : 10;
                    var b = h.Copy(); b.extraGrowthLevels = extra;
                    list.Add(E("L" + h.level + " against +" + extra + " level" + (extra > 1 ? "s" : "") + " of growth", h.Copy(), b));
                    break;
                }
                case Preset.E_History:
                {
                    var a = h.Copy(); a.policy = GrowthReportV2.Policy.Might; a.history = GrowthReportV2.History.None; a.manualAttributes = false;
                    var b = a.Copy(); b.history = GrowthReportV2.History.FocusLast;
                    list.Add(E("MIGHT first against MIGHT last, L" + h.level, a, b));
                    break;
                }
                case Preset.F_ArchetypeMatrix:
                    foreach (var x in all)
                        foreach (var y in all)
                        {
                            var a = h.Copy(); a.archetype = x;
                            var b = h.Copy(); b.archetype = y;
                            var e = E(x.Id + " vs " + y.Id, a, b); e.fights = Mathf.Min(fights, 100);
                            list.Add(e);
                        }
                    break;
                case Preset.G_Quality:
                {
                    var tiers = (FighterTier[])System.Enum.GetValues(typeof(FighterTier));
                    foreach (var x in tiers)
                        foreach (var y in tiers)
                        {
                            var a = h.Copy(); a.tier = x; a.manualAttributes = false;
                            var b = h.Copy(); b.tier = y; b.manualAttributes = false;
                            list.Add(E(x + " vs " + y, a, b));
                        }
                    break;
                }
                case Preset.I_WeaponQuality:
                    foreach (WeaponScaling m in System.Enum.GetValues(typeof(WeaponScaling)))
                        foreach (int level in new[] { 1, 10, 20, 50, 100 })
                            foreach (var q in new[] { WeaponQuality.Low, WeaponQuality.Magical, WeaponQuality.Legendary })
                            {
                                var a = h.Copy(); a.level = level; a.quality = q;
                                var b = h.Copy(); b.level = level; b.quality = WeaponQuality.Normal;
                                var e = E(m.ToString().Substring(0, 1) + " L" + level + " " + q + " vs Normal", a, b);
                                e.overrideScaling = true; e.scaling = m;
                                list.Add(e);
                            }
                    break;
                case Preset.J_LongTermScaling:
                    foreach (int level in new[] { 1, 5, 10, 20, 30, 50, 100, 250, 500 })
                    {
                        var a = h.Copy(); a.level = level;
                        list.Add(E("mirror L" + level, a, a.Copy()));
                    }
                    break;
                case Preset.K_Caps:
                    foreach (int level in new[] { 50, 100 })
                    {
                        var a = h.Copy(); a.level = level; a.cap = 15;
                        var b = h.Copy(); b.level = level; b.cap = 30;
                        list.Add(E("L" + level + " cap 15 vs cap 30", a, b));
                        list.Add(E("L" + level + " cap 15 mirror", a, a.Copy()));
                        list.Add(E("L" + level + " cap 30 mirror", b, b.Copy()));
                    }
                    break;
                case Preset.DefenceSweep:
                    foreach (float k in new[] { 100f, 200f, 300f, 500f })
                        foreach (int level in new[] { 1, 10, 20, 50, 100 })
                            foreach (AttackType at in System.Enum.GetValues(typeof(AttackType)))
                            {
                                var a = h.Copy(); a.level = level; a.attack = at;
                                var b = _enemy.Copy(); b.level = level;
                                var e = E("K " + k + " L" + level + " " + at, a, b); e.k = k;
                                list.Add(e);
                            }
                    break;
            }
            return list;
        }

        void RunPreset()
        {
            var all = Archetypes();
            if (all.Count == 0 || _hero.archetype == null || _enemy.archetype == null) { _summary = "No archetypes with base stats (run Tools > Kaiju > Stats > Set Archetype Base Stats)."; return; }
            if (!_hero.archetype.HasBaseStats || !_enemy.archetype.HasBaseStats) { _summary = "Both archetypes need base stats."; return; }
            int fights = FightCounts[Mathf.Clamp(_fightsIndex, 0, FightCounts.Length - 1)];
            var encounters = BuildPreset(_preset, all, fights);
            var stamp = System.DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture);
            string file = Run(encounters, _preset.ToString(), _seed, stamp, _writeFights, out _summary);
            if (file != null) EditorUtility.RevealInFinder(file);
            Repaint();
        }

        /// <summary>Runs the encounters and writes the reports. Returns the HTML path, or null when cancelled.</summary>
        public static string Run(List<Encounter> encounters, string presetName, int seed, string stamp, bool writeFights, out string summary)
        {
            return Run(encounters, presetName, seed, stamp, writeFights, false, out summary);
        }

        /// <summary>keepSeeds: use each encounter's own seed (set by Mode B), so both modes build exactly the same fighters.</summary>
        public static string Run(List<Encounter> encounters, string presetName, int seed, string stamp, bool writeFights, bool keepSeeds, out string summary)
        {
            var baseTuning = StatTuning.Current;
            var p = GrowthProfile.Current;
            var ct = AssetDatabase.LoadAssetAtPath<CombatTuning>("Assets/Data/CombatTuning.asset");
            if (ct == null) ct = CombatTuning.Default();
            var qc = WeaponQualityConfig.Current;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            bool cancelled = false;
            try
            {
                for (int i = 0; i < encounters.Count && !cancelled; i++)
                {
                    var e = encounters[i];
                    var t = Object.Instantiate(baseTuning);   // a throwaway copy: the asset is never changed
                    t.hideFlags = HideFlags.HideAndDontSave;
                    try
                    {
                        if (e.k > 0f) { t.defenceK = e.k; t.resistanceK = e.k; }
                        if (e.overrideScaling) t.weaponScaling = e.scaling;
                        if (!keepSeeds) e.seed = seed + 7919 * i;
                        e.fa = Build(e.a, "Hero", t, p, qc, e.seed);
                        e.fb = Build(e.b, "Enemy", t, p, qc, EnemySeed(e.b, e.seed));
                        var rng = new System.Random(e.seed);
                        for (int n = 0; n < e.fights; n++)
                        {
                            var f = Duel(e.fa, e.fb, t, ct, rng);
                            e.durations.Add(f.duration);
                            if (f.timeout) e.timeouts++;
                            if (f.winner == 1) { e.winsA++; e.hpLeftWinner += f.hpLeftA / Mathf.Max(1f, e.fa.maxHp); }
                            else if (f.winner == 2) { e.winsB++; e.hpLeftWinner += f.hpLeftB / Mathf.Max(1f, e.fb.maxHp); }
                            else e.draws++;
                            if (f.winner == 1) f.a.winHits.Add(f.a.landed);
                            else if (f.winner == 2) f.b.winHits.Add(f.b.landed);
                            e.ta.Add(f.a); e.tb.Add(f.b);
                            if (writeFights) e.log.Add(f);
                        }
                    }
                    finally { Object.DestroyImmediate(t); }
                    if (EditorUtility.DisplayCancelableProgressBar("Combat Laboratory (Mode A)", e.name, (i + 1f) / encounters.Count)) cancelled = true;
                }
            }
            finally { EditorUtility.ClearProgressBar(); }

            var done = encounters.Where(e => e.fa != null).ToList();
            summary = Summary(done, presetName, seed, sw.Elapsed.TotalSeconds, cancelled);
            if (done.Count == 0) return null;
            string dir = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "LabReports");
            Directory.CreateDirectory(dir);
            string stem = Path.Combine(dir, "lab_" + presetName + "_" + stamp);
            File.WriteAllText(stem + ".csv", EncounterCsv(done, p));
            if (writeFights) File.WriteAllText(stem + "_fights.csv", FightCsv(done));
            File.WriteAllText(stem + ".json", Json(done, presetName, seed, p, baseTuning));
            File.WriteAllText(stem + ".html", Html(done, presetName, seed, p, baseTuning, summary));
            Debug.Log("[Lab] " + summary.Split('\n')[0] + "\n" + stem + ".html");
            return stem + ".html";
        }

        // ------------------------------------------------------------------ statistics

        static float Pct(List<float> sorted, float q)
        {
            if (sorted.Count == 0) return 0f;
            float idx = q * (sorted.Count - 1);
            int lo = Mathf.FloorToInt(idx), hi = Mathf.Min(sorted.Count - 1, lo + 1);
            return Mathf.Lerp(sorted[lo], sorted[hi], idx - lo);
        }

        static readonly float[] Buckets = { 2f, 5f, 10f, 20f };
        static readonly string[] BucketNames = { "under 2 s", "2-5 s", "5-10 s", "10-20 s", "over 20 s" };

        static int[] Distribution(List<float> d)
        {
            var c = new int[5];
            foreach (var v in d)
            {
                int b = 0;
                while (b < Buckets.Length && v >= Buckets[b]) b++;
                c[b]++;
            }
            return c;
        }

        static string F1(double v) { return v.ToString("0.0", CultureInfo.InvariantCulture); }
        static string F0(double v) { return v.ToString("0", CultureInfo.InvariantCulture); }
        static string P0(double v) { return (v * 100.0).ToString("0", CultureInfo.InvariantCulture) + "%"; }

        static bool _runtimeReport;   // true while the Mode B (runtime) report is being written: same layout, different labels

        static string Summary(List<Encounter> list, string preset, int seed, double seconds, bool cancelled)
        {
            var sb = new StringBuilder();
            sb.AppendLine((_runtimeReport ? "Mode B runtime: " : "Mode A estimate: ") + preset + ", " + list.Count + " encounters, " + list.Sum(e => e.fights).ToString("#,0") + " fights, seed " + seed
                          + ", " + seconds.ToString("0.0", CultureInfo.InvariantCulture) + " s" + (cancelled ? " (CANCELLED, partial)" : ""));
            sb.AppendLine(_runtimeReport ? "Durations are real fight seconds from spawn (timing-dependent: the same seed can end differently)."
                                         : "Durations are model seconds (no walking or spacing), not real fight time.");
            sb.AppendLine();
            foreach (var e in list.Take(60))
            {
                var d = e.durations.OrderBy(x => x).ToList();
                sb.AppendLine(e.name.PadRight(38) + " hero " + P0(e.winsA / (double)e.fights).PadLeft(4) + "  enemy " + P0(e.winsB / (double)e.fights).PadLeft(4)
                              + "  draw " + P0(e.draws / (double)e.fights).PadLeft(4) + "   median " + F1(Pct(d, 0.5f)) + " s  (p10 " + F1(Pct(d, 0.1f)) + ", p90 " + F1(Pct(d, 0.9f)) + ")");
            }
            if (list.Count > 60) sb.AppendLine("... " + (list.Count - 60) + " more in the report.");
            return sb.ToString();
        }

        // ------------------------------------------------------------------ reports

        static string FighterCols(LabFighter f)
        {
            var g = f.growth;
            return string.Join(",", new[]
            {
                f.archetype, f.tier.ToString(), f.level.ToString(), f.cap.ToString(), f.policy, f.history,
                string.Join("/", f.start.Select(v => v.ToString()).ToArray()), string.Join("/", f.attr.Select(v => v.ToString()).ToArray()), f.luck.ToString(),
                F1(f.bs.maxHealth), F1(f.bs.physicalPower), F1(f.bs.magicalPower), F1(f.bs.armour), F1(f.bs.resistance),
                F1(g.hp), F1(g.physical), F1(g.magical), F1(g.armour), F1(g.resistance),
                F1(f.maxHp), F1(f.physical), F1(f.magical), F1(f.armour), F1(f.resistance),
                f.weaponName.Replace(",", " "), f.quality.ToString(), f.qualityMul.ToString("0.##", CultureInfo.InvariantCulture), f.ownerMul.ToString("0.##", CultureInfo.InvariantCulture),
                f.prof.ToString("0", CultureInfo.InvariantCulture), f.attack.ToString()
            });
        }

        const string FighterHeader = "archetype,quality,level,cap,policy,history,startAttributes,attributes,luck,baseHP,basePhysical,baseMagical,baseArmour,baseResistance,"
                                   + "growthHP,growthPhysical,growthMagical,growthArmour,growthResistance,maxHP,physical,magical,armour,resistance,weapon,weaponQuality,qualityMul,ownerMul,proficiency,attackType";

        static string Prefix(string p, string header) { return string.Join(",", header.Split(',').Select(h => p + h).ToArray()); }

        static string EncounterCsv(List<Encounter> list, GrowthProfile p)
        {
            var sb = new StringBuilder();
            sb.AppendLine(_runtimeReport ? "# Combat Laboratory Mode B: runtime fights, timing-dependent. Not measured (n/a): attempts, crits, prevented damage, poise, staggers. Damage = calculated (HP removed + overkill). Hits to kill = won fights only. growthProfileVersion " + p.version
                                         : "# Combat Laboratory Mode A: mathematical estimate, reproducible with the same seed. growthProfileVersion " + p.version);
            sb.Append("encounter,seed,k,weaponScaling,fights,heroWins,enemyWins,draws,timeouts,heroWin%,meanDuration,medianDuration,minDuration,maxDuration,p10,p90,");
            sb.Append(string.Join(",", BucketNames.Select(b => "fights " + b).ToArray()));
            foreach (var side in new[] { "hero_", "enemy_" })
                sb.Append(",").Append(side).Append("attempts,").Append(side).Append("landed,").Append(side).Append("damage,").Append(side).Append("dps,")
                  .Append(side).Append("avgHit,").Append(side).Append("minHit,").Append(side).Append("maxHit,").Append(side).Append("critRate,")
                  .Append(side).Append("overkill,").Append(side).Append("preventedByDefence,").Append(side).Append("preventedByBlock,")
                  .Append(side).Append("dodges,").Append(side).Append("blocks,").Append(side).Append("poiseResists,").Append(side).Append("staggersReceived,")
                  .Append(side).Append("hitsToKillWhenWon");
            sb.Append(",winnerHpLeft%,").Append(Prefix("hero_", FighterHeader)).Append(",").AppendLine(Prefix("enemy_", FighterHeader));
            foreach (var e in list)
            {
                var d = e.durations.OrderBy(x => x).ToList();
                double total = d.Sum();
                sb.Append(Csv(e.name)).Append(',').Append(e.seed).Append(',').Append(e.k > 0 ? F0(e.k) : "asset").Append(',').Append(e.overrideScaling ? e.scaling.ToString() : "asset")
                  .Append(',').Append(e.fights).Append(',').Append(e.winsA).Append(',').Append(e.winsB).Append(',').Append(e.draws).Append(',').Append(e.timeouts)
                  .Append(',').Append(F1(100.0 * e.winsA / e.fights)).Append(',').Append(F1(d.Average())).Append(',').Append(F1(Pct(d, 0.5f)))
                  .Append(',').Append(F1(d[0])).Append(',').Append(F1(d[d.Count - 1])).Append(',').Append(F1(Pct(d, 0.1f))).Append(',').Append(F1(Pct(d, 0.9f)));
                foreach (var c in Distribution(e.durations)) sb.Append(',').Append(c);
                foreach (var pair in new[] { new { t = e.ta, o = e.tb }, new { t = e.tb, o = e.ta } })
                {
                    var t = pair.t;
                    sb.Append(',').Append(_runtimeReport ? "n/a" : t.attempts.ToString()).Append(',').Append(t.landed).Append(',').Append(F0(t.damage)).Append(',').Append(F1(t.damage / System.Math.Max(0.01, total)))
                      .Append(',').Append(F1(t.landed > 0 ? t.damage / t.landed : 0)).Append(',').Append(F1(t.landed > 0 ? t.minHit : 0)).Append(',').Append(F1(t.maxHit))
                      .Append(',').Append(_runtimeReport ? "n/a" : F1(t.landed > 0 ? 100.0 * t.crits / t.landed : 0)).Append(',').Append(F0(t.overkill))
                      .Append(',').Append(_runtimeReport ? "n/a" : F0(t.preventedArmour + t.preventedResistance)).Append(',').Append(_runtimeReport ? "n/a" : F0(t.preventedBlock))
                      .Append(',').Append(t.dodged).Append(',').Append(t.blocked).Append(',').Append(_runtimeReport ? "n/a" : t.poiseResists.ToString()).Append(',').Append(_runtimeReport ? "n/a" : t.staggers.ToString())
                      .Append(',').Append(t.winHits.Count > 0 ? F2(t.winHits.Average()) : "-");
                }
                sb.Append(',').Append(F0(100.0 * e.hpLeftWinner / System.Math.Max(1, e.winsA + e.winsB)))
                  .Append(',').Append(FighterCols(e.fa)).Append(',').AppendLine(FighterCols(e.fb));
            }
            return sb.ToString();
        }

        static string Csv(string s) { return s.Contains(",") ? "\"" + s.Replace("\"", "\"\"") + "\"" : s; }

        static string FightCsv(List<Encounter> list)
        {
            var sb = new StringBuilder("encounter,fight,winner,duration,timeout,heroHpLeft,enemyHpLeft,heroLanded,enemyLanded,heroDamage,enemyDamage,heroCrits,enemyCrits\n");
            foreach (var e in list)
                for (int i = 0; i < e.log.Count; i++)
                {
                    var f = e.log[i];
                    sb.Append(Csv(e.name)).Append(',').Append(i).Append(',').Append(f.winner == 1 ? "hero" : f.winner == 2 ? "enemy" : "draw").Append(',').Append(f.duration.ToString("0.00", CultureInfo.InvariantCulture))
                      .Append(',').Append(f.timeout ? 1 : 0).Append(',').Append(F0(f.hpLeftA)).Append(',').Append(F0(f.hpLeftB)).Append(',').Append(f.a.landed).Append(',').Append(f.b.landed)
                      .Append(',').Append(F0(f.a.damage)).Append(',').Append(F0(f.b.damage)).Append(',').Append(f.a.crits).Append(',').Append(f.b.crits).Append('\n');
                }
            return sb.ToString();
        }

        static string J(string s) { return "\"" + (s ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"") + "\""; }

        static string JFighter(LabFighter f)
        {
            var g = f.growth;
            return "{\"archetype\":" + J(f.archetype) + ",\"quality\":" + J(f.tier.ToString()) + ",\"level\":" + f.level + ",\"cap\":" + f.cap + ",\"policy\":" + J(f.policy)
                 + ",\"history\":" + J(f.history) + ",\"startAttributes\":[" + string.Join(",", f.start.Select(v => v.ToString()).ToArray()) + "]"
                 + ",\"attributes\":[" + string.Join(",", f.attr.Select(v => v.ToString()).ToArray()) + "],\"luck\":" + f.luck
                 + ",\"base\":{\"hp\":" + F1(f.bs.maxHealth) + ",\"physical\":" + F1(f.bs.physicalPower) + ",\"magical\":" + F1(f.bs.magicalPower) + ",\"healing\":" + F1(f.bs.healingPower)
                 + ",\"armour\":" + F1(f.bs.armour) + ",\"resistance\":" + F1(f.bs.resistance) + "}"
                 + ",\"growth\":{\"hp\":" + F1(g.hp) + ",\"physical\":" + F1(g.physical) + ",\"magical\":" + F1(g.magical) + ",\"healing\":" + F1(g.healing)
                 + ",\"armour\":" + F1(g.armour) + ",\"resistance\":" + F1(g.resistance) + "}"
                 + ",\"final\":{\"maxHp\":" + F1(f.maxHp) + ",\"physical\":" + F1(f.physical) + ",\"magical\":" + F1(f.magical) + ",\"healing\":" + F1(f.healing)
                 + ",\"armour\":" + F1(f.armour) + ",\"resistance\":" + F1(f.resistance) + "}"
                 + ",\"weapon\":" + J(f.weaponName) + ",\"weaponQuality\":" + J(f.quality.ToString()) + ",\"ownerMul\":" + f.ownerMul.ToString(CultureInfo.InvariantCulture)
                 + ",\"proficiency\":" + F0(f.prof) + ",\"attackType\":" + J(f.attack.ToString()) + "}";
        }

        static string Json(List<Encounter> list, string preset, int seed, GrowthProfile p, StatTuning t)
        {
            var sb = new StringBuilder();
            sb.Append(_runtimeReport ? "{\"mode\":\"B\",\"tag\":\"timing-dependent\",\"preset\":" : "{\"mode\":\"A\",\"tag\":\"reproducible estimate\",\"preset\":").Append(J(preset)).Append(",\"seed\":").Append(seed)
              .Append(",\"growthProfileVersion\":").Append(p.version)
              .Append(",\"tuning\":{\"weaponScaling\":").Append(J(t.weaponScaling.ToString())).Append(",\"defenceK\":").Append(F1(t.defenceK)).Append(",\"resistanceK\":").Append(F1(t.resistanceK))
              .Append(",\"armourStandardCap\":").Append(t.armourStandardCap.ToString(CultureInfo.InvariantCulture)).Append(",\"critChanceCap\":").Append(t.critChanceCap.ToString(CultureInfo.InvariantCulture))
              .Append(",\"critMultiplierCap\":").Append(t.critMultiplierCap.ToString(CultureInfo.InvariantCulture)).Append("}")
              .Append(_runtimeReport ? ",\"notMeasured\":[\"attack attempts\",\"crits\",\"damage prevented by each layer\",\"poise checks\",\"staggers\"]"
                                      : ",\"notModelled\":[\"walking and spacing\",\"weapon pickup\",\"AI tactics\",\"skills and talents\",\"regeneration\",\"shield quality\",\"projectiles\"]")
              .Append(",\"encounters\":[");
            for (int i = 0; i < list.Count; i++)
            {
                var e = list[i];
                var d = e.durations.OrderBy(x => x).ToList();
                if (i > 0) sb.Append(',');
                sb.Append("{\"name\":").Append(J(e.name)).Append(",\"seed\":").Append(e.seed).Append(",\"k\":").Append(e.k > 0 ? F0(e.k) : "null")
                  .Append(",\"weaponScaling\":").Append(e.overrideScaling ? J(e.scaling.ToString()) : "null").Append(",\"fights\":").Append(e.fights)
                  .Append(",\"heroWins\":").Append(e.winsA).Append(",\"enemyWins\":").Append(e.winsB).Append(",\"draws\":").Append(e.draws).Append(",\"timeouts\":").Append(e.timeouts)
                  .Append(",\"duration\":{\"mean\":").Append(F1(d.Average())).Append(",\"median\":").Append(F1(Pct(d, 0.5f))).Append(",\"p10\":").Append(F1(Pct(d, 0.1f)))
                  .Append(",\"p90\":").Append(F1(Pct(d, 0.9f))).Append(",\"min\":").Append(F1(d[0])).Append(",\"max\":").Append(F1(d[d.Count - 1]))
                  .Append(",\"buckets\":[").Append(string.Join(",", Distribution(e.durations).Select(c => c.ToString()).ToArray())).Append("]}")
                  .Append(",\"hero\":").Append(JFighter(e.fa)).Append(",\"enemy\":").Append(JFighter(e.fb)).Append('}');
            }
            sb.Append("]}");
            return sb.ToString();
        }

        static readonly string[] Ramp = { "#cce3fd", "#84b9f3", "#338ced", "#1b64be", "#0e3d7e" };   // sequential blue, light to dark: short to long fights

        static string Html(List<Encounter> list, string preset, int seed, GrowthProfile p, StatTuning t, string summary)
        {
            var h = new StringBuilder();
            h.Append("<!DOCTYPE html><html lang=\"en-GB\"><head><meta charset=\"utf-8\"><title>Combat Laboratory: ").Append(Esc(preset)).Append("</title><style>")
             .Append(":root{--s:#fff;--p:#f9f9f9;--t1:#191919;--t2:#666;--g:#e6e6e6}")
             .Append("@media(prefers-color-scheme:dark){:root{--s:#191919;--p:#0b0b0b;--t1:#efefef;--t2:#9c9c9c;--g:#333}}")
             .Append("body{font:14px/1.45 system-ui,sans-serif;background:var(--p);color:var(--t1);margin:24px}h1{font-size:22px}.note{color:var(--t2)}")
             .Append("table{border-collapse:collapse;font-size:12px;background:var(--s)}td,th{padding:3px 8px;border-bottom:1px solid var(--g);text-align:right;white-space:nowrap}")
             .Append("th:first-child,td:first-child{text-align:left}.bar{display:flex;gap:2px;width:220px;height:12px}.bar i{display:block;height:12px}.bar i:first-child{border-radius:4px 0 0 4px}.bar i:last-child{border-radius:0 4px 4px 0}")
             .Append(".lg span{margin-right:12px}.sw{display:inline-block;width:10px;height:10px;border-radius:2px;margin-right:4px;vertical-align:middle}details{margin:4px 0}")
             .Append("</style></head><body>");
            if (_runtimeReport)
                h.Append("<h1>Combat Laboratory, Mode B (runtime): ").Append(Esc(preset)).Append("</h1>")
                 .Append("<p class=\"note\"><b>Real fights in Play mode, timing-dependent</b> (seed ").Append(seed).Append(" sets the start, frame timing can still change the end). Growth profile version ")
                 .Append(p.version).Append(". Weapon scaling ").Append(t.weaponScaling).Append(", K ").Append(F0(t.defenceK))
                 .Append(". Durations are seconds from spawn, arrival and weapon pickup included, as the game counts them. Attack attempts, crits and the damage each defence layer removed are not measured here: ")
                 .Append("\"hits to kill\" counts landed hits in fights that fighter won. HP and the fighter details are the Laboratory's calculation; the runtime values are in the runtime analysis below.</p>");
            else
                h.Append("<h1>Combat Laboratory, Mode A: ").Append(Esc(preset)).Append("</h1>")
                 .Append("<p class=\"note\"><b>Mathematical estimate, reproducible with seed ").Append(seed).Append(".</b> Growth profile version ").Append(p.version)
                 .Append(". Weapon scaling ").Append(t.weaponScaling).Append(" unless the encounter says otherwise; K ").Append(F0(t.defenceK))
                 .Append(". Durations are model seconds: fighters start in reach, with no walking, spacing, weapon pickup, AI tactics, skills, regeneration or projectiles. ")
                 .Append("Use them to compare encounters with each other, and Mode B for real fight time.</p>");
            h.Append("<p class=\"lg note\">Fight length: ");
            for (int i = 0; i < 5; i++) h.Append("<span><i class=\"sw\" style=\"background:").Append(Ramp[i]).Append("\"></i>").Append(BucketNames[i]).Append("</span>");
            h.Append("</p><table><tr><th>Encounter</th><th>Hero win</th><th>Enemy win</th><th>Draw</th><th>Median s</th><th>p10</th><th>p90</th><th>Fight length</th>")
             .Append("<th>Hero HP (calc.)</th><th>Enemy HP (calc.)</th><th>Hero avg hit</th><th>Enemy avg hit</th><th>Hero crit</th><th>Hero hits to kill (won)</th><th>Enemy hits to kill (won)</th><th>Prevented by defence (hero hits)</th></tr>");
            foreach (var e in list)
            {
                var d = e.durations.OrderBy(x => x).ToList();
                var dist = Distribution(e.durations);
                h.Append("<tr><td>").Append(Esc(e.name)).Append("</td><td>").Append(P0(e.winsA / (double)e.fights)).Append("</td><td>").Append(P0(e.winsB / (double)e.fights))
                 .Append("</td><td>").Append(P0(e.draws / (double)e.fights)).Append("</td><td>").Append(F1(Pct(d, 0.5f))).Append("</td><td>").Append(F1(Pct(d, 0.1f)))
                 .Append("</td><td>").Append(F1(Pct(d, 0.9f))).Append("</td><td><div class=\"bar\" title=\"");
                for (int i = 0; i < 5; i++) h.Append(BucketNames[i]).Append(": ").Append(dist[i]).Append(i < 4 ? ", " : "");
                h.Append("\">");
                for (int i = 0; i < 5; i++) if (dist[i] > 0) h.Append("<i style=\"background:").Append(Ramp[i]).Append(";flex:").Append(dist[i]).Append("\"></i>");
                h.Append("</div></td><td>").Append(F0(e.fa.maxHp)).Append("</td><td>").Append(F0(e.fb.maxHp))
                 .Append("</td><td>").Append(F1(e.ta.landed > 0 ? e.ta.damage / e.ta.landed : 0)).Append("</td><td>").Append(F1(e.tb.landed > 0 ? e.tb.damage / e.tb.landed : 0))
                 .Append("</td><td>").Append(e.ta.landed > 0 && !_runtimeReport ? P0(e.ta.crits / (double)e.ta.landed) : "-")
                 .Append("</td><td>").Append(e.ta.winHits.Count > 0 ? F2(e.ta.winHits.Average()) : "-").Append("</td><td>").Append(e.tb.winHits.Count > 0 ? F2(e.tb.winHits.Average()) : "-")
                 .Append("</td><td>").Append(_runtimeReport ? "-" : P0((e.ta.preventedArmour + e.ta.preventedResistance) / System.Math.Max(1.0, e.ta.damage + e.ta.preventedArmour + e.ta.preventedResistance + e.ta.preventedBlock)))
                 .Append("</td></tr>");
            }
            h.Append("</table>");
            h.Append("<h2 style=\"font-size:17px\">Fighters</h2>");
            foreach (var e in list.Take(200))
            {
                h.Append("<details><summary>").Append(Esc(e.name)).Append("</summary><table><tr><th></th><th>Hero</th><th>Enemy</th></tr>");
                Row(h, "Archetype, quality, level", e.fa.archetype + ", " + e.fa.tier + ", " + e.fa.level, e.fb.archetype + ", " + e.fb.tier + ", " + e.fb.level);
                Row(h, "Start attributes", string.Join("/", e.fa.start.Select(v => v.ToString()).ToArray()), string.Join("/", e.fb.start.Select(v => v.ToString()).ToArray()));
                Row(h, "Attributes now (cap)", string.Join("/", e.fa.attr.Select(v => v.ToString()).ToArray()) + " (" + e.fa.cap + ")", string.Join("/", e.fb.attr.Select(v => v.ToString()).ToArray()) + " (" + e.fb.cap + ")");
                Row(h, "Base HP / Phys / Mag / Arm / Res", BaseLine(e.fa.bs), BaseLine(e.fb.bs));
                Row(h, "Growth HP / Phys / Mag / Arm / Res", GrowthLine(e.fa.growth), GrowthLine(e.fb.growth));
                Row(h, "Final HP / Phys / Mag / Arm / Res", F0(e.fa.maxHp) + " / " + F0(e.fa.physical) + " / " + F0(e.fa.magical) + " / " + F0(e.fa.armour) + " / " + F0(e.fa.resistance),
                                                            F0(e.fb.maxHp) + " / " + F0(e.fb.physical) + " / " + F0(e.fb.magical) + " / " + F0(e.fb.armour) + " / " + F0(e.fb.resistance));
                Row(h, "Weapon (quality, owner)", e.fa.weaponName + " (" + e.fa.quality + ", x" + e.fa.ownerMul.ToString("0.##", CultureInfo.InvariantCulture) + ")",
                                                  e.fb.weaponName + " (" + e.fb.quality + ", x" + e.fb.ownerMul.ToString("0.##", CultureInfo.InvariantCulture) + ")");
                Row(h, "Proficiency, attack type", F0(e.fa.prof) + ", " + e.fa.attack, F0(e.fb.prof) + ", " + e.fb.attack);
                Row(h, "Policy, history (growth per level)", e.fa.policy + ", " + e.fa.history, e.fb.policy + ", " + e.fb.history);
                Row(h, _runtimeReport ? "Skills" : "Skills (not modelled in Mode A)", e.a.SkillsText(), e.b.SkillsText());
                Row(h, "Dodges / blocks / poise / staggered", e.ta.dodged + " / " + e.ta.blocked + " / " + e.ta.poiseResists + " / " + e.ta.staggers,
                                                              e.tb.dodged + " / " + e.tb.blocked + " / " + e.tb.poiseResists + " / " + e.tb.staggers);
                Row(h, "Overkill", F0(e.ta.overkill), F0(e.tb.overkill));
                h.Append("</table></details>");
            }
            h.Append("<pre class=\"note\">").Append(Esc(summary)).Append("</pre></body></html>");
            return h.ToString();
        }

        static void Row(StringBuilder h, string k, string a, string b)
        {
            h.Append("<tr><td>").Append(Esc(k)).Append("</td><td>").Append(Esc(a)).Append("</td><td>").Append(Esc(b)).Append("</td></tr>");
        }

        static string BaseLine(ArchetypeBaseStats b) { return F0(b.maxHealth) + " / " + F0(b.physicalPower) + " / " + F0(b.magicalPower) + " / " + F0(b.armour) + " / " + F0(b.resistance); }
        static string GrowthLine(GrowthGain g) { return F0(g.hp) + " / " + F0(g.physical) + " / " + F0(g.magical) + " / " + F0(g.armour) + " / " + F0(g.resistance); }
        static string Esc(string s) { return System.Security.SecurityElement.Escape(s ?? ""); }
    }
}
#endif
