// File: Assets/Scripts/Fighters/HallOfLegendsData.cs
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Fighters
{
    /// <summary>Which packages the Hall shows besides the ones on sale. Only in the editor and in development builds; a release build always uses Off.</summary>
    public enum LegendPreviewMode
    {
        [Tooltip("Production rules: on sale (or already bought) and at least one released model.")]
        Off,
        [Tooltip("Every package with at least one model ticked 'available' in ExpansionCharacters, on sale or not.")]
        ReleasedModels,
        [Tooltip("Every package in this asset, finished or not (layout and performance tests).")]
        Everything
    }

    /// <summary>Something a statue holds or wears for show. Looks only: it never becomes a weapon and grants nothing.</summary>
    [Serializable]
    public sealed class LegendProp
    {
        [Tooltip("The model (an FBX or prefab). Any scripts and colliders on it are removed.")]
        public GameObject model;
        [Tooltip("The bone or socket it hangs from: handslot.r, handslot.l, or a humanoid bone name such as Chest or LeftHand. Empty = the right hand.")]
        public string attachTo = "handslot.r";
        public Vector3 localPosition;
        public Vector3 localEuler;
        [Min(0.01f)] public float scale = 1f;
    }

    /// <summary>One appearance in a package (Male Farmer, Pristine 4GTN): its own model, statue pose, place on the pedestal and presentation.</summary>
    [Serializable]
    public sealed class LegendModel
    {
        [Tooltip("What the Hall calls this appearance (\"Male Farmer\", \"Pristine\").")]
        public string label = "";
        [Tooltip("The catalog model id (the fighter prefab's file name, e.g. Male_Farmer). Its 'available' tick in ExpansionCharacters decides whether it counts as released.")]
        public string modelId = "";
        [Tooltip("The model that stands on the pedestal. A copy is made and stripped of every script, collider and physics part.")]
        public GameObject prefab;
        [Tooltip("A Large model (4GTN, Orc Brute, Monstrosity): wider pedestal by default.")]
        public bool large;

        [Header("Statue")]
        [Tooltip("The animation the statue is frozen in (any Humanoid clip).")]
        public AnimationClip statueClip;
        [Tooltip("Where in that animation it is frozen: 0 = first frame, 1 = last frame.")]
        [Range(0f, 1f)] public float statueTime;
        [Tooltip("Where it stands on the pedestal top, as you look at the pedestal: x = left/right (+ = your right), y = back/front (+ = towards you). Hall units; 0,0 = the middle.")]
        public Vector2 pedestalPosition;
        [Tooltip("Turn in degrees. 0 = facing the player; + turns its face towards your left (use + on the right-hand statue of a pair to turn it towards its partner).")]
        [Range(-180f, 180f)] public float yaw;
        [Tooltip("Size on top of the hall's Character Scale.")]
        [Min(0.05f)] public float scale = 1f;
        [Tooltip("Lifts (+) or sinks (-) the statue from where it stands on the pedestal top, in hall units.")]
        public float heightAdjust;
        [Tooltip("A signature weapon shown in its hands, placed like the arena places it. Looks only: nothing is equipped or granted.")]
        public Weaponary.WeaponDefinition displayWeapon;
        [Tooltip("Turn of the display weapon in the right hand socket, in degrees, on top of where the arena puts it.")]
        public Vector3 weaponEuler;
        [Tooltip("Shift of the display weapon in the right hand socket's own units.")]
        public Vector3 weaponOffset;
        [Tooltip("Turn of the offhand item (shield) in the left hand socket, in degrees.")]
        public Vector3 offhandEuler;
        [Tooltip("Shift of the offhand item in the left hand socket's own units.")]
        public Vector3 offhandOffset;
        [Tooltip("Off: the model's own origin (its feet) stands on the pedestal top. On: the lowest posed bone is put on the top instead (for kneeling or crouching poses).")]
        public bool snapLowestPoint;
        [Tooltip("Other things to hold or wear for show.")]
        public List<LegendProp> props = new List<LegendProp>();

        [Header("Presentation (tapped: it wakes, walks to the presentation area and kneels)")]
        [Tooltip("Played on the pedestal as it breaks free (the marble cracks off about a third of the way in). Empty = a short shudder.")]
        public AnimationClip awakenClip;
        [Tooltip("Looped while it walks to the presentation area and back.")]
        public AnimationClip walkClip;
        [Tooltip("The kneel in front of the player: played once and held at Kneel Time.")]
        public AnimationClip acknowledgeClip;
        [Tooltip("Where the acknowledge clip is held: 0 = first frame, 1 = last frame. Move it until the pose is the deepest kneel.")]
        [Range(0f, 1f)] public float kneelTime = 0.45f;
        [Tooltip("Looped in front of the player when there is no acknowledge clip.")]
        public AnimationClip presentIdleClip;
        [Tooltip("Looped while it walks back to its pedestal. Empty = the walk clip.")]
        public AnimationClip returnClip;
        [Tooltip("Where it stops in the presentation area, relative to the area's centre (hall units).")]
        public Vector2 presentationPosition;
        [Range(-180f, 180f)] public float presentationYaw;

        [Header("Own sounds and effects (optional)")]
        public AudioClip awakenSound;
        public AudioClip footstepSound;
        public AudioClip acknowledgeSound;
        public GameObject awakenEffect;

        [Header("Spoken lines")]
        [Tooltip("This appearance's own lines: one is shown in a speech bubble when it kneels before you. Empty = the package's Spoken Lines, " +
                 "else the built-in ones. Set Up Hall of Legends fills them in (only while empty), so edit them freely.")]
        [TextArea(1, 3)] public List<string> kneelLines = new List<string>();
    }

    /// <summary>
    /// The built-in lines a legend says as it kneels before you (British English). Each appearance has its own (the Male and Female Farmer,
    /// the Pristine and Forgotten 4GTN), looked up by model id first and archetype id second. Set Up Hall of Legends copies them into each
    /// model's Spoken Lines, where they can be edited.
    /// </summary>
    public static class LegendLines
    {
        static readonly string[] Any =
        {
            "I am ready to serve you, my liege.",
            "Command me, my liege. My blade is yours.",
            "At last, someone worth following."
        };

        static readonly Dictionary<string, string[]> Lines = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            { "Male_Farmer", new[]
                {
                    "My liege, I've ploughed harder ground than any battlefield.",
                    "Aye, my liege. Let's see what needs uprooting.",
                    "I'll sow your victory and let the enemy reap it.",
                    "My liege, there's no weed too stubborn for this old farmer.",
                    "A good day's fighting beats a bad day's harvest.",
                    "My liege, I brought my tools. They'll do nicely.",
                    "I've buried enough turnips. Time to bury some pride.",
                    "You've got yourself a hard worker, my liege.",
                    "No fancy sword needed. A sharp tool and a steady hand will do.",
                    "I'll defend your honour like I'd defend my cabbage patch."
                } },
            { "Female_Farmer", new[]
                {
                    "My liege, I've raised crops in worse conditions than these.",
                    "Right then. Who's been trampling the garden?",
                    "I'll keep your enemies in line, my liege. Just like my chickens.",
                    "A little hard work never hurt anyone. Except your enemies.",
                    "My liege, I hope these warriors are tougher than my old hens.",
                    "I've wrestled pigs with better manners than most knights.",
                    "My liege, I'll have this battlefield tidied up in no time.",
                    "There's nothing a good shovel and some determination can't fix.",
                    "My liege, shall I bring the saw or the shovel? Best bring both.",
                    "They'll learn not to meddle with a woman and her harvest."
                } },
            { "Cleric", new[]
                {
                    "My liege, may my hands mend what my enemies seek to break.",
                    "Mercy for the wounded. Judgement for the wicked.",
                    "I shall stand between you and the darkness, my liege.",
                    "Even the smallest flame can banish the deepest shadow.",
                    "My liege, let faith be our shield and courage our sword.",
                    "Fear not the darkness. It has more reason to fear us.",
                    "By sacred oath, my liege, your cause shall be mine.",
                    "I offer healing freely. The undead may expect rather less.",
                    "My liege, may our victories bring peace to those who need it.",
                    "A gentle heart need not wield a gentle hammer."
                } },
            { "Engineer", new[]
                {
                    "My liege, everything works. Mostly. Shall we begin?",
                    "I've tightened the bolts and loosened the safety regulations.",
                    "My liege, I've built something splendidly unnecessary.",
                    "The turret's ready. Mind where you're standing.",
                    "Your enemies won't know what hit them, my liege. Neither will I.",
                    "A bit of ingenuity and a generous amount of gunpowder.",
                    "My liege, permission to make some rather impressive noise?",
                    "I've calculated the risks. Then I ignored the boring ones.",
                    "My liege, leave the complicated destruction to me.",
                    "Nothing builds character quite like an unexpected explosion."
                } },
            { "Lorekeeper", new[]
                {
                    "My liege, history awaits another worthy entry.",
                    "I know seventeen ways to win this battle. Eighteen, if we cheat.",
                    "Your service shall be an honour, my liege, and excellent research.",
                    "Ignorance is dangerous. Fortunately, I am exceptionally dangerous.",
                    "My liege, let us give future scholars something worth studying.",
                    "I shall endeavour to keep our obituary section rather brief.",
                    "My liege, knowledge is power. Application is considerably louder.",
                    "Our enemies appear to have neglected their historical studies.",
                    "I have prepared several strategies, my liege. And a bibliography.",
                    "The pen is mightier than the sword. I carry both, metaphorically."
                } },
            { "4GTN", new[]
                {
                    "COMBAT PARAMETERS VERIFIED. YOUR WILL IS MY DIRECTIVE, MY LIEGE.",
                    "LOYALTY PROTOCOL ESTABLISHED. FAILURE IS NOT AN OPTION.",
                    "MY LIEGE, ALL SYSTEMS READY. AUTHORISE ENGAGEMENT.",
                    "THREAT ASSESSMENT COMPLETE. CONFIDENCE LEVEL: ABSOLUTE.",
                    "UNIT 4GTN ACKNOWLEDGES YOUR AUTHORITY, MY LIEGE.",
                    "TACTICAL SUPERIORITY IS NOT A BOAST. IT IS A CALCULATION.",
                    "MY LIEGE, YOUR SAFETY IS NOW MY PRIMARY OBJECTIVE.",
                    "BLADE CALIBRATED. OPPOSITION MAY BEGIN REGRETTING ITS DECISIONS.",
                    "COMMAND AUTHORITY ACCEPTED, MY LIEGE. HONOUR PROTOCOL ACTIVE.",
                    "EMOTIONAL RESPONSE UNAVAILABLE. ENTHUSIASM SIMULATED SUCCESSFULLY."
                } },
            { "4GTN_Forgotten", new[]
                {
                    "MY LIEGE, THE YEARS HAVE WORN MY ARMOUR. NOT MY PURPOSE.",
                    "MEMORY FRAGMENTS MISSING. LOYALTY REMAINS INTACT.",
                    "ANCIENT DIRECTIVES RESTORED. I SHALL SERVE AGAIN, MY LIEGE.",
                    "THE WORLD HAS FORGOTTEN MY NAME. MY BLADE HAS NOT.",
                    "MY LIEGE, THIS UNIT HAS ENDURED. YOUR ENEMIES SHALL NOT.",
                    "PREVIOUS COMMANDER: UNKNOWN. CURRENT COMMANDER: ACCEPTED.",
                    "CORROSION DETECTED. RESOLVE UNAFFECTED, MY LIEGE.",
                    "CENTURIES OF SILENCE. AT LAST, A WORTHY COMMAND.",
                    "MY LIEGE, OBSOLETE DOES NOT MEAN HARMLESS.",
                    "ARCHIVED WARS: NUMEROUS. UNFINISHED BUSINESS: CONSIDERABLE."
                } },
            { "OrcBrute", new[]
                {
                    "My liege, Brute ready. Which things need smashing?",
                    "Brute kneel carefully. Floor look expensive.",
                    "Brute fight for you, my liege. Brute not good at much else.",
                    "Enemies wear armour? Good. Makes better crunch.",
                    "My liege, Brute bring big muscles. You bring clever thoughts.",
                    "Brute promise to protect little friends. Even annoying ones.",
                    "My liege, Brute can count enemies. One, two, lots.",
                    "Brute like shiny crown. Brute protect shiny crown.",
                    "My liege, Brute not scared. Brute too big for scared.",
                    "Brute do honourable fighting. Still lots of smashing."
                } },
            { "Monstrosity", new[]
                {
                    "My liege... these broken hands... are yours.",
                    "Grrrh... someone finally... wants me.",
                    "I shall guard you... my liege... until my stitches fail.",
                    "They feared my face... you saw my strength.",
                    "My liege... give me purpose... not pity.",
                    "Grrrh... I remember pain... I shall spare you mine.",
                    "My liege... I am many pieces... but one loyal heart.",
                    "Others ran from me... I shall never run from you.",
                    "Grrrh... my liege... even monsters can keep promises.",
                    "I was made to frighten... perhaps now... to protect."
                } },
            { "SpaceRanger", new[]
                {
                    "Command recognised, my liege. Ranger standing by.",
                    "No satellites, no backup. Still operational.",
                    "My liege, give me a target and consider it handled.",
                    "Local technology assessment: charmingly medieval.",
                    "Your six is covered, my liege. Whatever you call six here.",
                    "Different planet, same mission. Protect the commander.",
                    "My liege, ammunition checked. Medieval diplomacy optional.",
                    "I've faced worse than dragons. Though dragons are a new one.",
                    "Awaiting mission parameters, my liege. Copy that?",
                    "No extraction scheduled. Guess I'm staying for the campaign."
                } }
        };

        // The first draft lines (before Carl wrote the real ones), by archetype id: a package still holding exactly these was never edited by hand.
        static readonly Dictionary<string, string[]> FirstDraft = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            { "Farmer", new[]
                {
                    "The harvest can wait. I am ready to serve you, my liege.",
                    "I've a strong back and a sharp saw. Point me at the trouble.",
                    "Fought off foxes, crows and taxmen. Your enemies don't frighten me."
                } },
            { "Cleric", new[]
                {
                    "The light has led me to you. I am yours to command, my liege.",
                    "I shall mend your wounds and humble your foes.",
                    "Bless this alliance. Now, who needs smiting?"
                } },
            { "Engineer", new[]
                {
                    "Give me a spanner and a reason, my liege.",
                    "Every problem has a solution. Most of mine go bang.",
                    "Reporting for duty. Mind the sparks."
                } },
            { "Lorekeeper", new[]
                {
                    "I have read of your deeds, my liege. Let me help write the next chapter.",
                    "Knowledge is a weapon. Allow me to wield it for you.",
                    "Every legend needs a chronicler. And a bodyguard."
                } },
            { "4GTN", new[]
                {
                    "UNIT REACTIVATED. AWAITING ORDERS, MY LIEGE.",
                    "DIRECTIVE ACCEPTED: PROTECT THE LIEGE.",
                    "SYSTEMS NOMINAL. HOSTILES WILL BE... RECYCLED."
                } },
            { "OrcBrute", new[]
                {
                    "Brute serve you now, liege. Brute smash who you say.",
                    "Point Brute at enemies. Brute do the rest.",
                    "Small king. Big orc. Good team."
                } },
            { "Monstrosity", new[]
                {
                    "Grrrh... I... serve... my liege.",
                    "Hungry... for your enemies. Only your enemies.",
                    "They called me a monster. You call me yours."
                } },
            { "SpaceRanger", new[]
                {
                    "Ranger reporting for duty, my liege. Long way from home, but ready.",
                    "Weapons charged, visor down. Where do you need me?",
                    "Crossed the stars to get here. Let's make it worth the trip."
                } },
            { "", new[]
                {
                    "I am ready to serve you, my liege.",
                    "Command me, my liege. My blade is yours.",
                    "At last, someone worth following."
                } }
        };

        /// <summary>The built-in lines for one appearance: its own (by model id), else its archetype's, else a general set.</summary>
        public static IList<string> For(string modelId, string archetypeId)
        {
            string[] l;
            if (!string.IsNullOrEmpty(modelId) && Lines.TryGetValue(modelId.Trim(), out l)) return l;
            if (!string.IsNullOrEmpty(archetypeId) && Lines.TryGetValue(archetypeId.Trim(), out l)) return l;
            return Any;
        }

        /// <summary>The archetype's built-in lines (the package fallback): the archetype's own, else the general set.</summary>
        public static IList<string> Defaults(string archetypeId) { return For(null, archetypeId); }

        /// <summary>True when these lines are exactly the first draft for this archetype (or the general first draft): never edited by hand.</summary>
        public static bool IsFirstDraft(IList<string> lines, string archetypeId)
        {
            if (lines == null) return false;
            var clean = new List<string>();
            foreach (var x in lines) if (!string.IsNullOrEmpty(x) && x.Trim().Length > 0) clean.Add(x.Trim());
            if (clean.Count == 0) return false;
            string[] d;
            if (FirstDraft.TryGetValue(archetypeId ?? "", out d) && Same(clean, d)) return true;
            return FirstDraft.TryGetValue("", out d) && Same(clean, d);
        }

        static bool Same(List<string> a, string[] b)
        {
            if (a.Count != b.Length) return false;
            for (int i = 0; i < b.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }
    }

    /// <summary>
    /// One archetype as the Hall shows it: one pedestal, one nameplate, one price, one purchase and one unlock, with one or more appearances
    /// standing on it (both Farmers, both 4GTNs). Nothing about the archetype itself is copied here: name, lore and skills come from the
    /// ArchetypeDefinition, the price and the sale switch from ExpansionCharacters, the unlock from ArchetypeUnlocks.
    /// </summary>
    [Serializable]
    public sealed class LegendPackage
    {
        [Tooltip("The archetype id (the one unlocks and offers are stored under).")]
        public string archetypeId = "";
        public ArchetypeDefinition archetype;
        [Tooltip("Shown on the nameplate. Empty = the archetype's own name.")]
        public string displayName = "";
        [Tooltip("Off = never shown, not even in the development preview.")]
        public bool enabled = true;
        public List<LegendModel> models = new List<LegendModel>();

        [Header("Pedestal (0 = the hall's default for this many models)")]
        [Min(0f)] public float pedestalWidth;
        [Min(0f)] public float pedestalDepth;
        [Min(0f)] public float pedestalHeight;

        [Header("Shared sounds and effects (optional; played once for the whole package)")]
        public AudioClip selectSound;
        public AudioClip awakenSound;
        public AudioClip returnSound;
        public GameObject awakenEffect;

        [Header("Spoken lines")]
        [Tooltip("Shared lines for every appearance on this pedestal, used by an appearance that has no Spoken Lines of its own. Empty = the built-in lines.")]
        [TextArea(1, 3)] public List<string> kneelLines = new List<string>();
        [Tooltip("The recorded voice for each line above, in the same order (line 1 = voice 1). An empty slot is just the bubble. " +
                 "Set Up Hall of Legends fills empty slots from Assets/Audio/Legends/<archetype id>/<archetype id>_Kneel_01, _02...")]
        public List<AudioClip> kneelVoices = new List<AudioClip>();

        /// <summary>A line for this appearance to say as it kneels: its own lines first, then the package's (with their recorded voice), then the built-in ones.</summary>
        public string PickKneelLine(LegendModel model, out AudioClip voice)
        {
            voice = null;
            if (model != null && model.kneelLines != null)
            {
                var mine = new List<string>();
                foreach (var l in model.kneelLines) if (!string.IsNullOrEmpty(l) && l.Trim().Length > 0) mine.Add(l.Trim());
                if (mine.Count > 0) return mine[UnityEngine.Random.Range(0, mine.Count)];
            }
            var own = new List<int>();
            if (kneelLines != null)
                for (int i = 0; i < kneelLines.Count; i++)
                    if (!string.IsNullOrEmpty(kneelLines[i]) && kneelLines[i].Trim().Length > 0) own.Add(i);
            if (own.Count > 0)
            {
                int i = own[UnityEngine.Random.Range(0, own.Count)];
                if (kneelVoices != null && i < kneelVoices.Count) voice = kneelVoices[i];
                return kneelLines[i].Trim();
            }
            var list = LegendLines.For(model != null ? model.modelId : null, archetypeId);
            return list.Count > 0 ? list[UnityEngine.Random.Range(0, list.Count)] : "";
        }

        public string Name
        {
            get
            {
                if (!string.IsNullOrEmpty(displayName)) return displayName;
                if (archetype != null && !string.IsNullOrEmpty(archetype.displayName)) return archetype.displayName;
                return archetypeId;
            }
        }

        public bool HasLarge
        {
            get { foreach (var m in models) if (m != null && m.large) return true; return false; }
        }

        public int ModelCount
        {
            get { int n = 0; foreach (var m in models) if (m != null && m.prefab != null) n++; return n; }
        }
    }

    /// <summary>
    /// The Hall of Legends: which archetype packages stand in it and how it is laid out. Lives in Resources (loaded by name), made and topped up by
    /// Tools > Kaiju > Shop > Hall of Legends > Set Up Hall of Legends, which never changes a package or value that is already here.
    /// Distances are in hall units (one KayKit model unit) before the whole hall is scaled down onto the table by Stage Scale.
    /// </summary>
    [CreateAssetMenu(fileName = "HallOfLegends", menuName = "Kaiju/Hall of Legends")]
    public sealed class HallOfLegendsData : ScriptableObject
    {
        public const string ResourcePath = "HallOfLegends";

        public List<LegendPackage> packages = new List<LegendPackage>();

        [Header("Size on the table")]
        [Tooltip("Scale of the whole hall in AR: 0.06 = a 2-unit-tall Farmer stands 12 cm tall.")]
        [Min(0.005f)] public float stageScale = 0.06f;
        [Tooltip("Size of every character on top of its own scale.")]
        [Min(0.05f)] public float characterScale = 1f;
        [Tooltip("The fighter prefabs are scaled to 0.1 for the arena. A statue's model uses this scale instead (Large and normal models keep their size difference). Stage Scale then shrinks the whole hall, statues included, onto the table.")]
        [Min(0.01f)] public float modelScale = 0.5f;
        [Tooltip("How far above the pedestal top every statue's feet stand (hall units).")]
        public float statueLift = 0.02f;

        [HideInInspector, Tooltip("Which set of the setup tool's defaults this asset has had (the tool updates only values still at an older default).")]
        public int defaultsVersion;

        [Header("Semicircle (the open side faces the player)")]
        [Tooltip("How far round the pedestals stand, in degrees.")]
        [Range(30f, 240f)] public float arcAngle = 150f;
        [Tooltip("Distance from the centre of the presentation area to the pedestals. 0 = as small as the pedestals allow.")]
        [Min(0f)] public float arcRadius = 0f;
        [Tooltip("The automatic radius never goes below this.")]
        [Min(0.5f)] public float minArcRadius = 4f;
        [Tooltip("The automatic radius never goes above this: packages that do not fit go into the next group.")]
        [Min(1f)] public float maxArcRadius = 9f;
        [Tooltip("Gap between two pedestals, along the arc.")]
        [Min(0f)] public float pedestalSpacing = 0.6f;
        [Tooltip("The most packages in one group (the arrows switch groups).")]
        [Min(1)] public int maxPackagesPerGroup = 8;

        [Header("Default pedestal size (a package can set its own)")]
        [Tooltip("Width per normal-sized model on the pedestal.")]
        [Min(0.2f)] public float pedestalWidthPerModel = 1.3f;
        [Tooltip("Width per Large model on the pedestal.")]
        [Min(0.2f)] public float largePedestalWidthPerModel = 2.1f;
        [Min(0.2f)] public float pedestalDepth = 1.4f;
        [Min(0.2f)] public float largePedestalDepth = 1.9f;
        [Min(0.05f)] public float pedestalHeight = 0.45f;

        [Header("Presentation area (the open middle)")]
        [Tooltip("How fast an awakened legend walks, in hall units per second.")]
        [Min(0.1f)] public float walkSpeed = 1.6f;
        [Tooltip("Its centre: x = left/right, y = towards the pedestals (+) or the player (-).")]
        public Vector2 presentationCentre = Vector2.zero;
        [Tooltip("Width and depth. Room for a pair of Large characters side by side.")]
        public Vector2 presentationSize = new Vector2(5f, 3f);
        [Tooltip("Seconds between the two speech bubbles of a pair (the Farmers, the 4GTNs), after the first has gone, and before Murray speaks.")]
        [Min(0f)] public float speechGap = 0.35f;

        [Header("Murray, the curator (his lines and how chatty he is: MerchantDialogue asset, Hall of Legends section)")]
        [Tooltip("Off = no Murray in the hall.")]
        public bool murray = true;
        [Tooltip("Where he stands on the floor, as a share of the floor's radius: x = left (-) / right (+), y = towards the pedestals (+) or the player (-).")]
        public Vector2 murrayPosition = new Vector2(0.62f, -0.55f);
        [Tooltip("Which way he faces: 180 = straight at the player; 200 turns him a little towards the middle.")]
        [Range(-180f, 360f)] public float murrayYaw = 200f;
        [Tooltip("His size compared with a legend.")]
        [Min(0.1f)] public float murrayScale = 1f;

        [Header("Looks")]
        [Tooltip("Kaiju/Statue material for the characters (the marble).")]
        public Material statueMaterial;
        [Tooltip("Kaiju/Statue material for the pedestals and the floor (stone).")]
        public Material pedestalMaterial;
        [Tooltip("Kaiju/HallGlow material for the selected pedestal.")]
        public Material glowMaterial;
        public Color nameColour = new Color(1f, 0.82f, 0.36f, 1f);
        public Color unlockedColour = new Color(0.55f, 0.95f, 0.55f, 1f);
        public Color glowColour = new Color(1f, 0.78f, 0.30f, 1f);

        [Header("Development (editor and development builds only)")]
        [Tooltip("Shows packages that are not on sale yet, without unlocking anything or changing ExpansionCharacters. A release build ignores this.")]
        public LegendPreviewMode developmentPreview = LegendPreviewMode.ReleasedModels;

        /// <summary>The asset in Resources, or null when the setup tool has not been run.</summary>
        public static HallOfLegendsData Load()
        {
            return Resources.Load<HallOfLegendsData>(ResourcePath);
        }

        /// <summary>The preview mode in force: Off in release builds, whatever the asset says.</summary>
        public LegendPreviewMode EffectivePreview
        {
            get { return Application.isEditor || Debug.isDebugBuild ? developmentPreview : LegendPreviewMode.Off; }
        }

        /// <summary>The packages to show, in the asset's order.</summary>
        public List<LegendPackage> Visible(ExpansionCharacters expansion, LegendPreviewMode mode)
        {
            var list = new List<LegendPackage>();
            foreach (var p in packages)
                if (IsVisible(p, expansion, mode)) list.Add(p);
            return list;
        }

        static bool IsVisible(LegendPackage p, ExpansionCharacters expansion, LegendPreviewMode mode)
        {
            if (p == null || !p.enabled || p.ModelCount == 0 || string.IsNullOrEmpty(p.archetypeId)) return false;
            if (mode == LegendPreviewMode.Everything) return true;
            bool released = AnyReleased(p, expansion);
            if (mode == LegendPreviewMode.ReleasedModels) return released;
            if (!released) return false;
            if (Economy.ArchetypeUnlocks.IsUnlocked(p.archetypeId)) return true;           // bought ones stay on show
            var offer = expansion != null ? expansion.FindOffer(p.archetypeId) : null;
            return offer != null && offer.forSale;
        }

        static bool AnyReleased(LegendPackage p, ExpansionCharacters expansion)
        {
            if (expansion == null) return false;
            foreach (var m in p.models)
            {
                if (m == null || m.prefab == null) continue;
                var e = expansion.Find(m.modelId);
                if (e != null && e.available) return true;
            }
            return false;
        }

        public float WidthOf(LegendPackage p)
        {
            if (p.pedestalWidth > 0f) return p.pedestalWidth;
            float w = 0f;
            foreach (var m in p.models) if (m != null && m.prefab != null) w += m.large ? largePedestalWidthPerModel : pedestalWidthPerModel;
            return Mathf.Max(pedestalWidthPerModel, w) * Mathf.Max(0.3f, characterScale);
        }

        public float DepthOf(LegendPackage p)
        {
            if (p.pedestalDepth > 0f) return p.pedestalDepth;
            return (p.HasLarge ? largePedestalDepth : pedestalDepth) * Mathf.Max(0.3f, characterScale);
        }

        public float HeightOf(LegendPackage p)
        {
            return p.pedestalHeight > 0f ? p.pedestalHeight : pedestalHeight;
        }

#if UNITY_EDITOR
        /// <summary>Editor only: raised when a value changes in the Inspector, so the preview scene can rebuild at once.</summary>
        public static event Action<HallOfLegendsData> EditorChanged;

        void OnValidate()
        {
            if (EditorChanged != null) EditorChanged(this);
        }
#endif
    }
}
