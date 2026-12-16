// File: Assets/Scripts/Game/GameController.Vault.cs
using Economy;
using Fighters;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// The Inventory's connection to the game loop (GameController is a partial class): the "Inventory" button on the hub opens the 2D window
    /// or, when the shop is set to the AR stall in Settings, the treasure table (ArVaultStage) where the hub stage stands. Showcase only:
    /// nothing is bought or used. It shares the shop's "busy" flag and hidden-stage slot, because the two are never open together.
    /// </summary>
    public sealed partial class GameController
    {
        [Header("AR Inventory")]
        [Tooltip("The treasure table (made by Tools > Kaiju > Shop > Set Up AR Inventory). Leave empty and the table is built from simple boxes.")]
        [SerializeField] ArVaultStage arVaultPrefab;

        ArVaultStage _vaultStage;       // the AR Inventory on the table, if open

        // Called from ShopInit / ShopShutdown.
        void VaultInit()
        {
            if (_shopUi == null) return;
            _shopUi.VaultRequested += OnVaultRequested;
            _shopUi.VaultClosed += OnVaultClosed;
            _shopUi.VaultArLeave += OnVaultArLeave;
        }

        void VaultShutdown()
        {
            if (_vaultStage != null) { Destroy(_vaultStage.gameObject); _vaultStage = null; }
            if (_shopUi == null) return;
            _shopUi.VaultRequested -= OnVaultRequested;
            _shopUi.VaultClosed -= OnVaultClosed;
            _shopUi.VaultArLeave -= OnVaultArLeave;
        }

        void OnVaultRequested()
        {
            if (_state != GameState.Hub || _shopBusy) return;
            if (ShopSettings.IsAr)
            {
                if (TryOpenArVault()) return;
                _shopUi.Toast("The AR Inventory is not ready. Opening the menu instead.", new Color(1f, 0.82f, 0.25f, 1f));
            }
            _shopBusy = true;
            _ui.HideAll();
            _shopUi.OpenVault();
        }

        void OnVaultClosed()
        {
            _shopBusy = false;
            if (_state == GameState.Hub) ShowHubUi(FighterSession.PlayerFighter);
        }

        bool TryOpenArVault()
        {
            if (_placer == null || !_placer.HasPlacement) return false;
            _vaultStage = ArVaultStage.Begin(_placer, arVaultPrefab);
            if (_vaultStage == null) return false;

            _vaultStage.BlockTap = _shopUi.IsPointerOverVaultHud;
            _vaultStage.ItemSelected += _shopUi.SetVaultArSelection;
            _vaultStage.ItemDeselected += OnVaultDeselected;
            _shopBusy = true;
            _ui.HideAll();
            _shopHiddenStage = _placer.CurrentStage;
            if (_shopHiddenStage != null) _shopHiddenStage.SetActive(false);
            _shopUi.OpenVaultAr();
            if (debugLogs) Debug.Log("[Game] AR Inventory opened (" + (arVaultPrefab != null ? "prefab" : "built from boxes") + ").");
            return true;
        }

        void OnVaultDeselected()
        {
            if (_shopUi != null) _shopUi.SetVaultArSelection(null, ItemQuality.Normal);
        }

        void OnVaultArLeave()
        {
            if (_vaultStage != null)
            {
                _vaultStage.ItemSelected -= _shopUi.SetVaultArSelection;
                _vaultStage.ItemDeselected -= OnVaultDeselected;
                Destroy(_vaultStage.gameObject);
                _vaultStage = null;
            }
            _shopUi.CloseVaultAr();
            if (_shopHiddenStage != null) _shopHiddenStage.SetActive(true);
            _shopHiddenStage = null;
            _shopBusy = false;
            if (_state == GameState.Hub) ShowHubUi(FighterSession.PlayerFighter);
        }
    }
}
