// File: Assets/Scripts/Game/ArShop/HallOfLegendsPreview.cs
using Fighters;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// Editor helper for the Hall of Legends preview scene (Tools > Kaiju > Shop > Hall of Legends > Open Preview Scene): builds the hall exactly as
    /// the game does (HallOfLegendsStage), at full size (1 hall unit = 1 metre) and without AR, and rebuilds it as soon as anything in the
    /// HallOfLegends asset changes, so a statue's clip, frozen time, place on the pedestal or the layout can be tried and seen at once.
    /// What it builds is never saved into the scene. It unlocks nothing and changes nothing in ExpansionCharacters.
    /// In Play mode in this scene, clicking a pedestal selects it like a tap would.
    /// </summary>
    [ExecuteAlways]
    public sealed class HallOfLegendsPreview : MonoBehaviour
    {
        public HallOfLegendsData data;
        [Tooltip("Decides which models count as released (ReleasedModels) and which packages are on sale (Off).")]
        public ExpansionCharacters expansion;
        [Tooltip("Everything = all eight packages, finished or not (layout and performance tests). Off = what a release build would show.")]
        public LegendPreviewMode show = LegendPreviewMode.Everything;
        [Tooltip("Which group to show when the packages do not all fit in one semicircle.")]
        [Min(0)] public int group;
        [Tooltip("Lights the glow of this package in the group (its position, from 0 on the left). -1 = none.")]
        public int highlight = -1;

        HallOfLegendsStage _stage;
#if UNITY_EDITOR
        bool _queued;
#endif

        public HallOfLegendsStage Stage { get { return _stage; } }

        void OnEnable()
        {
#if UNITY_EDITOR
            HallOfLegendsData.EditorChanged += OnDataChanged;
#endif
            Queue();
        }

        void OnDisable()
        {
#if UNITY_EDITOR
            HallOfLegendsData.EditorChanged -= OnDataChanged;
#endif
            // the hierarchy cannot change while this object is being switched off: remove the hall just after
            var old = _stage;
            _stage = null;
            if (old == null) return;
            if (Application.isPlaying) Destroy(old.gameObject);
#if UNITY_EDITOR
            else
            {
                var go = old.gameObject;
                UnityEditor.EditorApplication.delayCall += () => { if (go != null) DestroyImmediate(go); };
            }
#endif
        }

        void OnValidate() { Queue(); }

        void OnDataChanged(HallOfLegendsData changed)
        {
            if (changed == data) Queue();
        }

        // Rebuilding inside OnValidate is not allowed (objects cannot be made or destroyed there): do it right after.
        void Queue()
        {
#if UNITY_EDITOR
            if (_queued) return;
            _queued = true;
            UnityEditor.EditorApplication.delayCall += () =>
            {
                _queued = false;
                if (this != null && isActiveAndEnabled) Rebuild();
            };
#else
            Rebuild();
#endif
        }

        [ContextMenu("Rebuild")]
        public void Rebuild()
        {
            Clear();
            if (data == null) return;
            var go = new GameObject("Hall of Legends (preview, never saved)");
            go.hideFlags = HideFlags.DontSaveInEditor | HideFlags.DontSaveInBuild;
            go.layer = gameObject.layer;
            go.transform.SetParent(transform, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;
            _stage = go.AddComponent<HallOfLegendsStage>();
            _stage.Open(data, expansion, show, group);
            var list = _stage.GroupPackages;
            if (highlight >= 0 && highlight < list.Count) _stage.Select(list[highlight], true);
            Debug.Log("[Hall of Legends] Preview: " + _stage.PackageCount + " package(s) on show (" + show + "), group " + (_stage.Group + 1) + " of " +
                      Mathf.Max(1, _stage.GroupCount) + ", radius " + _stage.Radius.ToString("0.0") + ".", this);
        }

        void Clear()
        {
            _stage = null;
            // also anything left over from before a script reload (the reference is lost then, the objects are not)
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                var c = transform.GetChild(i);
                if (c.GetComponent<HallOfLegendsStage>() != null) LegendStatue.Kill(c.gameObject);
            }
        }

        void Update()
        {
            if (_stage != null) HallOfLegendsStage.PushHallSpace(_stage.transform);
        }
    }
}
