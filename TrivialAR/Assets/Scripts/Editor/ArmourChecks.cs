#if UNITY_EDITOR
using System.Collections.Generic;
using Fighters;
using UnityEditor;
using UnityEngine;

// Put in Assets/Scripts/Editor/
// Menu: Tools > Kaiju > Testing > Armour Checks
// The automated checks for the two-layer Armour and Magical Resistance systems (stats overhaul). Pure maths on a default StatTuning (K 100, cap 50%),
// so the result does not depend on what the Resources asset is set to. Reads and writes nothing. Safe to run any number of times.
namespace KaijuTools
{
    public static class ArmourChecks
    {
        [MenuItem("Tools/Kaiju/Testing/Armour Checks")]
        public static void Run()
        {
            var t = ScriptableObject.CreateInstance<StatTuning>();   // the defaults: K 100, cap 0.5, no per-level K
            var r = new List<string>();
            int fails = 0;
            System.Action<string, bool> check = (name, ok) => { r.Add((ok ? "PASS  " : "FAIL  ") + name); if (!ok) fails++; };
            System.Func<float, float, bool> near = (a, b) => Mathf.Abs(a - b) < 1e-4f;

            float Raw(float armour) { return StatTuning.RawArmourReduction(armour, 1, t); }

            // 1. zero armour
            check("zero Armour gives zero reduction", near(StatTuning.ArmourFactor(0f, 1, 0f, 0f, false, t), 1f) && near(StatTuning.ArmourFactor(0f, 1, 0f, 0f, true, t), 1f));

            // 2. the 50% cap on ordinary hits, across a wide range
            bool capped = true;
            foreach (float a in new[] { 0f, 25f, 50f, 100f, 150f, 300f, 1000f, 100000f })
                capped &= StatTuning.ArmourFactor(a, 1, 0f, 0f, false, t) >= 0.5f - 1e-5f;
            check("ordinary physical reduction never exceeds 50%", capped);

            // 3. and 4. bypass protection: zero up to raw 50%, then rising (table from the design brief)
            check("Bypass Protection is 0 up to 100 Armour", near(StatTuning.BypassProtection(Raw(25f), t), 0f) && near(StatTuning.BypassProtection(Raw(100f), t), 0f));
            check("Bypass Protection grows: 150 -> 10%, 300 -> 25%, 1000 -> 40.9%",
                  near(StatTuning.BypassProtection(Raw(150f), t), 0.1f) && near(StatTuning.BypassProtection(Raw(300f), t), 0.25f)
                  && Mathf.Abs(StatTuning.BypassProtection(Raw(1000f), t) - 0.40909f) < 1e-3f);

            // 5. and 6. and 7. ordinary hits use only the standard layer, ignoring hits only the bypass layer, never both
            float ordinary = StatTuning.ArmourFactor(300f, 1, 0f, 0f, false, t);
            float ignoring = StatTuning.ArmourFactor(300f, 1, 0f, 0f, true, t);
            check("ordinary hit on 300 Armour takes 50% (200 -> 100)", near(200f * ordinary, 100f));
            check("Armour-ignoring hit on 300 Armour takes 75% (200 -> 150)", near(200f * ignoring, 150f));
            check("the two layers are never multiplied together", !near(ignoring, 0.5f * 0.75f) && !near(ordinary, 0.5f * 0.75f));

            // 8. penetration lowers effective Armour: 50% of 300 = 150 -> raw 60%, standard 50%, bypass 10%
            float eff = StatTuning.EffectiveArmour(300f, 0f, 0.5f);
            check("50% penetration on 300 Armour = 150 effective (raw 60%, standard 50%, bypass 10%)",
                  near(eff, 150f) && near(Raw(eff), 0.6f) && near(StatTuning.StandardReduction(Raw(eff), t), 0.5f) && near(StatTuning.BypassProtection(Raw(eff), t), 0.1f));
            check("flat penetration is taken off first, never below 0", near(StatTuning.EffectiveArmour(100f, 40f, 0.5f), 30f) && near(StatTuning.EffectiveArmour(10f, 40f, 0f), 0f));

            // 9. ignoring Armour keeps bypass protection (it is not Armour set to 0)
            check("ignoring Armour does not erase Bypass Protection", StatTuning.ArmourFactor(1000f, 1, 0f, 0f, true, t) < 1f - 0.4f);

            // 10. magical damage uses Resistance only
            check("magical damage ignores Armour (0 Resistance = full damage, whatever the Armour)", near(StatTuning.ResistanceFactor(0f, 1, 0f, 0f, false, t), 1f));
            check("100 Resistance halves magic", near(StatTuning.ResistanceFactor(100f, 1, 0f, 0f, false, t), 0.5f));

            // Magical Resistance: the same two layers as Armour
            System.Func<float, bool, float> res = (v, ig) => StatTuning.ResistanceFactor(v, 1, 0f, 0f, ig, t);
            bool resCapped = true;
            foreach (float v in new[] { 0f, 50f, 150f, 300f, 1000f, 100000f }) resCapped &= res(v, false) >= 0.5f - 1e-5f;
            check("ordinary magical reduction never exceeds 50%", resCapped);
            check("Resistance Bypass Protection is 0 up to 100 Resistance", near(res(25f, true), 1f) && near(res(100f, true), 1f));
            check("Resistance Bypass Protection grows: 150 -> 10%, 300 -> 25%", near(res(150f, true), 0.9f) && near(res(300f, true), 0.75f));
            check("magic on 300 Resistance: ordinary 200 -> 100, ignoring 200 -> 150 (never both)",
                  near(200f * res(300f, false), 100f) && near(200f * res(300f, true), 150f) && !near(res(300f, true), 0.375f));
            check("50% Resistance penetration on 300 = 150 effective (ordinary 50%, ignoring 10%)",
                  near(StatTuning.ResistanceFactor(300f, 1, 0.5f, 0f, false, t), 0.5f) && near(StatTuning.ResistanceFactor(300f, 1, 0.5f, 0f, true, t), 0.9f));
            check("ignoring Resistance does not erase its Bypass Protection", res(1000f, true) < 0.6f);
            t.resistanceK = 200f;
            check("Resistance has its own constant (Resistance K 200: 200 Resistance halves magic, Armour K unchanged)",
                  near(res(200f, false), 0.5f) && near(StatTuning.ArmourFactor(100f, 1, 0f, 0f, false, t), 0.5f));
            t.resistanceK = 100f;

            // 11. other layers multiply on top, unchanged
            check("block (x0.4) still applies after the Armour cap", near(StatTuning.ArmourFactor(1000f, 1, 0f, 0f, false, t) * 0.4f, 0.2f));

            // 12. no invalid numbers
            bool valid = true;
            foreach (float a in new[] { -50f, 0f, float.MaxValue / 4f })
                foreach (bool ig in new[] { false, true })
                {
                    float f = StatTuning.ArmourFactor(a, 1, 1f, 1e9f, ig, t);
                    valid &= !float.IsNaN(f) && !float.IsInfinity(f) && f > 0f && f <= 1f;
                }
            foreach (bool ig in new[] { false, true })
            {
                float f = StatTuning.ResistanceFactor(-10f, 1, 2f, 1e9f, ig, t);
                valid &= !float.IsNaN(f) && f > 0f && f <= 1f;
            }
            check("no negative damage, NaN or division problems", valid);

            Object.DestroyImmediate(t);
            Debug.Log("[Armour] " + (fails == 0 ? "All " + r.Count + " checks passed." : fails + " of " + r.Count + " checks FAILED.") + "\n" + string.Join("\n", r.ToArray()));
        }
    }
}
#endif
