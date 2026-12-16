// File: Assets/Scripts/Fighters/ArenaFighterSpawner.Expansion.cs
using System.Collections.Generic;
using UnityEngine;

namespace Fighters
{
    /// <summary>
    /// Expansion Arena spawning. The deployed heroes appear in their zones (Close / Mid / Far along the arena's -x side; heroes who share a
    /// zone stand side by side), each with an ExpansionLeash. Enemies are added during the battle by the ExpansionDirector through
    /// SpawnReinforcement: the same Build() as every other fighter, so they drop in through the usual arrival portal (no boss film).
    /// Everyone who comes without a signature loadout gets a random one from the arena's loadout pool, because new enemies keep arriving
    /// long after the weapons on the floor have been picked up. Nothing here runs in the Standard Arena.
    /// </summary>
    public sealed partial class ArenaFighterSpawner
    {
        /// <summary>This arena was spawned as an Expansion Arena.</summary>
        public bool IsExpansionArena { get; private set; }

        readonly System.Random _expansionRng = new System.Random();

        void SpawnExpansionTeam()
        {
            IsExpansionArena = true;
            IsGroup = true;
            var s = ExpansionSettings.Current;
            var team = ExpansionSession.Team;

            // how many heroes share each zone, so they can stand side by side
            var perZone = new int[3];
            foreach (var dep in team) if (dep != null && dep.hero != null) perZone[(int)dep.zone]++;
            var used = new int[3];

            foreach (var dep in team)
            {
                if (dep == null || dep.hero == null) continue;
                int z = (int)dep.zone;
                int n = perZone[z];
                int k = used[z]++;
                float side = (k - (n - 1) * 0.5f) * s.laneSpacing;
                var local = new Vector3(s.ZoneX(dep.zone), groundOffset, side);

                var id = SpawnAt(dep.hero, FighterSide.Player, local, Vector3.right, false);
                if (id == null) continue;

                // Gear: test heroes keep the weapon picked in the settings (or their signature loadout, or a random one).
                // Real heroes: their Armoury loadout; with none, the signature loadout SpawnAt already gave them; otherwise bare hands.
                var holder = id.GetComponent<Weaponary.WeaponHolder>();
                if (dep.testHero)
                {
                    if (dep.startingWeapon != null && holder != null) holder.Equip(dep.startingWeapon);
                    EquipExpansionFallback(id, dep.hero);
                }
                else if (dep.armouryMain != null && holder != null)
                {
                    var loadout = ComposeArmouryLoadout(dep.armouryMain, dep.armouryOff);
                    if (loadout != null) holder.Equip(loadout, new Weaponary.WeaponRoll(dep.armouryMainQuality), new Weaponary.WeaponRoll(dep.armouryOffQuality));
                }

                var leash = id.gameObject.GetComponent<Combat.ExpansionLeash>();
                if (leash == null) leash = id.gameObject.AddComponent<Combat.ExpansionLeash>();
                leash.Init(transform, dep.zone, dep.combatClass, local, s);

                // the active hero is the Player (the HUD's first portrait); everyone else an ally
                if (Player == null || dep.hero == FighterSession.PlayerFighter)
                {
                    if (Player != null) Allies.Add(Player);
                    Player = id;
                }
                else Allies.Add(id);
            }

            if (debugLogs) Debug.Log("[Expansion] Team spawned: " + (Player != null ? 1 : 0) + " + " + Allies.Count + " heroes.");
            TellCombatAndHud();
        }

        /// <summary>
        /// One enemy, now, at an arena-local point (normally on the enemy entry edge). It drops in through the arrival portal and joins the
        /// fight as soon as it lands. Returns null when the model has no enemy prefab.
        /// champion = the wave's champion: bigger by ExpansionSettings.bossSize (scaled now, before its brain's Start measures the body)
        /// and Smart AI. sizeOverride > 0 is used instead of bossSize (the final boss). No boss film, no pause.
        /// </summary>
        public FighterIdentity SpawnReinforcement(FighterData d, Vector3 localPos, bool champion = false, float sizeOverride = 0f)
        {
            if (d == null || !IsExpansionArena) return null;
            localPos.y = groundOffset;
            var id = SpawnAt(d, FighterSide.Enemy, localPos, Vector3.left, false);
            if (id == null) return null;
            if (champion)
            {
                float size = sizeOverride > 0f ? sizeOverride : ExpansionSettings.Current.bossSize;
                if (size > 0f) id.transform.localScale *= size;
                var brain = id.GetComponent<Combat.FighterBrain>();
                if (brain != null) brain.aiTier = Combat.AiTier.Smart;
            }
            EquipExpansionFallback(id, d);
            if (ExpansionSettings.Current.enemyHealthBars)
                id.gameObject.AddComponent<EnemyHealthBar>().Build(ExpansionSettings.Current, champion);
            Foes.Add(id);
            return id;
        }

        /// <summary>
        /// After a pulse (or after the dead were taken off the Foes list): combat looks again. The battle portraits show the heroes only in
        /// the Expansion Arena, so they are not rebuilt for enemies coming and going (BattleUIManager).
        /// </summary>
        public void RefreshCombatAndHud()
        {
            if (!IsExpansionArena) { TellCombatAndHud(); return; }
            var bm = FindFirstObjectByType<Combat.BattleManager>();
            if (bm != null) bm.DiscoverUnits();
        }

        /// <summary>
        /// Armoury1: one loadout from two Armoury pieces (single-weapon definitions). Main alone = a copy of it. A shield in the other hand =
        /// sword-and-shield; a book or a one-handed weapon = dual wield (the left piece adds its share of damage, as in the random loadouts).
        /// The animations come from the loadout pool's templates for that style, like every random loadout. A two-handed main ignores 'off'.
        /// The copy is runtime-only; the definition assets are never changed.
        /// </summary>
        public Weaponary.WeaponDefinition ComposeArmouryLoadout(Weaponary.WeaponDefinition main, Weaponary.WeaponDefinition off)
        {
            var ws = GetComponent<Items.WeaponSpawner>();
            return ComposeArmouryLoadout(main, off, ws != null ? ws.pool : null);
        }

        /// <summary>The same, with the loadout pool given (Camp1: the Armoury preview on the camp stage, where there is no arena).</summary>
        public static Weaponary.WeaponDefinition ComposeArmouryLoadout(Weaponary.WeaponDefinition main, Weaponary.WeaponDefinition off, Weaponary.LoadoutPool pool)
        {
            if (main == null) return null;
            var def = Instantiate(main);
            def.name = main.name;
            def.hideFlags = HideFlags.DontSave;
            if (off == null || main.weaponClass == Weaponary.WeaponClass.TwoHand) return def;

            bool shield = off.category == Weaponary.WeaponCategory.Shield || off.weaponClass == Weaponary.WeaponClass.ShieldOnly;
            def.weaponClass = shield ? Weaponary.WeaponClass.OneHandAndShield : Weaponary.WeaponClass.DualOneHand;
            def.offhandVisualPrefab = off.visualPrefab;
            def.offhandEuler = off.offhandEuler;
            def.offhandOffset = off.offhandOffset;
            def.offhandCategory = off.category;
            def.displayName = main.displayName + " & " + off.displayName;
            def.expansionOnly = main.expansionOnly || off.expansionOnly;
            if (shield) def.baseDamage = main.baseDamage * (pool != null ? pool.shieldDamageFactor : 0.95f);
            else
            {
                def.offhandDamagePart = off.baseDamage * (pool != null ? pool.offhandDamageShare : 0.4f);
                def.baseDamage = main.baseDamage + def.offhandDamagePart;
            }
            var tpl = pool == null ? null : (shield ? pool.shieldTemplate : pool.dualTemplate);
            if (tpl != null)
            {
                def.attackClips = new List<AnimationClip>(tpl.attackClips);
                def.moveset = tpl.moveset;
                def.damageScalar = tpl.damageScalar;
            }
            return def;
        }

        // Nobody fights the endless stream with bare hands: a fighter who still holds nothing gets a loadout from the arena's pool
        // (in the fighting style it prefers, when it has one).
        void EquipExpansionFallback(FighterIdentity id, FighterData d)
        {
            var holder = id != null ? id.GetComponent<Weaponary.WeaponHolder>() : null;
            if (holder == null || holder.IsArmed) return;
            var ws = GetComponent<Items.WeaponSpawner>();
            var pool = ws != null ? ws.pool : null;
            if (pool == null || !pool.HasAnything) return;
            var def = d != null && d.hasPreferredClass ? pool.RollFor(d.preferredClass, _expansionRng) : null;
            if (def == null) def = pool.Roll(_expansionRng);
            if (def != null) holder.Equip(def);
        }

        /// <summary>The living enemies (alive and not yet cleaned up), for the director and the death records.</summary>
        public void LivingFoes(List<FighterIdentity> into)
        {
            into.Clear();
            if (Foes == null) return;
            foreach (var f in Foes)
            {
                if (f == null) continue;
                var hp = f.GetComponent<Core.Health>();
                if (hp != null && !hp.IsDead) into.Add(f);
            }
        }
    }
}
