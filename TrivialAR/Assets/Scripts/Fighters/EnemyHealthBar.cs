// File: Assets/Scripts/Fighters/EnemyHealthBar.cs
using Core;
using UnityEngine;

namespace Fighters
{
    /// <summary>
    /// Expansion Arena: a thin health bar over an enemy's head, in place of the name label (heroes keep theirs). Two flat sprites built in
    /// code, children of the fighter, so the bar follows the fighter, the arena's scale and a champion's size, and goes when the fighter goes.
    /// Redrawn only when the health changes; hidden on death. Added by ArenaFighterSpawner.SpawnReinforcement; numbers on ExpansionSettings.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class EnemyHealthBar : MonoBehaviour
    {
        static Sprite _centred, _fromLeft;   // one white unit square each, shared by every bar

        Health _health;
        Transform _bar, _fill;
        Camera _cam;
        float _width, _thickness;

        public void Build(ExpansionSettings s, bool champion)
        {
            if (_bar != null || s == null) return;
            _health = GetComponent<Health>();
            if (_health == null) return;

            _width = Mathf.Max(0.1f, s.enemyBarWidth) * (champion ? Mathf.Max(0.1f, s.championBarWidthMul) : 1f);
            _thickness = Mathf.Max(0.02f, s.enemyBarThickness);

            _bar = new GameObject("EnemyHealthBar").transform;
            _bar.gameObject.layer = 0;   // Default, like the name labels: the portrait cameras do not draw it
            _bar.SetParent(transform, false);
            _bar.localPosition = new Vector3(0f, FighterNameplate.TopOfHead(transform, 2.15f) + s.enemyBarGap, 0f);

            if (_centred == null) _centred = Square(new Vector2(0.5f, 0.5f));
            if (_fromLeft == null) _fromLeft = Square(new Vector2(0f, 0.5f));
            float rim = _thickness * 0.35f;
            Part("Back", _centred, s.enemyBarBack, 10).localScale = new Vector3(_width + rim, _thickness + rim, 1f);
            _fill = Part("Fill", _fromLeft, champion ? s.championBarFill : s.enemyBarFill, 11);
            _fill.localPosition = new Vector3(-_width * 0.5f, 0f, 0f);

            _health.OnHealthChanged += Show;
            Show(_health.CurrentHP, _health.MaxHP);
        }

        static Sprite Square(Vector2 pivot)
        {
            var t = Texture2D.whiteTexture;
            var sprite = Sprite.Create(t, new Rect(0f, 0f, t.width, t.height), pivot, t.width, 0, SpriteMeshType.FullRect);
            sprite.hideFlags = HideFlags.DontSave;
            return sprite;
        }

        Transform Part(string partName, Sprite sprite, Color colour, int order)
        {
            var go = new GameObject(partName);
            go.layer = 0;
            go.transform.SetParent(_bar, false);
            var r = go.AddComponent<SpriteRenderer>();
            r.sprite = sprite;
            r.color = colour;
            r.sortingOrder = order;
            return go.transform;
        }

        // Hidden with SetActive, never with Renderer.enabled: FighterArrival switches the renderers off and on while the fighter drops in.
        void Show(float current, float max)
        {
            if (_bar == null) return;
            bool alive = current > 0f;
            if (_bar.gameObject.activeSelf != alive) _bar.gameObject.SetActive(alive);
            if (alive) _fill.localScale = new Vector3(_width * Mathf.Clamp01(current / Mathf.Max(0.0001f, max)), _thickness, 1f);
        }

        void LateUpdate()
        {
            if (_bar == null || !_bar.gameObject.activeSelf) return;
            if (_cam == null) _cam = Camera.main;
            if (_cam != null) _bar.rotation = _cam.transform.rotation;
        }

        void OnDestroy()
        {
            if (_health != null) _health.OnHealthChanged -= Show;
        }
    }
}
