using System.Collections.Generic;
using Combat;
using Fighters;
using UnityEngine;
using UnityEngine.InputSystem;
using Weaponary;

namespace Game
{
    /// <summary>
    /// Test scene only (Tools > Kaiju > Game > Build Camp Activity Test Scene): one hero does every camp activity of the RosterStage prefab,
    /// side by side, with the same code the selection screen uses. Left/Right arrows (or the buttons) step the camera from one to the next,
    /// Space shows them all, N rolls a different hero. Not used by the game.
    /// </summary>
    public sealed class CampActivityGallery : MonoBehaviour
    {
        [Header("Filled by the setup tool")]
        public RosterStage stagePrefab;
        public FighterCatalog catalog;
        public List<WeaponDefinition> showcaseWeapons = new List<WeaponDefinition>();
        public LoadoutPool loadoutPool;
        public AnimationPack animationPack;
        public Camera viewCamera;
        [Tooltip("GameController's stage material: the fire, the pond and the floor are made from it (as in the game).")]
        public Material stageMaterial;

        [Header("Layout")]
        [Tooltip("Stage units between two activities.")]
        public float spacing = 0.45f;
        [Tooltip("The table stage is built at this scale (the fighters are small: about 0.1 stage units tall at scale 1).")]
        public float stageScale = 4f;

        RosterStage _stage;
        List<KeyValuePair<string, Vector3>> _spots = new List<KeyValuePair<string, Vector3>>();
        int _at;            // -1 = all of them
        FighterData _hero;

        void Start()
        {
            if (stagePrefab == null || catalog == null)
            {
                Debug.LogError("[CampGallery] No RosterStage prefab or fighter catalog. Run Tools > Kaiju > Game > Build Camp Activity Test Scene again.");
                return;
            }
            if (stageMaterial != null) StageMaterials.Base = stageMaterial;
            _stage = Instantiate(stagePrefab, transform);
            _stage.transform.localScale = Vector3.one * stageScale;
            _stage.logAnimators = false;
            _stage.SetAnimationPack(animationPack);
            _stage.Init(catalog, showcaseWeapons, loadoutPool);
            NewHero();
        }

        void NewHero()
        {
            _hero = FighterGenerator.Generate(catalog, FighterSide.Player);
            _spots = _stage.ShowActivityGallery(_hero, spacing);
            if (_spots.Count == 0) Debug.LogWarning("[CampGallery] The RosterStage prefab has no camp activities. Run Tools > Kaiju > Game > Set Up Roster Camp.");
            _at = Mathf.Clamp(_at, -1, _spots.Count - 1);
            Frame();
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb == null || _stage == null) return;
            if (kb.rightArrowKey.wasPressedThisFrame) Step(1);
            if (kb.leftArrowKey.wasPressedThisFrame) Step(-1);
            if (kb.spaceKey.wasPressedThisFrame) { _at = -1; Frame(); }
            if (kb.nKey.wasPressedThisFrame) NewHero();
        }

        void Step(int by)
        {
            if (_spots.Count == 0) return;
            _at = _at < 0 ? 0 : (_at + by + _spots.Count) % _spots.Count;
            Frame();
        }

        // The camera looks at one activity from the front and a little above (or at the whole row).
        void Frame()
        {
            if (viewCamera == null || _stage == null || _spots.Count == 0) return;
            var st = _stage.transform;
            Vector3 focus;
            float dist;
            if (_at < 0)
            {
                focus = st.TransformPoint((_spots[0].Value + _spots[_spots.Count - 1].Value) * 0.5f);
                dist = (_spots.Count * spacing * 0.75f + 0.3f) * stageScale;
            }
            else
            {
                focus = st.TransformPoint(_spots[_at].Value);
                dist = 0.42f * stageScale;
            }
            focus += Vector3.up * 0.05f * stageScale;
            var dir = new Vector3(0f, 0.45f, -1f).normalized;   // the heroes face -Z
            viewCamera.transform.position = focus + dir * dist;
            viewCamera.transform.LookAt(focus);
        }

        void OnGUI()
        {
            if (_stage == null) return;
            string title = _at < 0 ? "All activities (" + _spots.Count + ")" : (_at + 1) + " / " + _spots.Count + ":  " + _spots[_at].Key;
            GUI.Box(new Rect(10, 10, 560, 74), GUIContent.none);
            GUI.Label(new Rect(20, 16, 540, 22), title + (_hero != null ? "   - " + _hero.displayName + " (" + _hero.modelId + ")" : ""));
            if (GUI.Button(new Rect(20, 44, 90, 30), "< Prev")) Step(-1);
            if (GUI.Button(new Rect(116, 44, 90, 30), "Next >")) Step(1);
            if (GUI.Button(new Rect(212, 44, 90, 30), "All")) { _at = -1; Frame(); }
            if (GUI.Button(new Rect(308, 44, 120, 30), "Other hero")) NewHero();
            GUI.Label(new Rect(436, 50, 130, 22), "Keys: < > Space N");
        }
    }
}
