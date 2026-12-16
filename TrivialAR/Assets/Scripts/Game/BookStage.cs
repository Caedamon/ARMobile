using System;
using System.Collections;
using System.Collections.Generic;
using echo17.EndlessBook;
using Fighters;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Weaponary;
using BookComponent = echo17.EndlessBook.EndlessBook;

namespace Game
{
    /// <summary>
    /// The AR Book on the table (a stage, like the roster and the tombstone).
    /// It draws each page prefab (Fighter, Index, Grave, Text, WeaponPicture, WeaponInfo, Blank) into a texture, hands the textures to the
    /// EndlessBook as page materials, then opens the book. Layout lives in the prefabs; size and facing are the
    /// fields below, so you can tune the book in the Inspector without touching code.
    /// </summary>
    public sealed class BookStage : MonoBehaviour
    {
        [Header("Parts (set by Tools > Kaiju > Game > Create Book Prefabs)")]
        [SerializeField] BookComponent book;
        [Tooltip("The book sits inside this object. Size, facing and position below are applied to it.")]
        [SerializeField] Transform pivot;
        [SerializeField] FighterPageView fighterPagePrefab;
        [SerializeField] GravePageView gravePagePrefab;
        [Tooltip("Shown for padding pages and spare space. Needs a Canvas; no script needed.")]
        [SerializeField] GameObject blankPagePrefab;
        [Tooltip("A copy of this material is made for every page. The EndlessBook 'PageFront' material works.")]
        [SerializeField] Material pageMaterialTemplate;

        [Header("Index, Stats and Armoury pages (set by Tools > Kaiju > Book > Set Up Index, Stats and Armoury)")]
        [SerializeField] IndexPageView indexPagePrefab;
        [SerializeField] TextPageView textPagePrefab;
        [SerializeField] WeaponPicturePageView weaponPicturePagePrefab;
        [SerializeField] WeaponInfoPageView weaponInfoPagePrefab;
        [Tooltip("Every weapon of the Armoury, in the order shown (two pages each: picture on the left, stats and description on the right).")]
        [SerializeField] List<WeaponDefinition> weapons = new List<WeaponDefinition>();
        [Tooltip("The words on the Stats pages (up to 3 headings per page). Change them here; the numbers come from the combat balance, so keep them in step.")]
        [SerializeField] BookTextPage[] statsTexts = BookTexts.DefaultStats();
        [Tooltip("The Rules of the Arena: how a run works, then one page per kind of fight. The first section after the Index.")]
        [SerializeField] BookTextPage[] howToPlayTexts = BookTexts.DefaultHowToPlay();
        [Tooltip("Name of the how-to-play section: on its bookmark and in the Index.")]
        [SerializeField] string howToName = "Arena Rules";
        [Tooltip("Names shown in the Index (and on the tabs under the book, see GameUI > Book Tab Names). Memento Mori = remember that you will die.")]
        [SerializeField] string graveyardTitle = "Memento Mori";
        [Header("Graves1: the Expansion Fallen (a part of Memento Mori, after the arena's graves)")]
        [SerializeField] string expansionFallenTitle = "The Expansion Fallen";
        [TextArea(2, 5)] [SerializeField] string expansionFallenIntro = "Those who went beyond the arena and did not come back. The company remembers them; the stash has already forgotten.";
        [TextArea(2, 5)] [SerializeField] string expansionFallenEmpty = "No names here yet. Keep it that way, if you can.";
        /// <summary>Graves1: show the Expansion Fallen even while it is empty (set by the GameController once the Expansion Arena is open).</summary>
        public static bool ExpansionFallenVisible;
        [Tooltip("Name of the Hero pages (the level-up pages): on their bookmark and in the Index.")]
        [SerializeField] string heroName = "Hero";
        [Tooltip("Name of the section that explains what each stat means (the Stats text pages): on its bookmark and in the Index.")]
        [SerializeField] string statsName = "Stats";
        [Tooltip("Colour of the Hero bookmark.")]
        [SerializeField] Color heroTabColor = new Color(0.72f, 0.60f, 0.14f, 1f);
        [SerializeField] string armouryName = "Armoury";
        [SerializeField] string codexName = "Codex";
        [Tooltip("Name of the Roster section (your living heroes): on its bookmark.")]
        [SerializeField] string rosterName = "Roster";
        [Tooltip("Colour of the Roster bookmark.")]
        [SerializeField] Color rosterTabColor = new Color(0.62f, 0.32f, 0.10f, 1f);

        [Header("Codex (archetype pages, set by Tools > Kaiju > Book > Set Up Codex)")]
        [Tooltip("The archetypes in the order they are shown: two pages each (portrait on the left, lore and modifiers on the right).")]
        [SerializeField] ArchetypeLibrary codexLibrary;
        [Tooltip("Where the models (prefabs) of the archetypes come from. The same catalog the fights use.")]
        [SerializeField] FighterCatalog codexCatalog;
        [Tooltip("Height of a portrait picture in pixels (it is three quarters as wide).")]
        [SerializeField] int codexPortraitSize = 512;
        [Tooltip("How much of the model's height the portrait shows. 1 = the whole body, 0.3 = head and shoulders.")]
        [SerializeField, Range(0.2f, 1f)] float codexFrameHeight = 1f;
        [Tooltip("The pose the models stand in for their portrait (an idle clip), so they do not stand in a T-pose. Set by Set Up Codex from the Animation Pack. Empty = the pose the prefab was saved in.")]
        [SerializeField] AnimationClip codexPose;
        [Tooltip("How far into the pose clip (seconds).")]
        [SerializeField] float codexPoseTime = 0f;
        [Tooltip("Codex pages are drawn when you get near them, not all at once. This many pages ahead of the open spread are kept ready...")]
        [SerializeField, Range(2, 16)] int codexPagesAhead = 6;
        [Tooltip("...and this many behind it. Pages further away are thrown away again to save memory.")]
        [SerializeField, Range(0, 16)] int codexPagesBehind = 4;

        [Header("Hero pages (pages 1 and 2 of the book, before the Index; set by Tools > Kaiju > Book > Set Up Hero Pages)")]
        [Tooltip("The combat balance asset, so the numbers on the Hero pages match the fights (dodge, speed, poise). Empty = the built-in defaults.")]
        [SerializeField] Combat.CombatTuning combatTuning;
        [Tooltip("How much of the hero's height the portrait on the Hero page shows. 1 = the whole body, 0.55 = head and chest.")]
        [SerializeField, Range(0.3f, 1f)] float heroFrameHeight = 0.55f;

        [Header("Touch: drag a page to turn it, buttons on the pages")]
        [Tooltip("Press on a page and drag sideways: the page follows your finger (or the mouse). Let go past the middle, or flick, and it turns; otherwise it falls back.")]
        [SerializeField] bool dragToTurn = true;
        [Tooltip("How far (as a fraction of the screen height) the finger must move before a press becomes a drag. Below this a press on a button on the page is a tap.")]
        [SerializeField, Range(0.005f, 0.06f)] float dragStartFraction = 0.018f;
        [Tooltip("Tick: the page tip follows the finger along its arc (feels like a real page). Untick: the page turns in proportion to how far across the book the finger is.")]
        [SerializeField] bool dragFollowsArc = true;
        [Tooltip("Speed of the page after you let go (1 = the normal turn speed).")]
        [SerializeField, Range(0.5f, 4f)] float dragSettleSpeed = 1.6f;
        [Tooltip("A flick faster than this (screen widths per second) turns the page even if you let go before the middle.")]
        [SerializeField, Range(0.3f, 4f)] float flickScreenWidthsPerSecond = 1.1f;
        [Tooltip("CALIBRATION (this and the four below). Where the page area is inside the measured open book. If a tap on a button on the page lands beside it, change these (turn on Debug Logs: every press prints which page spot it hit). Tick: the page is as wide as it is tall times the page shape (0.805), measured from the spine. Untick: it ends 'Page Inset Outer' short of the book's outer edge.")]
        [SerializeField] bool autoPageWidth = true;
        [SerializeField, Range(0f, 0.2f)] float pageInsetOuter = 0.035f;
        [SerializeField, Range(-0.05f, 0.2f)] float pageInsetSpine = 0.0f;
        [SerializeField, Range(0f, 0.3f)] float pageInsetTop = 0.045f;
        [SerializeField, Range(0f, 0.3f)] float pageInsetBottom = 0.045f;
        [Tooltip("Height of the page surface in the book's thickness: 0 = bottom of the book, 1 = top.")]
        [SerializeField, Range(0f, 1f)] float pagePlaneLevel = 0.75f;

        [Header("Weapon pictures")]
        [Tooltip("A material with an Unlit shader (URP/Unlit). The weapon pictures are drawn flat with it. Made by the setup tool; keeping it here also makes sure the shader is in the build.")]
        [SerializeField] Material weaponFlatMaterial;
        [Tooltip("Size of the weapon picture in pixels. 512 is plenty.")]
        [SerializeField] int weaponPictureSize = 512;
        [Tooltip("The page picture for the weapon (left) page can be smaller than the text pages to save memory.")]
        [SerializeField] int weaponPageTextureSize = 512;
        [Tooltip("How far the weapon leans on the page (degrees). 0 = standing straight up.")]
        [SerializeField, Range(0f, 60f)] float weaponTilt = 20f;
        [Tooltip("Shield models are built with the inside facing the camera; this turns them around so the OUTSIDE shows. Untick if a shield shows the wrong side.")]
        [SerializeField] bool showShieldOutside = true;
        [Tooltip("Weapons whose picture comes out upside down. Type the weapon's name exactly as in its Weapon Definition.")]
        [SerializeField] List<string> upsideDownWeapons = new List<string>();

        [Header("Size and facing (tune these)")]
        [Tooltip("Length of the longest side of the CLOSED book on the table, in metres. The open book is about 1.5x wider.")]
        [SerializeField] float bookSizeMeters = 0.60f;
        [Tooltip("Turns the book around the vertical axis. Change this if the book opens facing away from you (try 180).")]
        [SerializeField] float facingYaw = 0f;
        [Tooltip("Tilts the top of the book toward you (degrees) so the pages are easier to read. 0 = flat on the table.")]
        [SerializeField] float tiltTowardViewer = 12f;
        [Tooltip("Position on the table (x sideways, y height, z toward/away from you). Stage space: +Z points away from you.")]
        [SerializeField] Vector3 bookOffset = new Vector3(0f, 0.01f, -0.02f);
        [Tooltip("Ignore the measuring above and use this scale as it is.")]
        [SerializeField] bool useManualScale = false;
        [SerializeField] float manualScale = 0.3f;

        [Header("Page pictures")]
        [Tooltip("EndlessBook page pictures are SQUARE. Bigger = sharper but more memory (768 = about 3 MB per page).")]
        [SerializeField] int pageTextureSize = 768;
        [Tooltip("EndlessBook only shows the left 80.5% of its square page picture (its page template is 824 of 1024 pixels wide). Your page prefab is drawn into that part. Leave this alone unless you change the book model.")]
        [SerializeField, Range(0.5f, 1f)] float pageContentWidth = 0.805f;
        [SerializeField] Color pageBackground = new Color(0.93f, 0.87f, 0.72f, 1f);
        [Tooltip("Pages are lit by the scene. Self-lit pages stay readable in any room light.")]
        [SerializeField] bool selfLit = true;
        [SerializeField] float emissionStrength = 0.7f;
        [Tooltip("If the page pictures appear upside down or mirrored on the book, tick these.")]
        [SerializeField] bool flipPagesVertically = false;
        [SerializeField] bool flipPagesHorizontally = false;
        [Tooltip("Frames to wait after filling a page before drawing it (lets the text settle). 1 is safe.")]
        [SerializeField] int settleFrames = 1;

        [Header("Timing")]
        [SerializeField] float openSeconds = 1.2f;
        [SerializeField] float closeSeconds = 1.0f;
        [SerializeField] float turnSeconds = 0.6f;

        [Header("Sounds (assigned by Create Book Prefabs; swap them freely)")]
        [Tooltip("Plays the book sounds. Added automatically if missing. Set Spatial Blend to 1 for sound that comes from the book.")]
        [SerializeField] AudioSource audioSource;
        [SerializeField] AudioClip openSound;
        [SerializeField] AudioClip closeSound;
        [Tooltip("Played once for every page turn.")]
        [SerializeField] AudioClip pageTurnSound;
        [SerializeField, Range(0f, 1f)] float soundVolume = 1f;
        [Tooltip("The page turn clip is much quieter than the open/close clips. 1 is the loudest it can go here.")]
        [SerializeField, Range(0f, 1f)] float pageTurnVolume = 1f;
        [Tooltip("Played when the book turns MANY pages at once (a tab, a jump). Set by Tools > Kaiju > Book > Set Up Book Flip Sound ('PagesFlipping').")]
        [SerializeField] AudioClip pagesFlippingSound;
        [SerializeField, Range(0f, 1f)] float pagesFlippingVolume = 1f;
        [Tooltip("A jump of at least this many pages plays the flipping sound instead of the single page turn.")]
        [SerializeField] int manyPages = 4;
        [Tooltip("Where in the flipping clip to start (seconds). The clip has one sharp click at 1.0 s; set this to 1.1 to start after it.")]
        [SerializeField] float pagesFlippingStart = 0f;

        [Header("Sound timing (seconds)")]
        [Tooltip("Relative to the moment the opening book touches the table (the end of the open animation). The thud in the clip lands 0.06 s after it starts, so -0.06 puts the thud exactly on the landing. More negative = earlier, positive = later.")]
        [SerializeField] float openSoundOffset = -0.06f;
        [Tooltip("Relative to the moment the closing book touches the table (the end of the close animation). Same idea as above.")]
        [SerializeField] float closeSoundOffset = -0.06f;
        [Tooltip("Delay after a page starts turning. The swoosh in the clip builds up for about half a second, so 0 lands it late in the turn.")]
        [SerializeField] float pageTurnSoundDelay = 0f;

        [Header("Sound sets (filled by Tools > Kaiju > Book > Set Up Book Sounds; add more clips freely)")]
        [Tooltip("A random one plays when the book opens. Empty = Open Sound above.")]
        [SerializeField] BookSoundSet openSounds = new BookSoundSet();
        [Tooltip("A random one plays when the book closes. Empty = Close Sound above.")]
        [SerializeField] BookSoundSet closeSounds = new BookSoundSet();
        [Tooltip("A random one plays for every sheet that turns (buttons, drags, bookmarks). Empty = Page Turn Sound above.")]
        [SerializeField] BookSoundSet pageTurnSounds = new BookSoundSet();

        [Header("Sound variation (picked fresh for every sound, never added up)")]
        [Tooltip("Random pitch between these two. 1 = unchanged.")]
        [SerializeField] Vector2 soundPitchRange = new Vector2(0.95f, 1.05f);
        [Tooltip("Random share of the set's volume between these two. 1 = the full volume.")]
        [SerializeField] Vector2 soundVolumeRange = new Vector2(0.9f, 1f);

        [Header("Sound from the book")]
        [Tooltip("1 = the sound comes from the book on the table (from its side as you move round it). 0 = plain 2D screen sound.")]
        [SerializeField, Range(0f, 1f)] float bookSpatialBlend = 1f;
        [Tooltip("Metres. Closer than this the book is heard at full volume (reading distance is well inside it).")]
        [SerializeField] float soundFullVolumeDistance = 1.5f;
        [Tooltip("Metres. Past this the book gets no quieter.")]
        [SerializeField] float soundMaxDistance = 15f;
        [Tooltip("At most this many page turn sounds at once. More are skipped (fast flicking, bookmark jumps).")]
        [SerializeField, Range(1, 4)] int pageTurnVoices = 2;
        [Tooltip("Seconds. A page turn sound closer than this to the last one is skipped.")]
        [SerializeField] float pageTurnMinGap = 0.1f;

        [Header("Side tabs (bookmarks)")]
        [Tooltip("Bookmarks on the edge of the open book, one under the other: Hero, Index, Arena Rules, Stats, Armoury, Codex, Roster, Memento Mori. Each belongs to the first page of its section: on the left edge once you have turned to or past that page, on the right edge before. They turn over with the page. Tap one to go there. Untick to use the buttons under the book instead.")]
        [SerializeField] bool worldTabs = true;
        [Tooltip("Tab colours, in this order: Index, Arena Rules, Stats, Armoury, Codex, Memento Mori (each stays with its name). The Hero tab has its own colour above. Fewer than six colours: the defaults are used.")]
        [SerializeField] Color[] tabColors = DefaultTabColors();

        const int SectionCount = 8;
        static Color[] DefaultTabColors()
        {
            return new[]
            {
                new Color(0.55f, 0.16f, 0.16f, 1f), new Color(0.78f, 0.52f, 0.12f, 1f), new Color(0.16f, 0.36f, 0.62f, 1f),
                new Color(0.20f, 0.50f, 0.26f, 1f), new Color(0.10f, 0.45f, 0.48f, 1f), new Color(0.36f, 0.14f, 0.46f, 1f)
            };
        }
        [Tooltip("How far a tab sticks out, as a fraction of the open book's width.")]
        [SerializeField] float tabLength = 0.16f;
        [Tooltip("Height of a tab along the book's edge, as a fraction of the page height.")]
        [SerializeField] float tabHeight = 0.075f;
        [Tooltip("Gap between tabs, as a fraction of the page height.")]
        [SerializeField] float tabGap = 0.02f;
        [Tooltip("Gap above the first tab, as a fraction of the page height.")]
        [SerializeField] float tabTopMargin = 0.06f;
        [Tooltip("Where on the book's thickness the tabs sit: 0 = bottom of the book, 1 = top.")]
        [SerializeField, Range(0f, 1f)] float tabLevel = 0.5f;
        [Tooltip("Tabs start at the top edge of the page and go down. Untick if they start at the bottom.")]
        [SerializeField] bool tabsStartAtTop = true;
        [Tooltip("How far the tab of the section you are in slides out (fraction of tab length).")]
        [SerializeField] float tabActiveSlide = 0.2f;

        [Header("Debug")]
        [SerializeField] bool debugLogs = false;

        public event Action Opened;
        public event Action PageChanged;
        public event Action Failed;

        public bool IsOpen { get; private set; }
        public bool IsBusy { get { return _closing || _jumping || (book != null && (book.IsTurningPages || book.IsDraggingPage || book.CurrentState != BookComponent.StateEnum.OpenMiddle)); } }
        public bool CanTurnBack { get { return IsOpen && !IsBusy && !book.IsFirstPageGroup; } }
        public bool CanTurnForward { get { return IsOpen && !IsBusy && !book.IsLastPageGroup; } }

        readonly List<Texture2D> _textures = new List<Texture2D>();
        readonly List<Material> _materials = new List<Material>();
        Camera _cam;
        RenderTexture _rt;
        RectTransform _sheet;       // the square canvas the page prefabs are drawn onto
        bool _closing;
        int _pageCount;

        // ------------------------------------------------------------------ public API
        public string PageLabel
        {
            get
            {
                if (!IsOpen || book == null) return "";
                return "Pages " + book.CurrentLeftPageNumber + " - " + book.CurrentRightPageNumber + "   of   " + _pageCount;
            }
        }

        /// <summary>Draws the pages and opens the book. fallen is oldest first (as saved); the book shows the newest first.</summary>
        public void Open(FighterData current, List<FallenFighter> fallen)
        {
            _previewQuality = WeaponQuality.Normal;      // the Armoury starts on Normal each time the book is opened
            openSounds.Preload(); closeSounds.Preload(); pageTurnSounds.Preload();
            StartCoroutine(OpenRoutine(current, fallen));
        }

        public void TurnForward()
        {
            if (!CanTurnForward) return;
            _sheetSoundBudget = -1;   // the page turn sound is played by OnSheetTurn, when the sheet really starts to move
            _turnDur = turnSeconds;
            book.TurnForward(turnSeconds, onCompleted: (a, b, c) => Raise(PageChanged), onPageTurnStart: OnSheetTurn);
            Raise(PageChanged);
        }

        public void TurnBackward()
        {
            if (!CanTurnBack) return;
            _sheetSoundBudget = -1;
            _turnDur = turnSeconds;
            book.TurnBackward(turnSeconds, onCompleted: (a, b, c) => Raise(PageChanged), onPageTurnStart: OnSheetTurn);
            Raise(PageChanged);
        }

        // the same order as the pages of the book (and so the bookmarks, top to bottom)
        public enum Section { Hero, Index, HowToPlay, Stats, Armoury, Codex, Roster, Graveyard }

        readonly int[] _sectionPage = new int[SectionCount];

        /// <summary>Turns to the first page of a section (the tabs under the book).</summary>
        public void JumpTo(Section section)
        {
            if (!IsOpen || IsBusy) return;
            int page = _sectionPage[(int)section];
            if (page < 1) return;

            // Codex pages are drawn on demand: have the pages we land on ready before the book starts turning.
            if (IsCodexPage(page) && !(_codexTex.ContainsKey(page) && _codexTex.ContainsKey(page + 1)))
            {
                StartCoroutine(JumpAfterCodexRoutine(section, page));
                return;
            }

            int away = Mathf.Abs(page - book.CurrentLeftPageNumber);
            if (away < 2) { book.SetPageNumber(page); Raise(PageChanged); return; }   // already looking at it

            float seconds = Mathf.Clamp(away * 0.05f, 0.6f, 1.6f);
            // every sheet that turns plays a page turn (OnSheetTurn, limited so they do not pile up). Many pages at once: the 'flipping'
            // sound as well, with only the first sheet's page turn on top of it.
            bool riffle = pagesFlippingSound != null && away >= manyPages;
            _sheetSoundBudget = riffle ? 1 : -1;
            if (riffle) PlayFlipping(seconds);
            int sheets = Mathf.Max(1, away / 2);
            _turnDur = seconds / (((sheets - 1f) / Mathf.Max(1, book.MaxPagesTurningCount)) + 1f);   // how long ONE sheet takes (same formula as the book)
            book.TurnToPage(page, BookComponent.PageTurnTimeTypeEnum.TotalTurnTime, seconds, onCompleted: (a, b, c) => Raise(PageChanged), onPageTurnStart: OnSheetTurn);
            Raise(PageChanged);
        }

        /// <summary>Closes the book, then calls done (also if the animation never reports back).</summary>
        public void Close(Action done)
        {
            if (_closing) return;
            _closing = true;
            StartCoroutine(CloseRoutine(done));
        }

        // ------------------------------------------------------------------ opening
        IEnumerator OpenRoutine(FighterData current, List<FallenFighter> fallen)
        {
            if (book == null)
            {
                Debug.LogError("[Book] BookStage has no EndlessBook assigned. Run Tools > Kaiju > Game > Create Book Prefabs.", this);
                Raise(Failed);
                yield break;
            }

            ApplyPlacement();
            yield return null;          // let the book's standins load before measuring
            FitSize();

            // 1. what goes on each page
            var specs = BuildSpecs(current, fallen);
            _specs = specs;
            _pageCount = specs.Count;
            MeasureWeapons();
            if (debugLogs) Debug.Log("[Book] " + _pageCount + " pages (" + (fallen != null ? fallen.Count : 0) + " fallen)");

            // 2. draw them
            MakeCamera();
            for (int i = 0; i < specs.Count; i++)
            {
                if (IsLazyKind(specs[i].kind))
                {
                    _materials.Add(CodexPlaceholder());   // Codex and Armoury pages: drawn later, when the book gets near
                    continue;
                }
                yield return DrawPage(specs[i], i + 1);
                if (_materials.Count != i + 1)
                {
                    Debug.LogError("[Book] Could not draw page " + (i + 1) + ".", this);
                    Raise(Failed);
                    yield break;
                }
            }
            DisposeCamera();

            // 3. hand them to the book (the book prefab starts with 2 pages)
            for (int i = 0; i < _materials.Count; i++)
            {
                var data = new PageData { material = _materials[i] };
                if (i + 1 <= book.LastPageNumber) book.SetPageData(i + 1, data);
                else book.AddPageData(_materials[i]);
            }
            book.SetPageNumber(1);

            // 4. open
            bool done = false;
            PlaySfx(BookSfx.Open, openSeconds + openSoundOffset);   // the thud lands when the book touches the table
            book.SetState(BookComponent.StateEnum.OpenMiddle, openSeconds, (a, b, c) => done = true);
            float timeout = Time.unscaledTime + openSeconds + 2f;
            while (!done && Time.unscaledTime < timeout) yield return null;

            IsOpen = true;
            _haveBounds = MeasureOpenBounds(out _openBounds);
            BuildTabs();
            if (debugLogs) Debug.Log("[Book] Open. state=" + book.CurrentState + " page=" + book.CurrentPageNumber);
            Raise(Opened);
            Raise(PageChanged);
        }

        enum Kind { Fighter, Grave, Empty, Blank, Index, Text, WeaponPicture, WeaponInfo, GraveLeft, GraveRight, CodexLeft, CodexRight, HeroLeft, HeroRight, TalentLeft, TalentRight, RosterLeft, RosterRight }

        struct Spec
        {
            public Kind kind;
            public FighterData fighter;
            public FallenFighter fallen;
            public bool chronicle;          // the Chronicle of Deaths spread of a hero who fell more than once
            public BookTextPage text;
            public WeaponDefinition weapon;
            public ArchetypeDefinition archetype;
            public RosterHeroModel roster;  // a Roster spread (null on a Roster spread = nobody is alive)
        }

        // The Hero pages come first and are the ONLY thing in their section (pages 1-2 now; the talent pages join them later). Then your fighter (left) with the
        // Index (right), Arena Rules, the Stats text pages (what each stat means), Armoury, Codex, and Memento Mori (the graveyard, last, because it only grows).
        // Every section starts on a left page, so each one opens as a fresh spread.
        List<Spec> BuildSpecs(FighterData current, List<FallenFighter> fallen)
        {
            var list = new List<Spec>();

            _heroFirst = 0;
            _sectionPage[(int)Section.Hero] = 0;
            if (current != null && _heroModel != null)
            {
                _heroFirst = 1;
                _sectionPage[(int)Section.Hero] = 1;
                list.Add(new Spec { kind = Kind.HeroLeft, fighter = current });
                list.Add(new Spec { kind = Kind.HeroRight, fighter = current });
            }
            _talentFirst = 0;
            if (_heroFirst > 0 && _talentModel != null && _talentModel.nodes.Count > 0)
            {
                _talentFirst = list.Count + 1;
                list.Add(new Spec { kind = Kind.TalentLeft });
                list.Add(new Spec { kind = Kind.TalentRight });
            }
            Pad(list);

            _sectionPage[(int)Section.Index] = list.Count + 1;
            list.Add(current != null ? new Spec { kind = Kind.Fighter, fighter = current } : new Spec { kind = Kind.Blank });
            list.Add(new Spec { kind = Kind.Index });

            _sectionPage[(int)Section.HowToPlay] = list.Count + 1;
            if (howToPlayTexts != null)
                foreach (var p in howToPlayTexts)
                    if (p != null) list.Add(new Spec { kind = Kind.Text, text = p });
            if (list.Count + 1 == _sectionPage[(int)Section.HowToPlay]) list.Add(new Spec { kind = Kind.Blank });
            Pad(list);

            _sectionPage[(int)Section.Stats] = list.Count + 1;
            if (statsTexts != null)
                foreach (var p in statsTexts)
                    if (p != null) list.Add(new Spec { kind = Kind.Text, text = p });
            if (list.Count + 1 == _sectionPage[(int)Section.Stats]) list.Add(new Spec { kind = Kind.Blank });
            Pad(list);

            _sectionPage[(int)Section.Armoury] = list.Count + 1;
            int weaponCount = 0;
            foreach (var w in weapons)
            {
                if (w == null) continue;
                list.Add(new Spec { kind = Kind.WeaponPicture, weapon = w });
                list.Add(new Spec { kind = Kind.WeaponInfo, weapon = w });
                weaponCount++;
            }
            if (weaponCount == 0) list.Add(new Spec { kind = Kind.Blank });
            Pad(list);

            // Codex: two pages for every archetype. They are NOT drawn when the book opens (see the Codex pages part below).
            _sectionPage[(int)Section.Codex] = list.Count + 1;
            int codexEntries = 0;
            if (codexLibrary != null && codexLibrary.entries != null)
                foreach (var a in codexLibrary.entries)
                {
                    if (a == null) continue;
                    // Purchasable archetypes are not part of the base game's Codex: no '???' page for them until they are bought.
                    if (!CharacterAvailability.ShowInCodex(codexCatalog != null ? codexCatalog.expansion : null, a)) continue;
                    list.Add(new Spec { kind = Kind.CodexLeft, archetype = a });
                    list.Add(new Spec { kind = Kind.CodexRight, archetype = a });
                    codexEntries++;
                }
            if (codexEntries == 0) list.Add(new Spec { kind = Kind.Blank });
            Pad(list);
            // The Armoury and the Codex lie next to each other and are both drawn on demand (an Armoury page for every single weapon is a lot of pictures).
            _codexFirst = weaponCount > 0 ? _sectionPage[(int)Section.Armoury] : (codexEntries > 0 ? _sectionPage[(int)Section.Codex] : 0);
            _codexLast = (weaponCount > 0 || codexEntries > 0) ? list.Count : 0;

            // the Roster: one spread for every living hero (the active one first), with its own bookmark
            _sectionPage[(int)Section.Roster] = 0;
            if (_roster != null)
            {
                _sectionPage[(int)Section.Roster] = list.Count + 1;
                foreach (var r in _roster)
                {
                    if (r == null || r.hero == null) continue;
                    list.Add(new Spec { kind = Kind.RosterLeft, roster = r });
                    list.Add(new Spec { kind = Kind.RosterRight, roster = r });
                }
                if (list.Count + 1 == _sectionPage[(int)Section.Roster])
                {
                    list.Add(new Spec { kind = Kind.RosterLeft });     // nobody alive: the spread says so
                    list.Add(new Spec { kind = Kind.RosterRight });
                }
            }

            _sectionPage[(int)Section.Graveyard] = list.Count + 1;
            int shown = 0;
            if (fallen != null)
            {
                // EVERY fallen hero, newest first: the memorial on the left, the legacy on the right. A hero who fell more than once gets two more: the chronicle of his deaths.
                // These pages are drawn on demand like the Codex (see below), so a long graveyard costs no more memory than a short one.
                // Graves1: the arena's fallen here; those who fell in the Expansion Arena get their own part after them (see below)
                for (int i = fallen.Count - 1; i >= 0; i--)
                {
                    if (fallen[i] == null || FellInExpansion(fallen[i])) continue;
                    AddGrave(list, fallen[i]);
                    shown++;
                }
            }
            if (shown == 0) list.Add(new Spec { kind = Kind.Empty });
            Pad(list);

            // Graves1: "The Expansion Fallen", newest first, behind a title page of its own. Only once the Expansion Arena is open to the player.
            int expShown = 0;
            if (fallen != null) foreach (var g in fallen) if (g != null && FellInExpansion(g)) expShown++;
            if (ExpansionFallenVisible || expShown > 0)
            {
                list.Add(new Spec { kind = Kind.Text, text = new BookTextPage(expansionFallenTitle,
                    new BookTextEntry("", expShown > 0 ? expansionFallenIntro : expansionFallenEmpty)) });
                list.Add(new Spec { kind = Kind.Blank });
                for (int i = fallen != null ? fallen.Count - 1 : -1; i >= 0; i--)
                    if (fallen[i] != null && FellInExpansion(fallen[i])) AddGrave(list, fallen[i]);
                Pad(list);
            }
            // the Roster and memorial pages join the pages drawn on demand (they lie right after the Codex)
            int tailFirst = _sectionPage[(int)Section.Roster] > 0 ? _sectionPage[(int)Section.Roster] : _sectionPage[(int)Section.Graveyard];
            if (list.Count >= tailFirst)
            {
                if (_codexLast <= 0) _codexFirst = tailFirst;
                _codexLast = list.Count;
            }
            return list;
        }

        // A memorial spread (left: the memorial, right: the legacy), plus the Chronicle of Deaths spread for a hero who fell more than once.
        static void AddGrave(List<Spec> list, FallenFighter g)
        {
            list.Add(new Spec { kind = Kind.GraveLeft, fallen = g });
            list.Add(new Spec { kind = Kind.GraveRight, fallen = g });
            if (g.TimesFallen > 1)
            {
                list.Add(new Spec { kind = Kind.GraveLeft, fallen = g, chronicle = true });
                list.Add(new Spec { kind = Kind.GraveRight, fallen = g, chronicle = true });
            }
        }

        /// <summary>Graves1: the hero's latest death was in the Expansion Arena (the same rule as GameController.GraveBelongsToExpansion).</summary>
        public static bool FellInExpansion(FallenFighter g)
        {
            if (g == null) return false;
            var latest = g.Latest;
            return latest != null ? latest.mode == FightMode.Expansion : g.mode == FightMode.Expansion;
        }

        static void Pad(List<Spec> list)
        {
            if (list.Count % 2 == 1) list.Add(new Spec { kind = Kind.Blank });   // the book needs pairs of pages
        }

        // The biggest damage / reach / speed in the Armoury: the bars on the weapon pages are shown against these.
        float _maxDamage = 1f, _maxReach = 1f, _maxSpeed = 1f;

        void MeasureWeapons()
        {
            _maxDamage = _maxReach = _maxSpeed = 1f;
            foreach (var w in weapons)
            {
                if (w == null) continue;
                float d, r, s;
                WeaponInfoPageView.Measure(w, out d, out r, out s);
                _maxDamage = Mathf.Max(_maxDamage, d);
                _maxReach = Mathf.Max(_maxReach, r);
                _maxSpeed = Mathf.Max(_maxSpeed, s);
            }
        }

        bool IsUpsideDown(WeaponDefinition w)
        {
            return w != null && upsideDownWeapons != null && upsideDownWeapons.Contains(w.displayName);
        }

        // ------------------------------------------------------------------ drawing a page to a texture
        void MakeCamera()
        {
            var go = new GameObject("PageCamera");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, -200f, 0f);   // far below the table, sees nothing but the page
            _cam = go.AddComponent<Camera>();
            _cam.orthographic = true;
            _cam.orthographicSize = 1f;
            _cam.nearClipPlane = 0.1f;
            _cam.farClipPlane = 5f;
            _cam.clearFlags = CameraClearFlags.SolidColor;
            _cam.backgroundColor = pageBackground;
            _cam.allowHDR = false;
            _cam.allowMSAA = false;
            _cam.enabled = false;           // we call Render() ourselves

            EnsureRenderTexture(pageTextureSize);

            // A square canvas filled with the page colour. Each page prefab is placed in its left pageContentWidth part.
            var sheetGo = new GameObject("PageSheet", typeof(RectTransform));
            sheetGo.transform.SetParent(transform, false);
            var canvas = sheetGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = _cam;
            canvas.planeDistance = 1f;
            var scaler = sheetGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1024f, 1024f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            var bgGo = new GameObject("Background", typeof(RectTransform));
            bgGo.transform.SetParent(sheetGo.transform, false);
            var bg = bgGo.AddComponent<Image>();
            bg.color = pageBackground;
            bg.raycastTarget = false;
            var bgRt = bg.rectTransform;
            bgRt.anchorMin = Vector2.zero;
            bgRt.anchorMax = Vector2.one;
            bgRt.offsetMin = Vector2.zero;
            bgRt.offsetMax = Vector2.zero;

            _sheet = (RectTransform)sheetGo.transform;
        }

        // One render texture at a time; a new one is made when a page needs a different size.
        void EnsureRenderTexture(int size)
        {
            if (_rt != null && _rt.width == size) return;
            if (_rt != null) { _rt.Release(); Destroy(_rt); }
            _rt = new RenderTexture(size, size, 16, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            _rt.useMipMap = false;
            _rt.Create();
        }

        void DisposeCamera()
        {
            if (_cam != null) Destroy(_cam.gameObject);
            if (_sheet != null) Destroy(_sheet.gameObject);
            _sheet = null;
            if (_rt != null) { _rt.Release(); Destroy(_rt); }
            _cam = null;
            _rt = null;
        }

        IEnumerator DrawPage(Spec spec, int pageNumber)
        {
            GameObject prefab = null;
            switch (spec.kind)
            {
                case Kind.Fighter: prefab = fighterPagePrefab != null ? fighterPagePrefab.gameObject : blankPagePrefab; break;
                case Kind.Grave:
                case Kind.Empty:   prefab = gravePagePrefab != null ? gravePagePrefab.gameObject : blankPagePrefab; break;
                case Kind.Index:         prefab = indexPagePrefab != null ? indexPagePrefab.gameObject : blankPagePrefab; break;
                case Kind.Text:          prefab = textPagePrefab != null ? textPagePrefab.gameObject : blankPagePrefab; break;
                case Kind.WeaponPicture: prefab = weaponPicturePagePrefab != null ? weaponPicturePagePrefab.gameObject : blankPagePrefab; break;
                case Kind.WeaponInfo:    prefab = weaponInfoPagePrefab != null ? weaponInfoPagePrefab.gameObject : blankPagePrefab; break;
                default:           prefab = blankPagePrefab; break;
            }

            // The weapon (left) pages can be a smaller picture than the text pages.
            int size = pageTextureSize;
            if (spec.kind == Kind.WeaponPicture && weaponPageTextureSize > 0) size = Mathf.Min(pageTextureSize, weaponPageTextureSize);
            EnsureRenderTexture(size);
            Texture2D weaponPicture = null;

            GameObject go = null;
            bool graveSpread = (spec.kind == Kind.GraveLeft || spec.kind == Kind.GraveRight) && spec.fallen != null;
            bool heroSpread = (spec.kind == Kind.HeroLeft || spec.kind == Kind.HeroRight) && _heroModel != null;
            if (heroSpread && _heroPortrait == null) _heroPortrait = TakeHeroPortrait(spec.fighter);
            bool talentSpread = (spec.kind == Kind.TalentLeft || spec.kind == Kind.TalentRight) && _talentModel != null;
            bool rosterSpread = spec.kind == Kind.RosterLeft || spec.kind == Kind.RosterRight;
            if (prefab != null || graveSpread || heroSpread || talentSpread || rosterSpread)
            {
                // the grave pages and the Hero pages are built in code (no prefab); everything else is a prefab
                if (heroSpread) go = HeroSpreadView.Create(_sheet, spec.kind == Kind.HeroRight, _heroModel, _heroPortrait, pageContentWidth);
                else if (talentSpread) go = TalentSpreadView.Create(_sheet, spec.kind == Kind.TalentRight, _talentModel);
                else if (rosterSpread) go = GraveSpreadView.CreateRoster(_sheet, spec.kind == Kind.RosterRight, spec.roster);
                else go = graveSpread ? GraveSpreadView.Create(_sheet, spec.kind == Kind.GraveRight, spec.fallen, spec.chronicle, _resurrectScrolls) : Instantiate(prefab, _sheet);
                go.name = "PageDraw_" + pageNumber;

                // The page prefab has its own Canvas + scaler so you can edit it on its own; here it is just a panel
                // inside our sheet, so drop those two and put it in the part of the square that the book shows.
                var oldRaycaster = go.GetComponent<GraphicRaycaster>();
                if (oldRaycaster != null) DestroyImmediate(oldRaycaster);
                var oldScaler = go.GetComponent<CanvasScaler>();
                if (oldScaler != null) DestroyImmediate(oldScaler);
                var oldCanvas = go.GetComponent<Canvas>();
                if (oldCanvas != null) DestroyImmediate(oldCanvas);
                var pageRt = go.GetComponent<RectTransform>();
                if (pageRt == null) pageRt = go.AddComponent<RectTransform>();
                pageRt.anchorMin = Vector2.zero;
                pageRt.anchorMax = new Vector2(pageContentWidth, 1f);
                pageRt.offsetMin = Vector2.zero;
                pageRt.offsetMax = Vector2.zero;
                pageRt.localScale = Vector3.one;

                var fp = go.GetComponent<FighterPageView>();
                if (fp != null && spec.fighter != null) fp.Fill(spec.fighter);
                var gp = go.GetComponent<GravePageView>();
                if (gp != null)
                {
                    if (spec.kind == Kind.Grave && spec.fallen != null) gp.Fill(spec.fallen);
                    else gp.FillEmpty();
                }

                var ip = go.GetComponent<IndexPageView>();
                if (ip != null)
                {
                    var names = new List<string> { heroName, howToName, statsName, armouryName, codexName, graveyardTitle };
                    var pages = new List<int> { _sectionPage[(int)Section.Hero], _sectionPage[(int)Section.HowToPlay], _sectionPage[(int)Section.Stats], _sectionPage[(int)Section.Armoury], _sectionPage[(int)Section.Codex], _sectionPage[(int)Section.Graveyard] };
                    ip.Fill(names, pages);
                }
                var tp = go.GetComponent<TextPageView>();
                if (tp != null && spec.text != null) tp.Fill(spec.text);
                var wp = go.GetComponent<WeaponPicturePageView>();
                if (wp != null)
                {
                    string problem;
                    weaponPicture = WeaponSnapshot.Take(transform, spec.weapon, weaponFlatMaterial, Mathf.Max(64, weaponPictureSize), weaponTilt, IsUpsideDown(spec.weapon), showShieldOutside, out problem);
                    if (weaponPicture == null && spec.weapon != null)
                        Debug.LogWarning("[Book] No picture for '" + spec.weapon.displayName + "': " + problem, this);
                    wp.Fill(spec.weapon, weaponPicture);
                }
                var wi = go.GetComponent<WeaponInfoPageView>();
                if (wi != null && spec.weapon != null) wi.Fill(spec.weapon, _maxDamage, _maxReach, _maxSpeed, _previewQuality, combatTuning);

                foreach (var t in go.GetComponentsInChildren<TMP_Text>(true)) t.ForceMeshUpdate();
                for (int i = 0; i < Mathf.Max(1, settleFrames); i++) yield return null;
                foreach (var t in go.GetComponentsInChildren<TMP_Text>(true)) t.ForceMeshUpdate();
                Canvas.ForceUpdateCanvases();
            }

            _cam.targetTexture = _rt;
            _cam.Render();

            // Copy into a normal texture so the page survives the phone losing its graphics memory (app switch).
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            var prev = RenderTexture.active;
            RenderTexture.active = _rt;
            tex.ReadPixels(new Rect(0, 0, size, size), 0, 0);
            tex.Apply(true, true);          // build mipmaps, free the CPU copy
            RenderTexture.active = prev;
            _cam.targetTexture = null;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            tex.anisoLevel = 4;
            _textures.Add(tex);

            if (go != null) Destroy(go);
            if (weaponPicture != null) Destroy(weaponPicture);   // it is baked into the page now

            _materials.Add(MakePageMaterial(tex, pageNumber));
        }

        Material MakePageMaterial(Texture2D tex, int pageNumber)
        {
            Material m;
            if (pageMaterialTemplate != null) m = new Material(pageMaterialTemplate);
            else
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit");
                m = new Material(shader != null ? shader : Shader.Find("Standard"));
            }
            m.name = "BookPage_" + pageNumber;

            Vector2 scale = new Vector2(flipPagesHorizontally ? -1f : 1f, flipPagesVertically ? -1f : 1f);
            Vector2 offset = new Vector2(flipPagesHorizontally ? 1f : 0f, flipPagesVertically ? 1f : 0f);

            if (m.HasProperty("_BaseMap"))
            {
                m.SetTexture("_BaseMap", tex);
                m.SetTextureScale("_BaseMap", scale);
                m.SetTextureOffset("_BaseMap", offset);
            }
            if (m.HasProperty("_MainTex"))
            {
                m.SetTexture("_MainTex", tex);
                m.SetTextureScale("_MainTex", scale);
                m.SetTextureOffset("_MainTex", offset);
            }
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
            if (m.HasProperty("_Color")) m.SetColor("_Color", Color.white);

            if (selfLit && m.HasProperty("_EmissionMap"))
            {
                m.EnableKeyword("_EMISSION");
                m.SetTexture("_EmissionMap", tex);
                m.SetColor("_EmissionColor", Color.white * emissionStrength);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            return m;
        }

        // ------------------------------------------------------------------ Hero pages (redrawn when the points you are trying out change)
        HeroPageModel _heroModel;
        Texture2D _heroPortrait;
        int _heroFirst;                       // page number (1-based) of the left Hero page; 0 = none
        bool _heroRedrawing;
        readonly List<int> _dirtySpreads = new List<int>();   // first page numbers of spreads (Hero, Talent) that must be drawn again

        // ------------------------------------------------------------------ Talent pages (pages 3-4: skills, drawn again when you pick or buy one)
        TalentPageModel _talentModel;
        int _talentFirst;                     // page number (1-based) of the left Talent page; 0 = none

        /// <summary>What the Talent pages show (null = no Talent pages). Call before Open.</summary>
        public void SetTalents(TalentPageModel model) { _talentModel = model; }

        public bool OnTalentSpread
        {
            get { return IsOpen && !_closing && _talentFirst > 0 && book != null && book.CurrentLeftPageNumber == _talentFirst; }
        }

        /// <summary>The Talent pages must be drawn again with this model (a skill was picked or bought).</summary>
        public void UpdateTalent(TalentPageModel model)
        {
            _talentModel = model;
            if (!IsOpen || _talentFirst <= 0 || _specs == null) return;
            MarkDirty(_talentFirst);
        }

        void MarkDirty(int firstPage)
        {
            if (!_dirtySpreads.Contains(firstPage)) _dirtySpreads.Add(firstPage);
            if (!_heroRedrawing) StartCoroutine(RedrawHero());
        }

        /// <summary>The buttons / rows on the Talent pages. TalentSelected(row), TalentBuy.</summary>
        public event Action<int> TalentSelected;
        public event Action TalentBuy;

        // ------------------------------------------------------------------ the Roster section, and the Resurrect button on each memorial
        int _resurrectScrolls = -1;           // -1 = no Resurrect buttons on the memorials
        List<RosterHeroModel> _roster;        // the living heroes, the active one first; null = no Roster section

        /// <summary>Call before Open. resurrectScrolls: Scrolls of Resurrection owned (-1 = draw no Resurrect buttons). roster: one spread per living hero (null = no Roster section).</summary>
        public void SetFallenOptions(int resurrectScrolls, List<RosterHeroModel> roster)
        {
            _resurrectScrolls = resurrectScrolls;
            _roster = roster;
        }

        /// <summary>The Resurrect button on a memorial was tapped (the grave on show).</summary>
        public event Action<FallenFighter> ResurrectPressed;
        /// <summary>"Make active" was tapped on a Roster page (index into SaveData.reserve).</summary>
        public event Action<int> ReservePressed;

        /// <summary>While true the book ignores touches (a confirmation window is open over it).</summary>
        public bool InputBlocked { get; set; }

        // The spec of the left page on show, or false.
        bool LeftSpecOnShow(out Spec spec)
        {
            spec = default(Spec);
            if (!IsOpen || _closing || book == null || _specs == null) return false;
            int i = book.CurrentLeftPageNumber - 1;
            if (i < 0 || i >= _specs.Count) return false;
            spec = _specs[i];
            return true;
        }

        /// <summary>What the Hero pages show. Call before Open, and again (UpdateHero) whenever it changes.</summary>
        public void SetHero(HeroPageModel model) { _heroModel = model; }

        /// <summary>The buttons drawn on the left Hero page. HeroAdjusted(stat 0-3, +1 or -1); the stats are Might, Ego, Education, Insight.</summary>
        public event Action<int, int> HeroAdjusted;
        public event Action HeroConfirmed;
        public event Action HeroReset;
        /// <summary>The "Look" button on the Hero page (a hero with another model, see FighterSkins).</summary>
        public event Action HeroSkinPressed;

        /// <summary>True while the open spread is the Hero spread (the + / - / Confirm buttons belong to it).</summary>
        public bool OnHeroSpread
        {
            get { return IsOpen && !_closing && _heroFirst > 0 && book != null && book.CurrentLeftPageNumber == _heroFirst; }
        }

        /// <summary>Draws the two Hero pages again with a new model (a point was added, taken back or confirmed).</summary>
        public void UpdateHero(HeroPageModel model)
        {
            _heroModel = model;
            if (!IsOpen || _heroFirst <= 0 || _specs == null) return;
            MarkDirty(_heroFirst);
        }

        IEnumerator RedrawHero()
        {
            _heroRedrawing = true;
            while (_codexRendering) yield return null;      // one page camera at a time
            while (_dirtySpreads.Count > 0 && IsOpen && !_closing && _specs != null)
            {
                int first = _dirtySpreads[0];
                _dirtySpreads.RemoveAt(0);
                bool talent = first == _talentFirst && _talentFirst > 0;
                if ((talent && _talentModel == null) || (!talent && _heroModel == null)) continue;
                MakeCamera();
                for (int k = 0; k < 2; k++)
                {
                    if (_closing) break;
                    yield return RedrawHeroPage(first + k, k == 1, talent);
                }
                DisposeCamera();
                if (!_closing && !IsBusy && book != null) book.SetPageNumber(book.CurrentLeftPageNumber);   // make sure the spread on show picks up the new pictures
            }
            _heroRedrawing = false;
        }

        IEnumerator RedrawHeroPage(int pageNumber, bool right, bool talent)
        {
            if (_cam == null || _sheet == null || pageNumber < 1 || pageNumber > _materials.Count) yield break;
            EnsureRenderTexture(pageTextureSize);

            var go = talent ? TalentSpreadView.Create(_sheet, right, _talentModel) : HeroSpreadView.Create(_sheet, right, _heroModel, _heroPortrait, pageContentWidth);
            go.name = "HeroDraw_" + pageNumber;
            var pageRt = (RectTransform)go.transform;
            pageRt.anchorMin = Vector2.zero;
            pageRt.anchorMax = new Vector2(pageContentWidth, 1f);
            pageRt.offsetMin = Vector2.zero;
            pageRt.offsetMax = Vector2.zero;
            pageRt.localScale = Vector3.one;

            foreach (var t in go.GetComponentsInChildren<TMP_Text>(true)) t.ForceMeshUpdate();
            for (int i = 0; i < Mathf.Max(1, settleFrames); i++) yield return null;
            foreach (var t in go.GetComponentsInChildren<TMP_Text>(true)) t.ForceMeshUpdate();
            Canvas.ForceUpdateCanvases();

            _cam.targetTexture = _rt;
            _cam.Render();

            int size = pageTextureSize;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            var prev = RenderTexture.active;
            RenderTexture.active = _rt;
            tex.ReadPixels(new Rect(0, 0, size, size), 0, 0);
            tex.Apply(true, true);
            RenderTexture.active = prev;
            _cam.targetTexture = null;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            tex.anisoLevel = 4;
            Destroy(go);
            _textures.Add(tex);

            // the page keeps its material: only the picture on it changes (and the book is told, in case it wants to look again)
            var mat = _materials[pageNumber - 1];
            Texture old = mat.HasProperty("_BaseMap") ? mat.GetTexture("_BaseMap") : mat.mainTexture;
            SetMaterialPicture(mat, tex);
            if (old != null && old != tex)
            {
                var oldTex = old as Texture2D;
                if (oldTex != null) _textures.Remove(oldTex);
                Destroy(old);
            }
            if (book != null && pageNumber <= book.LastPageNumber) book.SetPageData(pageNumber, new PageData { material = mat });
        }

        static void SetMaterialPicture(Material m, Texture2D tex)
        {
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", tex);
            if (m.HasProperty("_EmissionMap")) m.SetTexture("_EmissionMap", tex);
        }

        Texture2D TakeHeroPortrait(FighterData f)
        {
            if (f == null || codexCatalog == null) return null;
            var model = codexCatalog.Find(f.modelId);
            GameObject prefab = model != null ? (model.playerPrefab != null ? model.playerPrefab : model.enemyPrefab) : null;
            if (prefab == null) return null;
            string problem;
            int ph = Mathf.Max(64, codexPortraitSize);
            int pw = Mathf.Max(48, Mathf.RoundToInt(ph * HeroSpreadView.PortraitAspect));
            var tex = FighterBust.Take(transform, prefab, weaponFlatMaterial, pw, ph, heroFrameHeight, codexPose, codexPoseTime, out problem);
            if (tex == null) Debug.LogWarning("[Book] No portrait for the hero '" + f.displayName + "': " + problem, this);
            return tex;
        }

        public Combat.CombatTuning CombatTuningAsset { get { return combatTuning; } }

        // ------------------------------------------------------------------ Codex pages (drawn on demand)
        // Every other page is drawn when the book opens and kept. The Codex has two pages for every archetype, so those are drawn only
        // when the book gets near them: a window of pages around the open spread is kept ready, pages further away are thrown away,
        // and the rest show a plain page (the placeholder) for the moment they flip by.
        List<Spec> _specs;
        int _codexFirst, _codexLast;                       // page numbers (1-based) of the first and last Codex page; 0 = no Codex
        Material _codexPlaceholder;
        readonly Dictionary<int, Texture2D> _codexTex = new Dictionary<int, Texture2D>();
        readonly Dictionary<int, Material> _codexMat = new Dictionary<int, Material>();
        bool _codexRendering, _jumping;
        float _codexNextCheck;

        CodexProgress _codexProgress;

        /// <summary>What the player has discovered. Call before Open. Pages read it when they are drawn.</summary>
        public void SetCodex(CodexProgress progress)
        {
            _codexProgress = progress;
        }

        bool IsCodexPage(int page)
        {
            return _codexLast > 0 && page >= _codexFirst && page <= _codexLast;
        }

        Material CodexPlaceholder()
        {
            if (_codexPlaceholder != null) return _codexPlaceholder;
            var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
            var px = new Color[16];
            for (int i = 0; i < px.Length; i++) px[i] = pageBackground;
            tex.SetPixels(px);
            tex.Apply(false, true);
            tex.wrapMode = TextureWrapMode.Clamp;
            _textures.Add(tex);
            _codexPlaceholder = MakePageMaterial(tex, 0);
            _codexPlaceholder.name = "BookPage_CodexPlaceholder";
            return _codexPlaceholder;
        }

        // Called every frame (cheap: it only looks every fifth of a second).
        void CodexTick()
        {
            if (_codexLast <= 0 || !IsOpen || _closing || _codexRendering || _heroRedrawing || _jumping || book == null) return;
            if (Time.unscaledTime < _codexNextCheck) return;
            _codexNextCheck = Time.unscaledTime + 0.2f;

            int left = book.CurrentLeftPageNumber;
            int lo = left - codexPagesBehind, hi = left + 1 + codexPagesAhead;

            var want = new List<int>();
            for (int p = Mathf.Max(_codexFirst, lo); p <= Mathf.Min(_codexLast, hi); p++)
                if (!_codexTex.ContainsKey(p) && IsLazyPage(p)) want.Add(p);
            if (want.Count > 0)
            {
                want.Sort((x, y) => Mathf.Abs(x - left).CompareTo(Mathf.Abs(y - left)));   // the nearest first
                StartCoroutine(RenderCodexPages(want));
                return;
            }

            if (IsBusy) return;   // never throw a page away while the book is turning
            List<int> drop = null;
            foreach (var kv in _codexTex)
                if (kv.Key < lo - 2 || kv.Key > hi + 2) { if (drop == null) drop = new List<int>(); drop.Add(kv.Key); }
            if (drop != null) foreach (int p in drop) ReleaseCodexPage(p);
        }

        void ReleaseCodexPage(int p)
        {
            if (book != null && p <= book.LastPageNumber)
                book.SetPageData(p, new PageData { material = CodexPlaceholder() });
            Material m; Texture2D t;
            if (_codexMat.TryGetValue(p, out m) && m != null) Destroy(m);
            if (_codexTex.TryGetValue(p, out t) && t != null) Destroy(t);
            _codexMat.Remove(p);
            _codexTex.Remove(p);
            if (debugLogs) Debug.Log("[Book] Codex page " + p + " released (" + _codexTex.Count + " kept)");
        }

        IEnumerator JumpAfterCodexRoutine(Section section, int page)
        {
            _jumping = true;
            while (_codexRendering || _heroRedrawing) yield return null;
            var need = new List<int>();
            if (!_codexTex.ContainsKey(page)) need.Add(page);
            if (!_codexTex.ContainsKey(page + 1)) need.Add(page + 1);
            if (need.Count > 0) yield return RenderCodexPages(need);
            _jumping = false;
            JumpTo(section);
        }

        IEnumerator RenderCodexPages(List<int> pages)
        {
            _codexRendering = true;
            MakeCamera();
            foreach (int p in pages)
            {
                if (_closing || _specs == null) break;
                if (_codexTex.ContainsKey(p)) continue;
                yield return DrawCodexPage(p);
            }
            DisposeCamera();
            _codexRendering = false;
        }

        IEnumerator DrawCodexPage(int pageNumber)
        {
            if (_specs == null || pageNumber < 1 || pageNumber > _specs.Count) yield break;
            var spec = _specs[pageNumber - 1];
            if (spec.kind == Kind.WeaponPicture || spec.kind == Kind.WeaponInfo)
            {
                yield return DrawWeaponPageLazy(spec, pageNumber);
                yield break;
            }
            if (spec.kind == Kind.GraveLeft || spec.kind == Kind.GraveRight || spec.kind == Kind.RosterLeft || spec.kind == Kind.RosterRight)
            {
                yield return DrawGravePageLazy(spec, pageNumber);
                yield break;
            }
            if (spec.archetype == null) yield break;
            bool right = spec.kind == Kind.CodexRight;

            EnsureRenderTexture(pageTextureSize);

            // what the player knows decides what the page shows (read now, so a page drawn later is up to date)
            var know = _codexProgress != null ? _codexProgress.Get(spec.archetype.Id) : null;
            var model = CodexPresenter.Build(spec.archetype, know, codexLibrary != null ? codexLibrary.codex : null);
            Texture2D portrait = (right || !model.discovered) ? null : TakePortrait(spec.archetype);   // no portrait for what is not discovered

            var go = CodexSpreadView.Create(_sheet, right, model, portrait, model.discovered ? SeenAs(spec.archetype) : "", pageContentWidth);
            go.name = "CodexDraw_" + pageNumber;
            var pageRt = (RectTransform)go.transform;
            pageRt.anchorMin = Vector2.zero;
            pageRt.anchorMax = new Vector2(pageContentWidth, 1f);
            pageRt.offsetMin = Vector2.zero;
            pageRt.offsetMax = Vector2.zero;
            pageRt.localScale = Vector3.one;

            foreach (var t in go.GetComponentsInChildren<TMP_Text>(true)) t.ForceMeshUpdate();
            for (int i = 0; i < Mathf.Max(1, settleFrames); i++) yield return null;
            foreach (var t in go.GetComponentsInChildren<TMP_Text>(true)) t.ForceMeshUpdate();
            Canvas.ForceUpdateCanvases();

            _cam.targetTexture = _rt;
            _cam.Render();

            int size = pageTextureSize;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            var prev = RenderTexture.active;
            RenderTexture.active = _rt;
            tex.ReadPixels(new Rect(0, 0, size, size), 0, 0);
            tex.Apply(true, true);
            RenderTexture.active = prev;
            _cam.targetTexture = null;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            tex.anisoLevel = 4;

            Destroy(go);
            if (portrait != null) Destroy(portrait);   // it is baked into the page now

            var mat = MakePageMaterial(tex, pageNumber);
            _codexTex[pageNumber] = tex;
            _codexMat[pageNumber] = mat;
            if (book != null && pageNumber <= book.LastPageNumber) book.SetPageData(pageNumber, new PageData { material = mat });
            if (debugLogs) Debug.Log("[Book] Codex page " + pageNumber + " drawn (" + _codexTex.Count + " kept)");
        }

        static bool IsLazyKind(Kind k)
        {
            return k == Kind.CodexLeft || k == Kind.CodexRight || k == Kind.WeaponPicture || k == Kind.WeaponInfo ||
                   k == Kind.GraveLeft || k == Kind.GraveRight || k == Kind.RosterLeft || k == Kind.RosterRight;
        }

        bool IsLazyPage(int page)
        {
            return _specs != null && page >= 1 && page <= _specs.Count && IsLazyKind(_specs[page - 1].kind);
        }

        // ------------------------------------------------------------------ the quality selector of the Armoury
        WeaponQuality _previewQuality = WeaponQuality.Normal;
        bool _qualityRedrawing, _qualityDirty;

        /// <summary>The quality the Armoury pages show their weapons at (a preview only: nothing is stored on any weapon).</summary>
        public WeaponQuality ArmouryQuality { get { return _previewQuality; } }

        // True while the right-hand page on show is the stats page of a weapon that has something to preview.
        bool OnWeaponInfoPage
        {
            get
            {
                if (!IsOpen || _closing || book == null || _specs == null) return false;
                int i = book.CurrentLeftPageNumber;       // the right page is page number left + 1, which is _specs[left]
                if (i < 0 || i >= _specs.Count) return false;
                var spec = _specs[i];
                return spec.kind == Kind.WeaponInfo && WeaponInfoPageView.HasQualityPreview(spec.weapon);
            }
        }

        /// <summary>Shows the weapons of the Armoury at another quality: the page on show is drawn again, the others when you get to them.</summary>
        public void SetArmouryQuality(WeaponQuality q)
        {
            if (q == _previewQuality || !IsOpen || _closing) return;
            _previewQuality = q;

            // every other stats page that was already drawn shows the old quality: throw them away, they are drawn again when the book comes near
            int onShow = book != null ? book.CurrentLeftPageNumber + 1 : -1;
            var stale = new List<int>();
            foreach (var kv in _codexTex)
                if (kv.Key != onShow && kv.Key >= 1 && kv.Key <= _specs.Count && _specs[kv.Key - 1].kind == Kind.WeaponInfo) stale.Add(kv.Key);
            foreach (int p in stale) ReleaseCodexPage(p);

            _qualityDirty = true;
            if (!_qualityRedrawing) StartCoroutine(RedrawQualityPage());
        }

        IEnumerator RedrawQualityPage()
        {
            _qualityRedrawing = true;
            while (_qualityDirty && IsOpen && !_closing && _specs != null)
            {
                _qualityDirty = false;
                while (_codexRendering || _heroRedrawing) yield return null;      // one page camera at a time
                if (_closing || book == null) break;
                int page = book.CurrentLeftPageNumber + 1;
                if (page < 1 || page > _specs.Count || _specs[page - 1].kind != Kind.WeaponInfo) break;

                _codexRendering = true;
                MakeCamera();
                yield return DrawWeaponPageLazy(_specs[page - 1], page);
                DisposeCamera();
                _codexRendering = false;
                if (!_closing && !IsBusy && book != null) book.SetPageNumber(book.CurrentLeftPageNumber);   // the spread on show picks up the new picture
            }
            _qualityRedrawing = false;
        }

        // One Armoury page (the picture or the stats of a single weapon), drawn when the book gets near and kept with the Codex pages.
        // A Roster / memorial / chronicle page, drawn when the book gets near it (the graveyard holds every fallen hero, so it can be long).
        IEnumerator DrawGravePageLazy(Spec spec, int pageNumber)
        {
            EnsureRenderTexture(pageTextureSize);
            bool right = spec.kind == Kind.GraveRight || spec.kind == Kind.RosterRight;
            GameObject go;
            if (spec.kind == Kind.RosterLeft || spec.kind == Kind.RosterRight) go = GraveSpreadView.CreateRoster(_sheet, right, spec.roster);
            else if (spec.fallen != null) go = GraveSpreadView.Create(_sheet, right, spec.fallen, spec.chronicle, _resurrectScrolls);
            else yield break;
            go.name = "GraveDraw_" + pageNumber;
            var pageRt = (RectTransform)go.transform;
            pageRt.anchorMin = Vector2.zero;
            pageRt.anchorMax = new Vector2(pageContentWidth, 1f);
            pageRt.offsetMin = Vector2.zero;
            pageRt.offsetMax = Vector2.zero;
            pageRt.localScale = Vector3.one;

            foreach (var t in go.GetComponentsInChildren<TMP_Text>(true)) t.ForceMeshUpdate();
            for (int i = 0; i < Mathf.Max(1, settleFrames); i++) yield return null;
            foreach (var t in go.GetComponentsInChildren<TMP_Text>(true)) t.ForceMeshUpdate();
            Canvas.ForceUpdateCanvases();

            _cam.targetTexture = _rt;
            _cam.Render();

            int size = pageTextureSize;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            var prev = RenderTexture.active;
            RenderTexture.active = _rt;
            tex.ReadPixels(new Rect(0, 0, size, size), 0, 0);
            tex.Apply(true, true);
            RenderTexture.active = prev;
            _cam.targetTexture = null;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            tex.anisoLevel = 4;
            Destroy(go);

            var mat = MakePageMaterial(tex, pageNumber);
            _codexTex[pageNumber] = tex;
            _codexMat[pageNumber] = mat;
            if (book != null && pageNumber <= book.LastPageNumber) book.SetPageData(pageNumber, new PageData { material = mat });
            if (debugLogs) Debug.Log("[Book] Hall of the Fallen page " + pageNumber + " drawn (" + _codexTex.Count + " kept)");
        }

        IEnumerator DrawWeaponPageLazy(Spec spec, int pageNumber)
        {
            bool picture = spec.kind == Kind.WeaponPicture;
            GameObject prefab = picture
                ? (weaponPicturePagePrefab != null ? weaponPicturePagePrefab.gameObject : blankPagePrefab)
                : (weaponInfoPagePrefab != null ? weaponInfoPagePrefab.gameObject : blankPagePrefab);

            int size = pageTextureSize;
            if (picture && weaponPageTextureSize > 0) size = Mathf.Min(pageTextureSize, weaponPageTextureSize);
            EnsureRenderTexture(size);

            Texture2D weaponPicture = null;
            GameObject go = null;
            if (prefab != null)
            {
                go = Instantiate(prefab, _sheet);
                go.name = "PageDraw_" + pageNumber;

                var oldRaycaster = go.GetComponent<GraphicRaycaster>();
                if (oldRaycaster != null) DestroyImmediate(oldRaycaster);
                var oldScaler = go.GetComponent<CanvasScaler>();
                if (oldScaler != null) DestroyImmediate(oldScaler);
                var oldCanvas = go.GetComponent<Canvas>();
                if (oldCanvas != null) DestroyImmediate(oldCanvas);
                var pageRt = go.GetComponent<RectTransform>();
                if (pageRt == null) pageRt = go.AddComponent<RectTransform>();
                pageRt.anchorMin = Vector2.zero;
                pageRt.anchorMax = new Vector2(pageContentWidth, 1f);
                pageRt.offsetMin = Vector2.zero;
                pageRt.offsetMax = Vector2.zero;
                pageRt.localScale = Vector3.one;

                var wp = go.GetComponent<WeaponPicturePageView>();
                if (wp != null)
                {
                    string problem;
                    weaponPicture = WeaponSnapshot.Take(transform, spec.weapon, weaponFlatMaterial, Mathf.Max(64, weaponPictureSize), weaponTilt, IsUpsideDown(spec.weapon), showShieldOutside, out problem);
                    if (weaponPicture == null && spec.weapon != null)
                        Debug.LogWarning("[Book] No picture for '" + spec.weapon.displayName + "': " + problem, this);
                    wp.Fill(spec.weapon, weaponPicture);
                }
                var wi = go.GetComponent<WeaponInfoPageView>();
                if (wi != null && spec.weapon != null) wi.Fill(spec.weapon, _maxDamage, _maxReach, _maxSpeed, _previewQuality, combatTuning);

                foreach (var t in go.GetComponentsInChildren<TMP_Text>(true)) t.ForceMeshUpdate();
                for (int i = 0; i < Mathf.Max(1, settleFrames); i++) yield return null;
                foreach (var t in go.GetComponentsInChildren<TMP_Text>(true)) t.ForceMeshUpdate();
                Canvas.ForceUpdateCanvases();
            }

            _cam.targetTexture = _rt;
            _cam.Render();

            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            var prev = RenderTexture.active;
            RenderTexture.active = _rt;
            tex.ReadPixels(new Rect(0, 0, size, size), 0, 0);
            tex.Apply(true, true);
            RenderTexture.active = prev;
            _cam.targetTexture = null;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            tex.anisoLevel = 4;

            if (go != null) Destroy(go);
            if (weaponPicture != null) Destroy(weaponPicture);   // it is baked into the page now

            var mat = MakePageMaterial(tex, pageNumber);
            Material oldMat; Texture2D oldTex;     // a page drawn again (another quality): the old picture goes once the new one is on the page
            _codexMat.TryGetValue(pageNumber, out oldMat);
            _codexTex.TryGetValue(pageNumber, out oldTex);
            _codexTex[pageNumber] = tex;
            _codexMat[pageNumber] = mat;
            if (book != null && pageNumber <= book.LastPageNumber) book.SetPageData(pageNumber, new PageData { material = mat });
            if (oldMat != null && oldMat != mat) Destroy(oldMat);
            if (oldTex != null && oldTex != tex) Destroy(oldTex);
            if (debugLogs) Debug.Log("[Book] Armoury page " + pageNumber + " drawn (" + _codexTex.Count + " kept)");
        }

        // The portrait of an archetype: the first of its models that has a prefab (the hero version first, else the opponent one).
        Texture2D TakePortrait(ArchetypeDefinition a)
        {
            GameObject prefab = null;
            if (codexCatalog != null && a.modelIds != null)
                foreach (var id in a.modelIds)
                {
                    var model = codexCatalog.Find(id);
                    if (model == null) continue;
                    prefab = model.playerPrefab != null ? model.playerPrefab : model.enemyPrefab;
                    if (prefab != null) break;
                }
            if (prefab == null && codexCatalog != null && !string.IsNullOrEmpty(a.portraitModelId))      // a character (Murray) has no model ids of its own
            {
                var pm = codexCatalog.Find(a.portraitModelId);
                if (pm != null) prefab = pm.enemyPrefab != null ? pm.enemyPrefab : pm.playerPrefab;
            }
            if (prefab == null) { Debug.LogWarning("[Book] No model found for the archetype '" + a.displayName + "' (check its Model Ids and the Codex Catalog on the book).", this); return null; }

            string problem;
            int ph = Mathf.Max(64, codexPortraitSize);
            int pw = Mathf.Max(48, Mathf.RoundToInt(ph * CodexSpreadView.PortraitAspect));
            var tex = FighterBust.Take(transform, prefab, weaponFlatMaterial, pw, ph, codexFrameHeight, codexPose, codexPoseTime, out problem);
            if (tex == null) Debug.LogWarning("[Book] No portrait for '" + a.displayName + "': " + problem, this);
            return tex;
        }

        string SeenAs(ArchetypeDefinition a)
        {
            if (a.isCharacter) return "";
            if (codexCatalog == null || a.modelIds == null) return "";
            bool hero = false, foe = false;
            foreach (var id in a.modelIds)
            {
                var model = codexCatalog.Find(id);
                if (model == null) continue;
                bool purchasable = CharacterAvailability.IsPurchasable(codexCatalog, id);   // a hero only: never met as an opponent
                if (model.playerPrefab != null) hero = true;
                if (model.enemyPrefab != null && !purchasable) foe = true;
            }
            if (hero && foe) return "Hero  /  Opponent";
            return hero ? "Hero" : (foe ? "Opponent" : "");
        }

        // ------------------------------------------------------------------ size and facing
        void ApplyPlacement()
        {
            if (pivot == null) return;
            pivot.localPosition = bookOffset;
            pivot.localRotation = Quaternion.Euler(-tiltTowardViewer, facingYaw, 0f);
        }

        void FitSize()
        {
            if (pivot == null) return;
            if (useManualScale) { pivot.localScale = Vector3.one * manualScale; return; }

            float length = MeasureLongestSide();
            if (length < 1e-4f)
            {
                Debug.LogWarning("[Book] Could not measure the book; using the manual scale (" + manualScale + ").", this);
                pivot.localScale = Vector3.one * manualScale;
                return;
            }
            float scale = bookSizeMeters / length;
            pivot.localScale = Vector3.one * scale;
            if (debugLogs) Debug.Log("[Book] closed book is " + length.ToString("0.000") + " units long -> scale " + scale.ToString("0.0000"));
        }

        // Longest horizontal side of the closed book, in the book's own units (independent of how it is rotated or scaled now).
        float MeasureLongestSide()
        {
            Bounds b = new Bounds();
            bool any = false;
            var tr = book.transform;
            foreach (var r in tr.GetComponentsInChildren<Renderer>(false))
            {
                Mesh m = null;
                var smr = r as SkinnedMeshRenderer;
                if (smr != null) m = smr.sharedMesh;
                else
                {
                    var mf = r.GetComponent<MeshFilter>();
                    if (mf != null) m = mf.sharedMesh;
                }
                if (m == null) continue;

                var mb = m.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var corner = mb.center + Vector3.Scale(mb.extents,
                        new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
                    var local = tr.InverseTransformPoint(r.transform.TransformPoint(corner));
                    if (!any) { b = new Bounds(local, Vector3.zero); any = true; }
                    else b.Encapsulate(local);
                }
            }
            if (!any) return 0f;
            return Mathf.Max(b.size.x, b.size.z);
        }

        // ------------------------------------------------------------------ many pages at once: the flipping sound
        AudioSource _flipSource;
        Coroutine _flipRoutine;

        void PlayFlipping(float seconds)
        {
            if (_flipRoutine != null) StopCoroutine(_flipRoutine);
            _flipRoutine = StartCoroutine(FlippingRoutine(seconds));
        }

        // Plays the clip for as long as the pages are turning and fades it out at the end (the clip is 3.85 s, the turn is 0.6 - 1.6 s).
        IEnumerator FlippingRoutine(float seconds)
        {
            if (_flipSource == null) _flipSource = NewBookVoice("Book Sound (flipping)");
            SetUpBookVoice(_flipSource);
            _flipSource.transform.position = SoundPoint();
            _flipSource.pitch = 1f;
            float volume = soundVolume * pagesFlippingVolume * GameAudio.EffectsGain;
            float start = Mathf.Clamp(pagesFlippingStart, 0f, Mathf.Max(0f, pagesFlippingSound.length - 0.5f));
            _flipSource.clip = pagesFlippingSound;
            _flipSource.time = start;
            _flipSource.volume = volume;
            _flipSource.Play();

            float total = Mathf.Min(seconds + 0.15f, pagesFlippingSound.length - start);
            float fade = Mathf.Min(0.35f, total * 0.5f);
            for (float t = 0f; t < total; t += Time.deltaTime)
            {
                if (t > total - fade) _flipSource.volume = volume * Mathf.Clamp01((total - t) / fade);
                yield return null;
            }
            _flipSource.Stop();
            _flipRoutine = null;
        }

        // ------------------------------------------------------------------ side tabs
        Transform _tabRoot;
        readonly Transform[] _tabs = new Transform[SectionCount];        // the hinge at the spine; turning it carries the tab over to the other side
        readonly Transform[] _tabBody = new Transform[SectionCount];     // the tab itself, out along the hinge
        readonly Collider[] _tabColliders = new Collider[SectionCount];
        readonly float[] _tabBaseX = new float[SectionCount];
        readonly float[] _angle = new float[SectionCount];               // 0 = on the right edge, 180 = on the left edge
        readonly bool[] _flip = new bool[SectionCount];
        readonly float[] _flipT = new float[SectionCount], _flipDur = new float[SectionCount], _flipFrom = new float[SectionCount], _flipTo = new float[SectionCount];
        float _tabSlideLength;
        float _turnDur = 0.6f;

        public bool WantsWorldTabs { get { return worldTabs; } }
        public bool HasWorldTabs { get { return _tabRoot != null; } }

        // The saved tab colours are the six old ones, in the order Index, Arena Rules, Stats, Armoury, Codex, Memento Mori; the Hero tab has its own colour.
        static readonly int[] ColorOf = { -1, 0, 1, 2, 3, 4, -1, 5 };   // bookmark (page order) -> place in the saved list (-1: Hero and Roster have their own colour)
        Color TabColor(int i)
        {
            if (i == (int)Section.Hero) return heroTabColor;
            if (i == (int)Section.Roster) return rosterTabColor;
            var list = tabColors != null && tabColors.Length >= 6 ? tabColors : DefaultTabColors();
            return list[ColorOf[i]];
        }

        string TabLabel(int i)
        {
            switch (i)
            {
                case 0: return heroName;
                case 1: return "Index";
                case 2: return howToName;
                case 3: return statsName;
                case 4: return armouryName;
                case 5: return codexName;
                case 6: return rosterName;
                default: return graveyardTitle;
            }
        }

        // Size of everything that is visible now (the open book), in the book's own units.
        bool MeasureOpenBounds(out Bounds bounds)
        {
            bounds = new Bounds();
            bool any = false;
            var tr = book.transform;
            foreach (var r in tr.GetComponentsInChildren<Renderer>(false))
            {
                Mesh m = null;
                var smr = r as SkinnedMeshRenderer;
                if (smr != null) m = smr.sharedMesh;
                else
                {
                    var mf = r.GetComponent<MeshFilter>();
                    if (mf != null) m = mf.sharedMesh;
                }
                if (m == null) continue;

                var mb = m.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var corner = mb.center + Vector3.Scale(mb.extents,
                        new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
                    var local = tr.InverseTransformPoint(r.transform.TransformPoint(corner));
                    if (!any) { bounds = new Bounds(local, Vector3.zero); any = true; }
                    else bounds.Encapsulate(local);
                }
            }
            return any;
        }

        void DestroyTabs()
        {
            if (_tabRoot != null) Destroy(_tabRoot.gameObject);
            _tabRoot = null;
            for (int i = 0; i < SectionCount; i++) { _tabs[i] = null; _tabBody[i] = null; _tabColliders[i] = null; _flip[i] = false; }
        }

        void BuildTabs()
        {
            DestroyTabs();
            if (!worldTabs || book == null) return;

            Bounds b;
            if (!MeasureOpenBounds(out b)) { Debug.LogWarning("[Book] Could not measure the open book; the buttons under the book are used instead.", this); return; }
            if (b.size.x < b.size.z)
            {
                Debug.LogWarning("[Book] The open book is taller than wide (" + b.size + "), which is not what the tabs expect; the buttons under the book are used instead.", this);
                return;
            }

            float width = b.size.x, pageH = b.size.z;
            float len = tabLength * width;
            float h = tabHeight * pageH;
            float gap = tabGap * pageH;
            float margin = tabTopMargin * pageH;
            float thick = h * 0.18f;
            float y = Mathf.Lerp(b.min.y, b.max.y, tabLevel);
            _tabSlideLength = tabActiveSlide * len;

            var rootGo = new GameObject("BookTabs");
            _tabRoot = rootGo.transform;
            _tabRoot.SetParent(book.transform, false);

            float spine = b.center.x;                          // the hinge line of the book
            float halfW = b.max.x - spine;
            float rightX = halfW + len * 0.5f - len * 0.12f;   // a little of the tab is tucked in under the cover

            for (int i = 0; i < SectionCount; i++)
            {
                float offset = margin + h * 0.5f + i * (h + gap);
                float z = tabsStartAtTop ? b.max.z - offset : b.min.z + offset;

                // hinge at the spine, level with the tab; angle 0 = tab out on the right edge, 180 = out on the left edge (it swings up and over, like a page)
                var hinge = new GameObject("Tab" + i).transform;
                hinge.SetParent(_tabRoot, false);
                hinge.localPosition = new Vector3(spine, y, z);
                _tabs[i] = hinge;

                var body = new GameObject("Body").transform;
                body.SetParent(hinge, false);
                body.localPosition = new Vector3(rightX, 0f, 0f);
                _tabBody[i] = body;
                _tabBaseX[i] = rightX;

                // the coloured plate
                var plate = GameObject.CreatePrimitive(PrimitiveType.Cube);
                plate.name = "Plate";
                plate.transform.SetParent(body, false);
                plate.transform.localScale = new Vector3(len, thick, h);
                var box = plate.GetComponent<BoxCollider>();
                if (box != null) { box.size = new Vector3(1.05f, 3f, 1.15f); _tabColliders[i] = box; }   // taller than it looks, easier to hit
                var rend = plate.GetComponent<Renderer>();
                if (rend != null)
                {
                    rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    var mat = StageMaterials.Make(TabColor(i));
                    if (mat != null) rend.sharedMaterial = mat;
                }

                // the name, once on each face, so it reads the right way up on whichever side the tab is lying
                float lift = thick * 0.5f + thick * 0.06f;
                MakeTabLabel(body, i, h, len, lift, Quaternion.Euler(90f, 0f, 0f));
                MakeTabLabel(body, i, h, len, -lift, Quaternion.Euler(0f, 0f, 180f) * Quaternion.Euler(90f, 0f, 0f));

                _angle[i] = TabOnLeft(i) ? 180f : 0f;
                hinge.localRotation = Quaternion.Euler(0f, 0f, _angle[i]);
            }

            _tabRoot.gameObject.SetActive(false);   // Update shows them while the book is open and still
            if (debugLogs) Debug.Log("[Book] Tabs built. Open book (book units): " + b.size + " at " + b.center);
        }

        void MakeTabLabel(Transform parent, int i, float h, float len, float yLocal, Quaternion rot)
        {
            var label = new GameObject("Label", typeof(TextMeshPro));
            label.transform.SetParent(parent, false);
            label.transform.localPosition = new Vector3(0f, yLocal, 0f);
            label.transform.localRotation = rot;
            label.transform.localScale = Vector3.one * h;
            var tmp = label.GetComponent<TextMeshPro>();
            tmp.text = TabLabel(i);
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = Color.white;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = 0.1f;
            tmp.fontSizeMax = 100f;
            tmp.rectTransform.sizeDelta = new Vector2(len * 0.9f / h, 0.78f);
        }

        // A bookmark sits on the first page of its section. Once the book shows that page (or a later one) on the left, the page has been turned over and
        // the bookmark lies on the left edge with it; before that it is on the right edge.
        bool TabOnLeft(int section)
        {
            int p = _sectionPage[section];
            return p > 0 && p <= book.CurrentLeftPageNumber;
        }

        // Called by the book when a sheet starts turning. The sheet whose back is the first page of a section carries that section's bookmark with it.
        void OnSheetTurn(Page page, int pageNumberFront, int pageNumberBack, int pageNumberFirstVisible, int pageNumberLastVisible, Page.TurnDirectionEnum direction)
        {
            if (_sheetSoundBudget != 0)
            {
                PlaySfx(BookSfx.PageTurn, pageTurnSoundDelay);
                if (_sheetSoundBudget > 0) _sheetSoundBudget--;
            }
            if (_tabRoot == null) return;
            bool forward = direction == Page.TurnDirectionEnum.TurnForward;
            for (int i = 0; i < SectionCount; i++)
            {
                if (_tabs[i] == null || _sectionPage[i] <= 0) continue;
                if (_sectionPage[i] != pageNumberBack && _sectionPage[i] != pageNumberFront) continue;
                _flip[i] = true;
                _flipT[i] = 0f;
                _flipDur[i] = Mathf.Max(0.1f, _turnDur);
                _flipFrom[i] = _angle[i];
                _flipTo[i] = forward ? 180f : 0f;
            }
        }

        int CurrentSection()
        {
            int left = book.CurrentLeftPageNumber;
            int cur = 0, bestPage = -1;
            for (int s = 0; s < SectionCount; s++)
                if (_sectionPage[s] > 0 && left >= _sectionPage[s] && _sectionPage[s] > bestPage) { cur = s; bestPage = _sectionPage[s]; }   // the section whose first page is the latest one passed
            return cur;
        }

        void Update()
        {
            CodexTick();
            HandlePointer();
            if (_tabRoot == null || book == null) return;

            bool show = IsOpen && !_closing && book.CurrentState == BookComponent.StateEnum.OpenMiddle;
            if (_tabRoot.gameObject.activeSelf != show) _tabRoot.gameObject.SetActive(show);
            if (!show) return;

            // bookmarks: turn over with their page, then sit on the side their page is on
            bool turning = book.IsTurningPages || book.IsDraggingPage;
            int cur = CurrentSection();
            for (int i = 0; i < SectionCount; i++)
            {
                if (_tabs[i] == null) continue;
                if (_dragActive && !_flip[i] && (_sectionPage[i] == _dragFront || _sectionPage[i] == _dragBack))
                {
                    float st = Mathf.Clamp01(book.TurnPageDragNormalizedTime);   // 0 = the page is still flat on its starting side, 1 = all the way over
                    _angle[i] = _dragForward ? 180f * st : 180f * (1f - st);
                }
                else if (_flip[i])
                {
                    _flipT[i] += Time.deltaTime / _flipDur[i];
                    float u = Mathf.Clamp01(_flipT[i]);
                    u = u * u * (3f - 2f * u);
                    _angle[i] = Mathf.Lerp(_flipFrom[i], _flipTo[i], u);
                    if (_flipT[i] >= 1f) { _flip[i] = false; _angle[i] = _flipTo[i]; }
                }
                else if (!turning)
                {
                    _angle[i] = TabOnLeft(i) ? 180f : 0f;   // always ends up right, whatever happened
                }
                _tabs[i].localRotation = Quaternion.Euler(0f, 0f, _angle[i]);

                // the tab of the section you are in slides out a little
                var body = _tabBody[i];
                float targetX = _tabBaseX[i] + (i == cur ? _tabSlideLength : 0f);
                var lp = body.localPosition;
                lp.x = Mathf.Lerp(lp.x, targetX, 1f - Mathf.Exp(-14f * Time.deltaTime));
                body.localPosition = lp;
            }

        }


        // ------------------------------------------------------------------ touching the book: tabs, buttons on the pages, drag a page to turn it
        bool _haveBounds;
        Bounds _openBounds;                    // the open book in the book's own units, measured once it has opened

        enum Press { None, Candidate, Dragging }
        Press _press = Press.None;
        Vector2 _pressPos, _lastPos;
        bool _pressRight;                      // the press started on the right page (a drag turns forward) or the left page (backward)
        int _pressWidget = -1;                 // a button on the Hero page under the press, -1 = none
        float _velX, _lastTime;                // finger speed along the screen, pixels per second
        bool _dragActive, _dragForward;
        int _dragFront, _dragBack;             // the page numbers on the two sides of the sheet being dragged (the bookmarks on them go with it)

        static bool ReadPointer(out Vector2 pos, out bool held, out bool down, out bool up)
        {
            pos = default(Vector2); held = down = up = false;
            var touch = Touchscreen.current;
            if (touch != null)
            {
                var press = touch.primaryTouch.press;
                if (press.isPressed || press.wasPressedThisFrame || press.wasReleasedThisFrame)
                {
                    pos = touch.primaryTouch.position.ReadValue();
                    held = press.isPressed; down = press.wasPressedThisFrame; up = press.wasReleasedThisFrame;
                    return true;
                }
            }
            var mouse = Mouse.current;
            if (mouse != null)
            {
                var b = mouse.leftButton;
                if (b.isPressed || b.wasPressedThisFrame || b.wasReleasedThisFrame)
                {
                    pos = mouse.position.ReadValue();
                    held = b.isPressed; down = b.wasPressedThisFrame; up = b.wasReleasedThisFrame;
                    return true;
                }
            }
            return false;
        }

        // The page area: from the spine outwards, in the book's units.
        void PageArea(out float spine, out float pageW, out float zMin, out float zMax)
        {
            var b = _openBounds;
            spine = b.center.x;
            zMin = b.min.z + pageInsetBottom * b.size.z;
            zMax = b.max.z - pageInsetTop * b.size.z;
            float half = Mathf.Min(b.max.x - spine, spine - b.min.x);
            pageW = autoPageWidth ? (zMax - zMin) * pageContentWidth : half * (1f - pageInsetOuter);
            pageW = Mathf.Clamp(pageW, 0.01f, half);
        }

        // Where a screen point lands on the open book: the x along the book (book units, from the plane of the pages) and the fraction of the page.
        bool PagePoint(Vector2 screen, out float localX, out bool right, out float fx, out float fy, out bool onPage)
        {
            localX = 0f; right = true; fx = fy = 0f; onPage = false;
            var cam = Camera.main;
            if (cam == null || !_haveBounds || book == null) return false;
            var tr = book.transform;
            var ray = cam.ScreenPointToRay(screen);
            Vector3 o = tr.InverseTransformPoint(ray.origin);
            Vector3 d = tr.InverseTransformDirection(ray.direction);
            if (Mathf.Abs(d.y) < 1e-5f) return false;
            float y = Mathf.Lerp(_openBounds.min.y, _openBounds.max.y, pagePlaneLevel);
            float t = (y - o.y) / d.y;
            if (t <= 0f) return false;
            Vector3 hit = o + d * t;

            float spine, pageW, zMin, zMax;
            PageArea(out spine, out pageW, out zMin, out zMax);
            localX = hit.x;
            right = hit.x >= spine;
            float x0 = right ? spine + pageInsetSpine * pageW : spine - pageW;
            float x1 = right ? spine + pageW : spine - pageInsetSpine * pageW;
            fx = (hit.x - x0) / Mathf.Max(1e-5f, x1 - x0);
            fy = (hit.z - zMin) / Mathf.Max(1e-5f, zMax - zMin);
            onPage = fx >= 0f && fx <= 1f && fy >= 0f && fy <= 1f;
            return true;
        }

        // 0 = the finger is at the outer edge of the left page, 1 = at the outer edge of the right page; this is the "normalized time" the book wants.
        float DragTime(float localX)
        {
            float spine, pageW, zMin, zMax;
            PageArea(out spine, out pageW, out zMin, out zMax);
            float u = Mathf.Clamp((localX - spine) / pageW, -1f, 1f);
            if (dragFollowsArc) return 1f - Mathf.Acos(u) / Mathf.PI;   // the tip of the page is under the finger
            return (u + 1f) * 0.5f;
        }

        void HandlePointer()
        {
            if (book == null) return;
            if (InputBlocked) { if (_press != Press.None) CancelPress(); return; }
            Vector2 pos; bool held, down, up;
            bool any = ReadPointer(out pos, out held, out down, out up);

            if (_press == Press.None)
            {
                if (!any || !down) return;
                if (!IsOpen || _closing || IsBusy) return;
                BeginPress(pos);
                if (up && _press == Press.Candidate)    // pressed and lifted within one frame: a quick tap
                {
                    int w0 = _pressWidget;
                    _press = Press.None; _pressWidget = -1;
                    if (w0 >= 0) FireWidget(w0, pos);
                }
                return;
            }

            // a press is going on
            if (!IsOpen || _closing) { CancelPress(); return; }
            if (!any)    // the lift was missed: treat it as a lift where the finger last was
            {
                if (_press == Press.Dragging) { EndDrag(); return; }
                int w1 = _pressWidget;
                _press = Press.None; _pressWidget = -1;
                if (w1 >= 0) FireWidget(w1, _lastPos);
                return;
            }

            float now = Time.unscaledTime;
            float dt = Mathf.Max(0.0005f, now - _lastTime);
            _velX = Mathf.Lerp(_velX, (pos.x - _lastPos.x) / dt, 0.4f);
            _lastPos = pos; _lastTime = now;

            if (_press == Press.Candidate)
            {
                if (up)
                {
                    int w = _pressWidget;
                    _press = Press.None; _pressWidget = -1;
                    if (w >= 0) FireWidget(w, pos);
                    return;
                }
                float thresh = dragStartFraction * Screen.height;
                Vector2 d = pos - _pressPos;
                if (dragToTurn && d.magnitude > thresh && Mathf.Abs(d.x) > Mathf.Abs(d.y) * 0.6f)
                {
                    // dragging towards the other side of the book turns the page; dragging the wrong way (away from the spine) does nothing
                    bool towardsSpine = _pressRight ? d.x < 0f : d.x > 0f;
                    if (!towardsSpine) return;
                    StartDrag(pos);
                }
                else if (d.magnitude > thresh * 2.5f) { _press = Press.None; _pressWidget = -1; }   // a long vertical swipe: ignore the rest of this press
                return;
            }

            // dragging
            float lx; bool r; float fx, fy; bool on;
            if (PagePoint(pos, out lx, out r, out fx, out fy, out on)) book.TurnPageDrag(DragTime(lx));
            if (up || !held) EndDrag();
        }

        void BeginPress(Vector2 pos)
        {
            // 1. a bookmark
            var cam = Camera.main;
            if (cam != null && _tabRoot != null)
            {
                var hits = Physics.RaycastAll(cam.ScreenPointToRay(pos), 50f, ~0, QueryTriggerInteraction.Ignore);
                float best = float.MaxValue;
                int hit = -1;
                foreach (var h in hits)
                    for (int i = 0; i < SectionCount; i++)
                        if (_tabColliders[i] != null && h.collider == _tabColliders[i] && h.distance < best) { best = h.distance; hit = i; }
                if (hit >= 0) { JumpTo((Section)hit); return; }
            }

            // 2. a page
            float lx; bool right; float fx, fy; bool onPage;
            bool ok = PagePoint(pos, out lx, out right, out fx, out fy, out onPage);
            if (debugLogs) Debug.Log("[Book] press at " + pos + ": " + (ok ? (right ? "right" : "left") + " page, x=" + fx.ToString("0.00") + " y=" + fy.ToString("0.00") + (onPage ? "" : " (off the page)") : "no hit on the book plane"));
            if (!ok || !onPage) return;

            _press = Press.Candidate;
            _pressPos = _lastPos = pos;
            _pressRight = right;
            _velX = 0f; _lastTime = Time.unscaledTime;
            _pressWidget = -1;
            _pressWidget = WidgetAt(right, fx, fy);
            if (debugLogs && _pressWidget >= 0) Debug.Log("[Book] button " + _pressWidget + " under the press");
        }

        // The working button / row under a point of the spread on show (Hero or Talent pages), or -1.
        int WidgetAt(bool right, float fx, float fy)
        {
            if (OnHeroSpread && _heroModel != null) return right ? -1 : HeroSpreadView.HitTest(_heroModel, fx, fy);
            if (OnTalentSpread && _talentModel != null) return TalentSpreadView.HitTest(_talentModel, right, fx, fy);
            if (right && OnWeaponInfoPage) return WeaponInfoPageView.HitTest(_specs[book.CurrentLeftPageNumber].weapon, fx, fy);   // the quality buttons of the Armoury
            Spec left;
            if (LeftSpecOnShow(out left))
            {
                if (!right && left.kind == Kind.GraveLeft && !left.chronicle && _resurrectScrolls >= 0) return GraveSpreadView.HitTestMemorial(left.fallen, fx, fy);
                if (!right && left.kind == Kind.RosterLeft) return GraveSpreadView.HitTestRoster(left.roster, fx, fy);
            }
            return -1;
        }

        void FireWidget(int w, Vector2 pos)
        {
            // still on the same button when the finger lifts?
            float lx; bool right; float fx, fy; bool on;
            if (!PagePoint(pos, out lx, out right, out fx, out fy, out on)) return;
            if (WidgetAt(right, fx, fy) != w) return;
            if (debugLogs) Debug.Log("[Book] button " + w + " pressed");
            if (w == GraveSpreadView.WidgetResurrect)
            {
                Spec left;
                if (LeftSpecOnShow(out left) && left.fallen != null && ResurrectPressed != null) ResurrectPressed(left.fallen);
                return;
            }
            if (w >= GraveSpreadView.WidgetReserve && w < GraveSpreadView.WidgetReserve + GraveSpreadView.ReserveMax) { if (ReservePressed != null) ReservePressed(w - GraveSpreadView.WidgetReserve); return; }
            if (w >= WeaponInfoPageView.WidgetQuality && w < WeaponInfoPageView.WidgetQuality + 4) { SetArmouryQuality((WeaponQuality)(w - WeaponInfoPageView.WidgetQuality)); return; }
            if (w >= TalentSpreadView.WidgetRow && w < TalentSpreadView.WidgetRow + TalentSpreadView.MaxRows) { if (TalentSelected != null) TalentSelected(w - TalentSpreadView.WidgetRow); return; }
            if (w == TalentSpreadView.WidgetBuy) { Raise(TalentBuy); return; }
            if (w >= HeroSpreadView.WidgetMinus && w < HeroSpreadView.WidgetMinus + 4) Raise2(HeroAdjusted, w - HeroSpreadView.WidgetMinus, -1);
            else if (w >= HeroSpreadView.WidgetPlus && w < HeroSpreadView.WidgetPlus + 4) Raise2(HeroAdjusted, w - HeroSpreadView.WidgetPlus, 1);
            else if (w == HeroSpreadView.WidgetReset) Raise(HeroReset);
            else if (w == HeroSpreadView.WidgetConfirm) Raise(HeroConfirmed);
            else if (w == HeroSpreadView.WidgetSkin) Raise(HeroSkinPressed);
        }

        void StartDrag(Vector2 pos)
        {
            var dir = _pressRight ? Page.TurnDirectionEnum.TurnForward : Page.TurnDirectionEnum.TurnBackward;
            int left = book.CurrentLeftPageNumber;
            if (!book.TurnPageDragStart(dir)) { _press = Press.None; _pressWidget = -1; return; }   // first / last page of the book
            _press = Press.Dragging;
            _pressWidget = -1;
            _dragActive = true;
            _dragForward = _pressRight;
            _dragFront = _dragForward ? left + 1 : left - 1;
            _dragBack = _dragForward ? left + 2 : left;
            if (debugLogs) Debug.Log("[Book] drag " + dir + " from page " + left);
        }

        void EndDrag()
        {
            _press = Press.None;
            float t = book.TurnPageDragNormalizedTime;    // 0 = flat on the starting side, 1 = all the way over
            float flick = flickScreenWidthsPerSecond * Screen.width;
            bool towards = _dragForward ? _velX < 0f : _velX > 0f;
            bool reverse = t < 0.5f;
            if (Mathf.Abs(_velX) > flick) reverse = !towards;   // a quick flick decides, whatever the position
            if (!reverse) PlaySfx(BookSfx.PageTurn, pageTurnSoundDelay);
            if (debugLogs) Debug.Log("[Book] drag released at " + t.ToString("0.00") + ", speed " + _velX.ToString("0") + " px/s: " + (reverse ? "falls back" : "turns"));

            // the bookmarks on the sheet go the rest of the way (or back) with it
            for (int i = 0; i < SectionCount; i++)
            {
                if (_tabs[i] == null || (_sectionPage[i] != _dragFront && _sectionPage[i] != _dragBack)) continue;
                float startAngle = _dragForward ? 0f : 180f, endAngle = _dragForward ? 180f : 0f;
                _flip[i] = true; _flipT[i] = 0f;
                _flipDur[i] = Mathf.Max(0.12f, turnSeconds * 0.7f / dragSettleSpeed);
                _flipFrom[i] = _angle[i]; _flipTo[i] = reverse ? startAngle : endAngle;
            }
            _dragActive = false;
            book.TurnPageDragStop(dragSettleSpeed, (l, r) => Raise(PageChanged), reverse);
        }

        void CancelPress()
        {
            if (_press == Press.Dragging && book != null && book.IsDraggingPage) { _dragActive = false; book.TurnPageDragStop(dragSettleSpeed, null, true); }
            _press = Press.None; _pressWidget = -1;
        }

        static void Raise2(Action<int, int> a, int x, int y) { if (a != null) a(x, y); }

        static bool PointerPressed(out Vector2 pos)
        {
            pos = default(Vector2);
            var touch = Touchscreen.current;
            if (touch != null && touch.primaryTouch.press.wasPressedThisFrame) { pos = touch.primaryTouch.position.ReadValue(); return true; }
            var mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame) { pos = mouse.position.ReadValue(); return true; }
            return false;
        }

        // ------------------------------------------------------------------ closing
        IEnumerator CloseRoutine(Action done)
        {
            IsOpen = false;
            if (book != null && book.CurrentState != BookComponent.StateEnum.ClosedFront)
            {
                PlaySfx(BookSfx.Close, closeSeconds + closeSoundOffset);
                bool finished = false;
                book.SetState(BookComponent.StateEnum.ClosedFront, closeSeconds, (a, b, c) => finished = true, true);
                float timeout = Time.unscaledTime + closeSeconds + 1.5f;
                while (!finished && Time.unscaledTime < timeout) yield return null;
            }
            if (done != null) done();
        }

        // ------------------------------------------------------------------ cleanup
        void OnDestroy()
        {
            DisposeCamera();
            foreach (var m in _materials) if (m != null) Destroy(m);
            foreach (var t in _textures) if (t != null) Destroy(t);
            _materials.Clear();
            _textures.Clear();
            foreach (var kv in _codexMat) if (kv.Value != null) Destroy(kv.Value);
            foreach (var kv in _codexTex) if (kv.Value != null) Destroy(kv.Value);
            _codexMat.Clear();
            _codexTex.Clear();
            if (_heroPortrait != null) Destroy(_heroPortrait);
            _heroPortrait = null;
        }

        /// <summary>Hides the book and removes it once its last sound has finished (destroying it at once would cut the close thud off).</summary>
        public void Dismiss()
        {
            if (pivot != null) pivot.gameObject.SetActive(false);
            float longest = Mathf.Max(closeSounds.LongestSeconds, closeSound != null ? closeSound.length : 0f);
            float tail = longest > 0f ? longest / Mathf.Max(0.5f, soundPitchRange.x) + 0.2f : 0f;
            Destroy(gameObject, tail);
        }

        // ------------------------------------------------------------------ book sounds
        // Open, close and page turns: a random clip from its set (never the same twice in a row), a fresh small change of pitch and volume
        // each time, played from where the book lies on the table. Each sound has its own AudioSource ("voice"), so the pitch of one
        // never changes another, and nothing is added up between plays. The voices are children of this object, not of the book pivot,
        // so hiding the book (Dismiss) does not cut the close thud off.
        enum BookSfx { Open, Close, PageTurn }

        const int BookVoiceCount = 4;
        AudioSource[] _bookVoices;
        float[] _bookVoiceBusyUntil;
        BookSfx[] _bookVoiceKind;
        float _lastPageTurnSoundAt = -10f;
        int _sheetSoundBudget = -1;   // page turn sounds left for the sheets of the current turn; -1 = one for every sheet

        void PlaySfx(BookSfx kind, float delaySeconds)
        {
            if (debugLogs) Debug.Log("[Book] sound " + kind + " in " + Mathf.Max(0f, delaySeconds).ToString("0.00") + "s");
            if (delaySeconds <= 0.01f) { PlaySfxNow(kind); return; }
            StartCoroutine(PlaySfxAfter(kind, delaySeconds));
        }

        IEnumerator PlaySfxAfter(BookSfx kind, float delaySeconds)
        {
            float t = 0f;
            while (t < delaySeconds) { t += Time.unscaledDeltaTime; yield return null; }
            PlaySfxNow(kind);
        }

        void PlaySfxNow(BookSfx kind)
        {
            BookSoundSet set; AudioClip single; float singleScale;
            switch (kind)
            {
                case BookSfx.Open: set = openSounds; single = openSound; singleScale = 1f; break;
                case BookSfx.Close: set = closeSounds; single = closeSound; singleScale = 1f; break;
                default: set = pageTurnSounds; single = pageTurnSound; singleScale = pageTurnVolume; break;
            }

            float now = Time.unscaledTime;
            EnsureBookVoices();
            if (kind == BookSfx.PageTurn)
            {
                // fast flicking and bookmark jumps: skip a turn sound that comes too soon or when enough are already playing
                if (now - _lastPageTurnSoundAt < pageTurnMinGap) return;
                int playing = 0;
                for (int i = 0; i < _bookVoices.Length; i++)
                    if (_bookVoiceKind[i] == BookSfx.PageTurn && _bookVoiceBusyUntil[i] > now) playing++;
                if (playing >= Mathf.Max(1, pageTurnVoices)) return;
            }

            bool fromSet = set != null && set.HasClips;
            AudioClip clip = fromSet ? set.Pick() : single;
            if (clip == null) return;
            float scale = fromSet ? set.volume : singleScale;

            float pitch = UnityEngine.Random.Range(Mathf.Min(soundPitchRange.x, soundPitchRange.y), Mathf.Max(soundPitchRange.x, soundPitchRange.y));
            float vary = UnityEngine.Random.Range(Mathf.Min(soundVolumeRange.x, soundVolumeRange.y), Mathf.Max(soundVolumeRange.x, soundVolumeRange.y));
            float v = soundVolume * scale * vary * GameAudio.EffectsGain;   // the Effects slider in Settings
            if (v <= 0.0005f) return;
            pitch = Mathf.Max(0.1f, pitch);

            int idx = FreeBookVoice(now);
            var s = _bookVoices[idx];
            SetUpBookVoice(s);
            s.transform.position = SoundPoint();
            s.Stop();
            s.clip = clip;
            s.pitch = pitch;               // set from scratch every time
            s.volume = Mathf.Clamp01(v);
            s.Play();
            _bookVoiceKind[idx] = kind;
            _bookVoiceBusyUntil[idx] = now + clip.length / pitch + 0.05f;
            if (kind == BookSfx.PageTurn) _lastPageTurnSoundAt = now;
            if (debugLogs) Debug.Log("[Book] " + kind + ": '" + clip.name + "' pitch " + pitch.ToString("0.000") + " volume " + s.volume.ToString("0.00"));
        }

        void EnsureBookVoices()
        {
            if (_bookVoices != null) return;
            _bookVoices = new AudioSource[BookVoiceCount];
            _bookVoiceBusyUntil = new float[BookVoiceCount];
            _bookVoiceKind = new BookSfx[BookVoiceCount];
            for (int i = 0; i < BookVoiceCount; i++) _bookVoices[i] = NewBookVoice("Book Sound " + i);
        }

        // a free voice, or (all busy) the one finishing first
        int FreeBookVoice(float now)
        {
            int idx = 0;
            for (int i = 0; i < _bookVoices.Length; i++)
            {
                if (_bookVoiceBusyUntil[i] <= now) return i;
                if (_bookVoiceBusyUntil[i] < _bookVoiceBusyUntil[idx]) idx = i;
            }
            return idx;
        }

        AudioSource NewBookVoice(string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var s = go.AddComponent<AudioSource>();
            s.playOnAwake = false;
            SetUpBookVoice(s);
            return s;
        }

        // Applied before every play, so changes in the Inspector are heard in Play mode.
        void SetUpBookVoice(AudioSource s)
        {
            s.spatialBlend = bookSpatialBlend;
            s.rolloffMode = AudioRolloffMode.Logarithmic;
            s.minDistance = Mathf.Max(0.05f, soundFullVolumeDistance);
            s.maxDistance = Mathf.Max(s.minDistance + 0.1f, soundMaxDistance);
            s.dopplerLevel = 0f;   // the phone moves about in AR: no pitch wobble
            s.spread = 0f;
            if (audioSource != null) s.outputAudioMixerGroup = audioSource.outputAudioMixerGroup;   // same mixer as the prefab's source, if it has one
        }

        Vector3 SoundPoint()
        {
            if (book != null) return book.transform.position;
            return pivot != null ? pivot.position : transform.position;
        }

        static void Raise(Action a) { if (a != null) a(); }
    }
}
