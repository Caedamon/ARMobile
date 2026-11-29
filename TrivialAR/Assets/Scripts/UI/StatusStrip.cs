// File: Assets/Scripts/UI/StatusStrip.cs
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using SkillRunner = Fighters.SkillRunner;

namespace UI
{
    /// <summary>
    /// The buff / debuff icons next to a fight portrait (made by BattleUIManager, one per portrait).
    /// Upper row: buffs (War Cry, a stacked Momentum, a shield ...). Lower row: debuffs (burning, slowed, borrowed time ...).
    /// Each icon is the skill's icon with a frame (gold = buff, red = debuff), a small countdown in seconds, and "x3" when it stacks.
    /// Left-hand portraits (your team) get the icons on their right side, right-hand portraits (the other team) on their left side;
    /// in the Last Hero Standing row they go under the portrait.
    /// </summary>
    public sealed class StatusStrip : MonoBehaviour
    {
        public enum Placement { Right, Left, Below }

        public const string ObjectName = "StatusStrip";
        const int MaxPerRow = 6;
        const float RefreshSeconds = 0.1f;

        static readonly Color BuffFrame = new Color(1f, 0.82f, 0.25f, 1f);
        static readonly Color DebuffFrame = new Color(0.92f, 0.22f, 0.22f, 1f);

        sealed class Icon
        {
            public RectTransform rt;
            public Image frame, picture;
            public TextMeshProUGUI letter, timer, stacks;
        }

        SkillRunner _runner;
        Placement _place;
        float _size, _step, _rowStep;
        readonly List<Icon> _buffIcons = new List<Icon>();
        readonly List<Icon> _debuffIcons = new List<Icon>();
        readonly List<SkillRunner.StatusInfo> _buffs = new List<SkillRunner.StatusInfo>();
        readonly List<SkillRunner.StatusInfo> _debuffs = new List<SkillRunner.StatusInfo>();
        float _next;

        /// <summary>Puts a status strip beside (or under) the portrait slot 'slotRoot' and ties it to the fighter 'runner'.</summary>
        public static StatusStrip Create(RectTransform slotRoot, SkillRunner runner, Placement place)
        {
            if (slotRoot == null || runner == null) return null;

            var old = slotRoot.Find(ObjectName);
            if (old != null) DestroyImmediate(old.gameObject);

            // what the slot covers (portrait, frame, health bar), measured in the slot's own space
            bool any = false;
            Vector2 min = Vector2.zero, max = Vector2.zero;
            var corners = new Vector3[4];
            foreach (var g in slotRoot.GetComponentsInChildren<Graphic>(false))
            {
                if (g is TMP_Text) continue;   // the floating action text is not part of the picture
                g.rectTransform.GetWorldCorners(corners);
                for (int i = 0; i < 4; i++)
                {
                    Vector3 p = slotRoot.InverseTransformPoint(corners[i]);
                    if (!any) { min = max = p; any = true; }
                    else { min = Vector2.Min(min, p); max = Vector2.Max(max, p); }
                }
            }
            if (!any || max.x - min.x < 1f || max.y - min.y < 1f)
            {
                var r = slotRoot.rect;
                min = new Vector2(r.xMin, r.yMin); max = new Vector2(r.xMax, r.yMax);
            }

            float height = max.y - min.y;
            float size = Mathf.Clamp(height * 0.30f, 24f, 160f);
            float gap = size * 0.10f;

            Vector2 anchorPoint;   // top corner the icons grow from
            switch (place)
            {
                case Placement.Left:  anchorPoint = new Vector2(min.x - gap, max.y); break;
                case Placement.Below: anchorPoint = new Vector2(min.x, min.y - gap); break;
                default:              anchorPoint = new Vector2(max.x + gap, max.y); break;
            }

            var go = new GameObject(ObjectName, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(slotRoot, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = Vector2.zero;
            rt.anchoredPosition = anchorPoint - slotRoot.rect.center;
            rt.localScale = Vector3.one;

            var strip = go.AddComponent<StatusStrip>();
            strip._runner = runner;
            strip._place = place;
            strip._size = size;
            strip._step = size + gap;
            strip._rowStep = size + gap;
            return strip;
        }

        void Update()
        {
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + RefreshSeconds;

            _buffs.Clear(); _debuffs.Clear();
            if (_runner != null) _runner.GetStatuses(_buffs, _debuffs);
            Fill(_buffIcons, _buffs, false, 0);
            Fill(_debuffIcons, _debuffs, true, 1);
        }

        void Fill(List<Icon> icons, List<SkillRunner.StatusInfo> list, bool bad, int row)
        {
            int n = Mathf.Min(list.Count, MaxPerRow);
            while (icons.Count < n) icons.Add(MakeIcon(bad, row, icons.Count));
            for (int i = 0; i < icons.Count; i++)
            {
                var ic = icons[i];
                bool on = i < n;
                if (ic.rt.gameObject.activeSelf != on) ic.rt.gameObject.SetActive(on);
                if (!on) continue;

                var info = list[i];
                bool hasPicture = info.icon != null;
                ic.picture.enabled = hasPicture;
                if (hasPicture) ic.picture.sprite = info.icon;
                ic.letter.text = hasPicture || string.IsNullOrEmpty(info.name) ? "" : info.name.Substring(0, 1);
                ic.timer.text = info.showTimer ? Mathf.CeilToInt(Mathf.Max(0f, info.remaining)).ToString() : "";
                ic.stacks.text = info.stacks > 1 ? "x" + info.stacks : "";
            }
        }

        Icon MakeIcon(bool bad, int row, int index)
        {
            var ic = new Icon();
            var go = new GameObject(bad ? "Debuff" : "Buff", typeof(RectTransform));
            ic.rt = (RectTransform)go.transform;
            ic.rt.SetParent(transform, false);
            ic.rt.sizeDelta = new Vector2(_size, _size);

            float dir = _place == Placement.Left ? -1f : 1f;
            ic.rt.anchoredPosition = new Vector2(dir * (index + 0.5f) * _step, -(row + 0.5f) * _rowStep);

            ic.frame = NewImage(ic.rt, "Frame", bad ? DebuffFrame : BuffFrame, 0f);
            var back = NewImage(ic.rt, "Back", new Color(0.05f, 0.05f, 0.08f, 0.9f), _size * 0.07f);
            ic.picture = NewImage(ic.rt, "Picture", Color.white, _size * 0.07f);
            ic.picture.preserveAspect = true;

            ic.letter = NewText(ic.rt, "Letter", _size * 0.55f, TextAlignmentOptions.Center, Color.white, false);
            ic.timer = NewText(ic.rt, "Timer", _size * 0.42f, TextAlignmentOptions.Bottom, Color.white, true);
            ic.stacks = NewText(ic.rt, "Stacks", _size * 0.34f, TextAlignmentOptions.TopRight, new Color(1f, 0.95f, 0.6f, 1f), true);
            return ic;
        }

        static Image NewImage(RectTransform parent, string name, Color color, float inset)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(inset, inset); rt.offsetMax = new Vector2(-inset, -inset);
            var img = go.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        static TextMeshProUGUI NewText(RectTransform parent, string name, float fontSize, TextAlignmentOptions align, Color color, bool outline)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            var t = go.AddComponent<TextMeshProUGUI>();
            t.fontSize = fontSize;
            t.fontStyle = FontStyles.Bold;
            t.alignment = align;
            t.color = color;
            t.overflowMode = TextOverflowModes.Overflow;
            t.raycastTarget = false;
            t.text = "";
            if (outline) { t.outlineWidth = 0.3f; t.outlineColor = new Color32(0, 0, 0, 255); }
            return t;
        }
    }
}
