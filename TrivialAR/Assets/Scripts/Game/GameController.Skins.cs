// File: Assets/Scripts/Game/GameController.Skins.cs
using Fighters;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// The "Look" button on the Hero page: a hero whose archetype has more than one model (4GTN Pristine / Forgotten, Farmer male / female,
    /// see FighterSkins) can switch between them. Only the model and the name change: level, stats, skills, talents, quality, history stay.
    /// The new name fits the new model (a female name for the female Farmer, another machine name for the other 4GTN).
    /// </summary>
    public sealed partial class GameController
    {
        // The other look of the active hero, if there is one with a fighter prefab. Shown on the Hero page as the "Look" button.
        bool HeroNextSkin(FighterData f, out string modelId, out string label)
        {
            modelId = label = null;
            if (f == null || catalog == null || !FighterSkins.TryNext(f.modelId, out modelId, out label)) return false;
            var m = catalog.Find(modelId);
            return m != null && m.playerPrefab != null;
        }

        void OnHeroSkin()
        {
            if (!BookReady()) return;
            var f = FighterSession.PlayerFighter;
            string next, label;
            if (!HeroNextSkin(f, out next, out label)) return;
            string newName = SkinName(f, next);
            string q = "Change " + f.displayName + " to the " + label + " look?\nThe new name will be " + newName + ". Everything else stays the same.";
            ConfirmOverBook(q, "Change look", () => CloseBookThen(() => ApplySkin(f, next, newName)));
        }

        // A name that fits the new model and is not the old one.
        string SkinName(FighterData f, string modelId)
        {
            var gender = catalog != null ? catalog.GenderOf(modelId, FighterSide.Player) : FighterGender.NotSet;
            var rng = new System.Random();
            string n = f.displayName;
            for (int i = 0; i < 20 && (n == f.displayName || FirstWord(n) == FirstWord(f.displayName)); i++)
                n = FighterGenerator.RollName(gender, rng, true);
            return n;
        }

        static string FirstWord(string s) { return string.IsNullOrEmpty(s) ? "" : s.Split(' ')[0]; }

        void ApplySkin(FighterData f, string modelId, string newName)
        {
            if (f == null || f != FighterSession.PlayerFighter) { ReturnAfterBook(); return; }
            string oldName = f.displayName;
            f.modelId = modelId;
            f.displayName = newName;
            CodexRecruitHero();
            if (_save == null) _save = new SaveData();
            _save.hasFighter = true;
            _save.fighter = f;
            SaveSystem.Save(_save);
            if (debugLogs) Debug.Log("[Game] " + oldName + " changed look to " + modelId + " and is now called " + newName + ".");
            EnterHub();
            if (_shopUi != null) _shopUi.Toast(oldName + " is now " + newName + ".", new Color(1f, 0.82f, 0.25f, 1f));
        }
    }
}
