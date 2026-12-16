using Characters;
using Combat;
using Core;
using UnityEngine;

namespace Fighters
{
    /// <summary>Put on a spawned fighter. Pushes FighterData into the components that use it.</summary>
    [DisallowMultipleComponent]
    public sealed class FighterIdentity : MonoBehaviour
    {
        public FighterData Data { get; private set; }
        /// <summary>The id of the archetype applied (empty when none). Used by Weaponary.WeaponAffinity (a hero's own weapon).</summary>
        public string ArchetypeId { get; private set; }

        public void Apply(FighterData d, bool debugLogs = false, ArchetypeDefinition archetype = null)
        {
            Data = d;
            ArchetypeId = archetype != null ? archetype.Id : "";
            gameObject.name = d.displayName + " (" + d.modelId + ")";

            // Team layer on the whole hierarchy. The portrait cameras only render their team's layer, and most
            // fighter prefabs only have the ROOT on that layer (the meshes are on Default), so portraits were empty.
            var ai = GetComponent<MeleeAI>();
            int layer = LayerMask.NameToLayer(ai != null && ai.team == Team.Enemy ? "Enemy" : "Main");
            if (layer >= 0) SetLayerRecursive(transform, layer);
            else Debug.LogWarning("[FighterIdentity] Layer 'Main' or 'Enemy' not found in Project Settings > Tags and Layers.", this);

            SetupPortraitAnchor(debugLogs);

            // Stats (fighter prefabs don't have this component yet, so add it)
            var stats = GetComponent<CharacterStats>();
            if (stats == null) stats = gameObject.AddComponent<CharacterStats>();
            stats.MIGHT = d.might;
            stats.EGO = d.ego;
            stats.EDUCATION = d.education;
            stats.INSIGHT = d.insight;
            stats.LUCK = d.luck;
            stats.Level = Mathf.Max(1, d.level);

            // Max HP: archetype base + MIGHT + historical growth (stats overhaul; GrowthRules)
            var hp = GetComponent<Health>();
            if (hp != null)
            {
                hp.maxHP = StatRules.MaxHP(d, archetype);
                hp.ResetHP();
            }

            // Power, armour and resistance (stats overhaul): base + growth, read by the damage code when StatTuning is on
            FighterStats.Attach(gameObject, d, archetype);

            // Archetype (class) modifiers: only for models whose archetype has any. Same path for the hero, allies and opponents.
            var fx = ArchetypeEffects.Attach(gameObject, archetype, d.level);
            if (fx != null && hp != null && !Mathf.Approximately(fx.HealthMul, 1f))
            {
                hp.maxHP = hp.maxHP * fx.HealthMul;
                hp.ResetHP();
            }

            // Skills (the archetype's innate ones, learned ones, or all of them while testing). Every fighter gets the runner, so allies can receive buffs.
            var skills = SkillRunner.Attach(gameObject, archetype, d);
            if (skills != null && hp != null && !Mathf.Approximately(skills.MaxHealthMul, 1f))
            {
                hp.maxHP = hp.maxHP * skills.MaxHealthMul;
                hp.ResetHP();
            }

            // Preferred weapon style + INSIGHT -> how far they notice weapons
            var seeker = GetComponent<WeaponSeeker>();
            if (seeker != null)
            {
                seeker.hasPreferredClass = d.hasPreferredClass;
                seeker.preferredClass = d.preferredClass;
                seeker.searchRadius = StatRules.SearchRadius(d);
                seeker.affinityOverride = cls => ProgressionRules.Affinity(d, cls);
            }
        }

        // The portrait camera aims at a child called "HeadAnchor". The hand-placed ones on the prefabs differ per rig
        // (different parent bones, offsets and rotations), so replace them with one that behaves the same for every model.
        void SetupPortraitAnchor(bool debugLogs)
        {
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                if (t != transform && t.name == "HeadAnchor")
                {
                    t.name = "HeadAnchor_Legacy";
                    t.gameObject.SetActive(false);
                }
            }

            var animator = GetComponent<Animator>();
            Transform head = (animator != null && animator.isHuman) ? animator.GetBoneTransform(HumanBodyBones.Head) : null;

            var go = new GameObject("HeadAnchor");
            go.layer = gameObject.layer;
            go.transform.SetParent(transform, false);
            go.AddComponent<PortraitAnchor>().Init(transform, head, debugLogs);
        }

        public static void SetLayerRecursive(Transform t, int layer)
        {
            t.gameObject.layer = layer;
            for (int i = 0; i < t.childCount; i++) SetLayerRecursive(t.GetChild(i), layer);
        }
    }
}
