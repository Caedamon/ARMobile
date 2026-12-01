// File: Assets/Scripts/Economy/ShopSettings.cs
using System;
using UnityEngine;

namespace Economy
{
    /// <summary>Which shop the Shop button opens.</summary>
    public enum ShopLook { Flat = 0, AR = 1 }

    /// <summary>
    /// The "Shop: 2D / AR" choice of the Settings screen. Saved on the phone (PlayerPrefs), like the volume sliders.
    /// Flat = the window of Shop1. AR = the shopkeeper's stall on your table.
    /// </summary>
    public static class ShopSettings
    {
        const string Key = "kaiju.shopLook";

        /// <summary>What a player who never touched the setting gets. Flat until the AR shop has been tested on a phone.</summary>
        public const ShopLook Default = ShopLook.Flat;

        static int _value = -1;

        /// <summary>Raised when the choice changes.</summary>
        public static event Action Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { _value = -1; Changed = null; }

        public static ShopLook Look
        {
            get
            {
                if (_value < 0)
                {
                    int saved = PlayerPrefs.GetInt(Key, (int)Default);
                    _value = saved == (int)ShopLook.AR ? (int)ShopLook.AR : (int)ShopLook.Flat;
                }
                return (ShopLook)_value;
            }
        }

        public static bool IsAr { get { return Look == ShopLook.AR; } }

        public static void Set(ShopLook look)
        {
            if (_value == (int)look) return;
            _value = (int)look;
            PlayerPrefs.SetInt(Key, _value);
            PlayerPrefs.Save();
            if (Changed != null) Changed();
        }

        public static void Toggle() { Set(IsAr ? ShopLook.Flat : ShopLook.AR); }

        public static string Label(ShopLook look) { return look == ShopLook.AR ? "AR stall" : "2D menu"; }
    }
}
