using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;

namespace Fighters
{
    /// <summary>
    /// The real numbers of a skill at a given talent rank, for the Talent pages.
    /// Reads the SkillDefinition and TalentRules.RankMultiplier, so it always matches what SkillRunner does in a fight.
    /// Only the numbers SkillRunner scales by rank change; chances, cooldowns, durations, thresholds and uses stay the same at every rank.
    ///  - Effects(d, rank): short list, e.g. "+30% damage" (the "next rank" line on the page).
    ///  - DescriptionAt(d, rank): the skill's own description with its numbers rewritten for that rank
    ///    ("reduces incoming damage by 30%" becomes "... by 45%" at rank 2). Scaled numbers the text does not mention are added in brackets.
    ///  - GrowsWithRank(d): false for skills with nothing that scales (Last Stand, Fleshless ...): those stop at rank 1 (TalentRules.MaxRankOf).
    /// </summary>
    public static class TalentText
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        /// <summary>SkillRunner caps how much shorter a flinch can get (StaggerFactor never goes below 0.2).</summary>
        const float StaggerCap = 0.8f;

        // a number in the text: "30%", "1.5 %", "10 percentage points", "+30 points", or the word "double"
        static readonly Regex NumberInText = new Regex(@"(\d+(?:\.\d+)?)(\s*(?:%|percentage points?|percent|points?))|\b(double)\b", RegexOptions.IgnoreCase);

        sealed class Part { public string field; public float value; public string phrase; }

        /// <summary>Every number on the skill that grows with rank, with its value at this multiplier and how to say it.</summary>
        static List<Part> Parts(SkillDefinition d, float mul)
        {
            var p = new List<Part>();
            if (d == null) return p;
            if (d.damageDealt != 0f)
            {
                string ph;
                if (d.damageSpread > 0f) ph = "damage " + Pct(-d.damageSpread * mul) + " to " + Pct(d.damageDealt * mul);
                else if (d.perMissingHealthStep > 0f) ph = Pct(d.damageDealt * mul) + " damage per " + Num(d.perMissingHealthStep * 100f) + "% health missing";
                else if (d.perAllySameModel) ph = Pct(d.damageDealt * mul) + " damage per ally of its kind nearby";
                else ph = Pct(d.damageDealt * mul) + " damage";
                Add(p, "damageDealt", d.damageDealt * mul, ph);
                if (d.damageSpread > 0f) Add(p, "damageSpread", d.damageSpread * mul, null);   // said together with damageDealt
            }
            if (d.damageTaken != 0f) Add(p, "damageTaken", d.damageTaken * mul, "damage taken " + Pct(d.damageTaken * mul));
            if (d.attackSpeed != 0f) Add(p, "attackSpeed", d.attackSpeed * mul, "attack speed " + Pct(d.attackSpeed * mul));
            if (d.moveSpeed != 0f) Add(p, "moveSpeed", d.moveSpeed * mul, "movement speed " + Pct(d.moveSpeed * mul));
            if (d.dodge != 0f) Add(p, "dodge", d.dodge * mul, "dodge " + Points(d.dodge * mul));
            if (d.poise != 0f) Add(p, "poise", d.poise * mul, "poise " + Points(d.poise * mul));
            if (d.staggerReduction != 0f)
            {
                float v = Mathf.Min(d.staggerReduction * mul, StaggerCap);
                Add(p, "staggerReduction", v, "flinches " + Num(v * 100f) + "% shorter");
            }
            if (d.maxHealth != 0f) Add(p, "maxHealth", d.maxHealth * mul, "maximum health " + Pct(d.maxHealth * mul));
            if (d.regenPerSecond != 0f) Add(p, "regenPerSecond", d.regenPerSecond * mul, "regains " + Num(d.regenPerSecond * mul * 100f) + "% of maximum health per second");
            if (d.healPercentMax != 0f) Add(p, "healPercentMax", d.healPercentMax * mul, "heals " + Num(d.healPercentMax * mul * 100f) + "% of maximum health");
            if (d.shieldPercentMax != 0f) Add(p, "shieldPercentMax", d.shieldPercentMax * mul, "shield of " + Num(d.shieldPercentMax * mul * 100f) + "% of maximum health");
            if (d.lifeSteal != 0f) Add(p, "lifeSteal", d.lifeSteal * mul, "life steal " + Num(d.lifeSteal * mul * 100f) + "%");
            if (d.reflect != 0f) Add(p, "reflect", d.reflect * mul, "reflects " + Num(d.reflect * mul * 100f) + "% of damage taken");
            if (d.damageOverTime != 0f) Add(p, "damageOverTime", d.damageOverTime * mul, "burns " + Num(d.damageOverTime * mul * 100f) + "% of the hit each second");
            if (d.critChance != 0f) Add(p, "critChance", d.critChance * mul, "critical chance " + Points(d.critChance * mul));
            if (d.critDamage != 0f) Add(p, "critDamage", d.critDamage * mul, "critical damage " + Pct(d.critDamage * mul));
            if (d.critDamageTaken != 0f) Add(p, "critDamageTaken", d.critDamageTaken * mul, "critical hits taken " + Pct(d.critDamageTaken * mul));
            if (d.healingTaken != 0f)
            {
                float v = Mathf.Max(d.healingTaken * mul, -1f);
                Add(p, "healingTaken", v, v <= -1f ? "no healing" : "healing received " + Pct(v));
            }
            if (d.damageTakenBlunt != 0f) Add(p, "damageTakenBlunt", d.damageTakenBlunt * mul, "blunt damage taken " + Pct(d.damageTakenBlunt * mul));
            if (d.damageTakenSharp != 0f) Add(p, "damageTakenSharp", d.damageTakenSharp * mul, "sharp damage taken " + Pct(d.damageTakenSharp * mul));
            if (d.proficiencyDamage != 0f) Add(p, "proficiencyDamage", d.proficiencyDamage * mul, "weapon proficiency bonus " + Pct(d.proficiencyDamage * mul));
            if (d.pickupSpeed != 0f) Add(p, "pickupSpeed", d.pickupSpeed * mul, "weapon pick-up speed " + Pct(d.pickupSpeed * mul));
            if (d.drawsAggro != 0f && d.trigger == SkillTrigger.Passive)
                Add(p, "drawsAggro", d.drawsAggro * mul, d.drawsAggro > 0f ? "enemies pick it " + Num(d.drawsAggro * mul * 100f) + "% later"
                                                                         : "enemies pick it " + Num(-d.drawsAggro * mul * 100f) + "% sooner");
            return p;
        }

        static void Add(List<Part> p, string field, float value, string phrase) { p.Add(new Part { field = field, value = value, phrase = phrase }); }

        /// <summary>True when a higher rank changes anything on this skill.</summary>
        public static bool GrowsWithRank(SkillDefinition d) { return d != null && (d.HasTopRank || Parts(d, 1f).Count > 0); }

        /// <summary>What the skill gives at this rank, e.g. "+30% damage". Empty when nothing on the skill grows with rank.</summary>
        public static string Effects(SkillDefinition d, int rank)
        {
            if (d == null) return "";
            if (rank >= TalentRules.MaxRank && d.HasTopRank) return TopRankEffects(d);
            return Join(d, Parts(d, TalentRules.RankMultiplier(Mathf.Max(1, rank))), null);
        }

        /// <summary>
        /// The description as it reads at this rank. Rank 1 (or a skill that does not grow) = the description as written.
        /// Higher ranks: every number in the text that belongs to a scaled value is rewritten; thresholds ("below 30% health"),
        /// chances and times stay. A scaled value the text never mentions is added in brackets at the end.
        /// </summary>
        public static string DescriptionAt(SkillDefinition d, int rank)
        {
            if (d == null) return "";
            string text = d.description ?? "";
            if (rank <= 1 || !GrowsWithRank(d)) return text;
            if (rank >= TalentRules.MaxRank && d.HasTopRank) return TopRankDescription(d);

            var baseParts = Parts(d, 1f);
            var nowParts = Parts(d, TalentRules.RankMultiplier(rank));
            var used = new HashSet<string>();

            // numbers in the text that do NOT grow: health thresholds, chances, steps, self damage, health left after a fatal blow
            var fixedValues = new List<float>();
            if (d.trigger == SkillTrigger.HealthBelow) fixedValues.Add(d.triggerValue * 100f);
            if (d.condition == SkillCondition.SelfHealthBelow || d.condition == SkillCondition.TargetHealthBelow) fixedValues.Add(d.conditionValue * 100f);
            if (d.chance < 1f) fixedValues.Add(d.chance * 100f);
            if (d.perMissingHealthStep > 0f) fixedValues.Add(d.perMissingHealthStep * 100f);
            if (d.fatalLeavesHealth > 0f) fixedValues.Add(d.fatalLeavesHealth * 100f);
            if (d.selfDamagePerSecond > 0f) fixedValues.Add(d.selfDamagePerSecond * 100f);

            var sb = new StringBuilder();
            int last = 0;
            foreach (Match m in NumberInText.Matches(text))
            {
                string replacement = null;
                int from = m.Index, to = m.Index + m.Length;

                if (m.Groups[3].Success)
                {
                    // "double damage" = damage dealt +100%
                    if (Mathf.Abs(d.damageDealt - 1f) < 0.001f && !used.Contains("damageDealt"))
                    {
                        replacement = Num((1f + Value(nowParts, "damageDealt")) * 100f) + "%";
                        used.Add("damageDealt");
                    }
                }
                else
                {
                    float x = float.Parse(m.Groups[1].Value, Inv);
                    int start = Mathf.Max(0, m.Index - 14);
                    string before = text.Substring(start, m.Index - start).ToLowerInvariant();
                    string after = text.Substring(to, Mathf.Min(8, text.Length - to)).ToLowerInvariant();
                    bool isFixed = false;
                    foreach (var f in fixedValues) if (Same(f, x)) isFixed = true;
                    bool fixedByWords = before.Contains("below") || before.Contains("under") || before.Contains("above") || after.StartsWith(" chance");

                    float factor;
                    Part hit = Find(baseParts, d, x, out factor);
                    if (hit != null && !(isFixed && fixedByWords))
                    {
                        float now = Value(nowParts, hit.field);
                        float shown = factor < 0f ? (1f + now) * 100f : Mathf.Abs(now) * factor * 100f;   // factor < 0: "150% damage" (the whole hit)
                        replacement = Num(shown);
                        to = m.Groups[1].Index + m.Groups[1].Length;   // keep the "%" / " points" as written
                        used.Add(hit.field);
                    }
                }

                if (replacement != null)
                {
                    sb.Append(text, last, from - last).Append(replacement);
                    last = to;
                }
            }
            sb.Append(text, last, text.Length - last);

            // scaled numbers the text never mentions ("deals additional damage ...")
            if (used.Contains("damageDealt")) used.Add("damageSpread");
            string extra = Join(d, nowParts, used);
            if (extra.Length > 0) sb.Append(" (").Append(extra).Append(')');
            return sb.ToString();
        }

        // ------------------------------------------------------------------ skills with their own rank 2 numbers ('Top talent rank' fields)
        static string TopRankEffects(SkillDefinition d)
        {
            var list = new List<string>();
            if (d.topRankChance > 0f) list.Add(Num(d.topRankChance * 100f) + "% chance");
            if (d.topRankFatalLeavesHealth > 0f) list.Add("survives on " + Num(d.topRankFatalLeavesHealth * 100f) + "% health");
            if (d.topRankFatalGraceSeconds > 0f) list.Add("keeps fighting for " + Num(d.topRankFatalGraceSeconds) + " seconds");
            if (d.topRankDamageDealt > 0f) list.Add(Pct(d.topRankDamageDealt) + " damage");
            if (d.topRankUnflinching) list.Add("cannot be flinched or interrupted at all");
            return string.Join(", ", list.ToArray());
        }

        /// <summary>The description with the rank 2 numbers put in where the rank 1 numbers are ("with 1 HP" becomes "with 50% health"); anything the text does not mention goes in brackets.</summary>
        static string TopRankDescription(SkillDefinition d)
        {
            if (d.topRankUnflinching) return "Cannot be flinched or interrupted at all.";   // says it plainly instead of 'most staggering'
            string text = d.description ?? "";
            var extra = new List<string>();

            if (d.topRankChance > 0f)
            {
                string now = Num(d.topRankChance * 100f) + "%";
                if (!Swap(ref text, @"\b" + Regex.Escape(Num(d.chance * 100f)) + "%", now) && !Swap(ref text, @"\ba small chance\b", "a " + now + " chance"))
                    extra.Add(now + " chance");
            }
            if (d.topRankFatalLeavesHealth > 0f)
            {
                string now = Num(d.topRankFatalLeavesHealth * 100f);
                bool done = d.fatalLeavesHealth > 0f
                    ? Swap(ref text, @"\b" + Regex.Escape(Num(d.fatalLeavesHealth * 100f)) + "%", now + "%")
                    : Swap(ref text, @"\b1\s?(HP|health)\b", now + "% health");
                if (!done) extra.Add("survives on " + now + "% health");
            }
            if (d.topRankFatalGraceSeconds > 0f)
            {
                string now = Num(d.topRankFatalGraceSeconds);
                if (!Swap(ref text, @"\b" + Regex.Escape(Num(d.fatalGraceSeconds)) + @"(?=\s?(seconds?|s)\b)", now))
                    extra.Add("keeps fighting for " + now + " seconds");
            }
            if (d.topRankDamageDealt > 0f)
            {
                string now = Num(d.topRankDamageDealt * 100f) + "%";
                if (!(d.damageDealt > 0f && Swap(ref text, @"\b" + Regex.Escape(Num(d.damageDealt * 100f)) + "%", now)))
                    extra.Add(Pct(d.topRankDamageDealt) + " damage");
            }
            if (extra.Count > 0) text += " (" + string.Join(", ", extra.ToArray()) + ")";
            return text;
        }

        /// <summary>Replaces the first match; false when there is none.</summary>
        static bool Swap(ref string text, string pattern, string with)
        {
            var re = new Regex(pattern, RegexOptions.IgnoreCase);
            if (!re.IsMatch(text)) return false;
            text = re.Replace(text, with.Replace("$", "$$"), 1);
            return true;
        }

        /// <summary>The part whose rank-1 number is x as written in the text. factor: 1 = the value, n = n stacks or seconds, -1 = the whole hit (100% + bonus).</summary>
        static Part Find(List<Part> parts, SkillDefinition d, float x, out float factor)
        {
            foreach (var p in parts) if (Same(Mathf.Abs(p.value) * 100f, x)) { factor = 1f; return p; }
            foreach (var p in parts)
            {
                if (d.maxStacks > 1 && Same(Mathf.Abs(p.value) * d.maxStacks * 100f, x)) { factor = d.maxStacks; return p; }                         // "up to 20%"
                if (p.field == "regenPerSecond" && d.duration > 0f && Same(Mathf.Abs(p.value) * d.duration * 100f, x)) { factor = d.duration; return p; } // "15% over 5 seconds"
                if (p.field == "damageDealt" && p.value > 0f && Same((1f + p.value) * 100f, x)) { factor = -1f; return p; }                             // "deals 150% damage"
            }
            factor = 1f;
            return null;
        }

        static float Value(List<Part> parts, string field)
        {
            foreach (var p in parts) if (p.field == field) return p.value;
            return 0f;
        }

        static string Join(SkillDefinition d, List<Part> parts, HashSet<string> skip)
        {
            var list = new List<string>();
            foreach (var p in parts) if (p.phrase != null && (skip == null || !skip.Contains(p.field))) list.Add(p.phrase);
            if (list.Count == 0) return "";
            string text = string.Join(", ", list.ToArray());
            if (d.appliesTo == SkillTarget.Target || d.appliesTo == SkillTarget.Enemies) text = "enemy " + text;
            else if (d.appliesTo == SkillTarget.Allies) text = "allies " + text;
            if (d.maxStacks > 1) text += " per stack";
            return text;
        }

        static bool Same(float a, float b) { return Mathf.Abs(a - b) < 0.05f; }
        static string Pct(float v) { return (v >= 0f ? "+" : "-") + Num(Mathf.Abs(v) * 100f) + "%"; }
        static string Points(float v) { return (v >= 0f ? "+" : "-") + Num(Mathf.Abs(v) * 100f) + " points"; }
        static string Num(float v) { return Mathf.Abs(v).ToString("0.#", Inv); }
    }
}
