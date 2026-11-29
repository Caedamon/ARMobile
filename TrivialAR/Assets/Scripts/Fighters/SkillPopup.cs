using TMPro;
using UnityEngine;

namespace Fighters
{
    /// <summary>
    /// The little "Blood Rage!" text (and the skill's icon) that floats up above a fighter when a skill goes off.
    /// Built in code, billboarded to the camera, sized from the fighter's body height so it reads at table scale. SkillRunner decides how often.
    /// </summary>
    public sealed class SkillPopup : MonoBehaviour
    {
        const float Lifetime = 1.3f;
        const float RefDistance = 0.6f;

        Transform _text, _icon;
        TextMeshPro _tmp;
        SpriteRenderer _sr;
        Vector3 _start;
        float _height, _age;
        Camera _cam;

        public static void Show(Vector3 fighterPosition, float bodyHeight, string text, Sprite icon, Color color)
        {
            var go = new GameObject("SkillPopup");
            go.layer = 0;   // Default layer: the portrait cameras (team layers) do not draw it
            var p = go.AddComponent<SkillPopup>();
            p.Build(fighterPosition, Mathf.Max(0.01f, bodyHeight), text, icon, color);
        }

        void Build(Vector3 pos, float height, string text, Sprite icon, Color color)
        {
            _height = height;
            _start = pos + Vector3.up * (height * 1.45f);   // above the nameplate's usual place
            transform.position = _start;

            var t = new GameObject("Text");
            t.layer = 0;
            t.transform.SetParent(transform, false);
            _tmp = t.AddComponent<TextMeshPro>();
            _text = _tmp.rectTransform;   // adding TextMeshPro swaps the Transform for a RectTransform, so take it AFTER
            _tmp.text = text;
            _tmp.fontSize = 3f;
            _tmp.fontStyle = FontStyles.Bold;
            _tmp.alignment = TextAlignmentOptions.Center;
            _tmp.color = color;
            _tmp.textWrappingMode = TextWrappingModes.NoWrap;
            _tmp.outlineWidth = 0.2f;
            _tmp.outlineColor = new Color32(0, 0, 0, 255);

            if (icon != null)
            {
                var i = new GameObject("Icon");
                i.layer = 0;
                i.transform.SetParent(transform, false);
                _icon = i.transform;
                _sr = i.AddComponent<SpriteRenderer>();
                _sr.sprite = icon;
                _sr.sortingOrder = 5;
            }
            Place();
        }

        void Place()
        {
            if (_text == null) return;
            if (_cam == null) _cam = Camera.main;
            float s = 1f;
            if (_cam != null)
            {
                transform.rotation = _cam.transform.rotation;
                float d = Vector3.Distance(_cam.transform.position, transform.position);
                s = Mathf.Clamp(d / RefDistance, 0.25f, 2.5f);
            }
            // em height of TextMeshPro world text = 0.1 * fontSize: aim for a quarter of the body height
            float k = _height * 0.25f / (0.1f * 3f) * s;
            _text.localScale = Vector3.one * k;
            if (_icon != null && _sr != null && _sr.sprite != null)
            {
                float want = _height * 0.30f * s;                              // icon width in the world
                float w = Mathf.Max(0.0001f, _sr.sprite.bounds.size.x);
                _icon.localScale = Vector3.one * (want / w);
                _icon.localPosition = new Vector3(0f, want * 0.95f, 0f);        // above the text
            }
        }

        void LateUpdate()
        {
            if (_text == null) { Destroy(gameObject); return; }
            _age += Time.deltaTime;
            float u = Mathf.Clamp01(_age / Lifetime);
            transform.position = _start + Vector3.up * (_height * 0.55f * u);
            Place();
            float a = u < 0.65f ? 1f : 1f - (u - 0.65f) / 0.35f;
            if (_tmp != null) { var c = _tmp.color; c.a = a; _tmp.color = c; }
            if (_sr != null) { var c = _sr.color; c.a = a; _sr.color = c; }
            if (_age >= Lifetime) Destroy(gameObject);
        }
    }
}