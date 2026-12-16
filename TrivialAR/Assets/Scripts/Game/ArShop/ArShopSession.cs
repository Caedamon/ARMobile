// File: Assets/Scripts/Game/ArShop/ArShopSession.cs
using System;
using System.Collections.Generic;
using AR;
using Combat;
using Economy;
using Fighters;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// One visit to the AR shop. It puts the stall on the table, opens the screen part (ShopUI: Leave, Gold, the sheet about the selected scroll),
    /// and passes events between the two and the shopkeeper:
    ///   tap a scroll  -> the sheet shows it, the shopkeeper comments
    ///   quality chip  -> the stall selects that quality of the same scroll
    ///   Buy           -> the shopkeeper reacts, the till opens
    ///   Leave         -> he says goodbye, then Finished is raised and the GameController puts the hub back.
    /// The GameController creates it with Begin and destroys it after Finished.
    /// </summary>
    public sealed class ArShopSession : MonoBehaviour
    {
        /// <summary>The visit is over (the player left): remove the session and show the hub again.</summary>
        public event Action Finished;

        ArShopStage _stage;
        ShopUI _ui;
        bool _leaving, _finishedRaised;
        float _leaveAt;

        public ArShopStage Stage { get { return _stage; } }

        /// <summary>
        /// Starts a visit. prefab may be null (the stall is then built from simple shapes). Returns null when the table is not placed yet.
        /// </summary>
        public static ArShopSession Begin(Transform owner, ShopUI ui, ARStagePlacer placer, ArShopStage prefab, FighterCatalog catalog,
                                          AnimationPack pack, IList<ShopItemDefinition> items)
        {
            if (ui == null || placer == null || !placer.HasPlacement) return null;

            // the stall faces you: its +Z points away from the camera, like every stage
            Vector3 point = placer.StageOrigin;
            Vector3 dir = Vector3.forward;
            var cam = Camera.main;
            if (cam != null)
            {
                dir = point - cam.transform.position;
                dir.y = 0f;
                if (dir.sqrMagnitude < 1e-4f) { dir = cam.transform.forward; dir.y = 0f; }
                if (dir.sqrMagnitude < 1e-4f) dir = Vector3.forward;
            }
            Quaternion rot = Quaternion.LookRotation(dir.normalized, Vector3.up);

            GameObject template = null;
            GameObject go;
            if (prefab != null)
            {
                go = placer.InstantiateAt(prefab.gameObject, point, rot);
            }
            else
            {
                // no prefab yet: a stall built from boxes. It is put on the table by cloning an empty object, so it hangs on the table anchor.
                template = new GameObject("ArShop");
                template.AddComponent<ArShopStage>();
                go = placer.InstantiateAt(template, point, rot);
                Destroy(template);
            }
            if (go == null) return null;
            go.name = "ArShop";

            var stage = go.GetComponent<ArShopStage>();
            if (stage == null)
            {
                Debug.LogError("[ArShop] The AR shop prefab has no ArShopStage component on its root.", prefab);
                Destroy(go);
                return null;
            }

            var host = new GameObject("ArShopSession");
            host.transform.SetParent(owner, false);
            var session = host.AddComponent<ArShopSession>();
            session.Run(ui, stage, catalog, pack, items);
            return session;
        }

        void Run(ShopUI ui, ArShopStage stage, FighterCatalog catalog, AnimationPack pack, IList<ShopItemDefinition> items)
        {
            _ui = ui;
            _stage = stage;

            _stage.BlockTap = _ui.IsPointerOverArHud;
            _stage.ScrollSelected += OnSelected;
            _stage.ScrollDeselected += OnDeselected;
            _ui.ArLeave += OnLeave;
            _ui.ArQualityChosen += OnQualityChosen;
            _ui.ArPurchased += OnPurchased;
            _ui.ArMurraySays += OnMurraySays;
            _ui.ArStockChanged += OnStockChanged;

            _ui.OpenAr();
            _stage.Open(items, catalog, pack, new MerchantTalk(items));
            if (_stage.Keeper != null) _stage.Keeper.Greet();
        }

        void OnDestroy()
        {
            Unhook();
            if (_stage != null) Destroy(_stage.gameObject);
            _stage = null;
        }

        void Unhook()
        {
            if (_stage != null)
            {
                _stage.BlockTap = null;
                _stage.ScrollSelected -= OnSelected;
                _stage.ScrollDeselected -= OnDeselected;
            }
            if (_ui != null)
            {
                _ui.ArLeave -= OnLeave;
                _ui.ArQualityChosen -= OnQualityChosen;
                _ui.ArPurchased -= OnPurchased;
                _ui.ArMurraySays -= OnMurraySays;
                _ui.ArStockChanged -= OnStockChanged;
            }
        }

        void Update()
        {
            if (_leaving && !_finishedRaised && Time.unscaledTime >= _leaveAt)
            {
                _finishedRaised = true;
                Unhook();
                if (Finished != null) Finished();
            }
        }

        // ------------------------------------------------------------------ events
        void OnSelected(ShopItemDefinition item, ItemQuality quality)
        {
            if (_leaving) return;
            if (_ui != null) _ui.SetArSelection(item, quality);
            if (_stage != null && _stage.Keeper != null) _stage.Keeper.OnBrowse(item, quality);
        }

        void OnDeselected()
        {
            if (_leaving) return;
            if (_ui != null) _ui.SetArSelection(null, ItemQuality.Normal);
        }

        void OnQualityChosen(ItemQuality quality)
        {
            if (_leaving || _stage == null) return;
            _stage.SelectQuality(quality);
        }

        void OnPurchased(PurchaseResult result, ShopItemDefinition item, ItemQuality quality)
        {
            if (_leaving || _stage == null) return;
            if (_stage.Keeper != null) _stage.Keeper.OnPurchase(result, item, quality);
            _stage.PlayPurchase(result);
        }

        // reading a book, ascending ...: the screen has a line for Murray, the shopkeeper on the counter says it
        void OnMurraySays(string line)
        {
            if (_leaving || _stage == null || _stage.Keeper == null) return;
            _stage.Keeper.Say(line);
        }

        // the hero ascended: their next ascension scroll is a different one (or none), so the shelves are stocked again from the shared list
        void OnStockChanged()
        {
            if (_leaving || _stage == null) return;
            _stage.Restock(ShopStock.ForHero(FighterSession.PlayerFighter));
            if (_ui != null) _ui.SetArSelection(null, ItemQuality.Normal);
        }

        void OnLeave()
        {
            if (_leaving) return;
            _leaving = true;
            float wait = 0.6f;
            if (_stage != null)
            {
                _stage.Interactive = false;
                if (_stage.Keeper != null) wait = _stage.Keeper.Farewell();
            }
            _leaveAt = Time.unscaledTime + wait;
            if (_ui != null) _ui.CloseAr();
        }

        /// <summary>The game ended the visit from outside (a new game, the app went away): no goodbye.</summary>
        public void Abort()
        {
            if (_ui != null) _ui.CloseAr();
            Unhook();
            _finishedRaised = true;
            Destroy(gameObject);
        }
    }
}
