using System;
using System.Reflection;
using HarmonyLib;

namespace MothUI
{
    public static class BeyondStorage
    {
        public const string ModName = "BeyondStorage3";

        static bool? _installed;
        static bool _looked;
        static MethodInfo _ammo;

        public static bool Installed => _installed ??= ModManager.ModLoaded(ModName);

        public static int AmmoInStorage(ItemValue ammo)
        {
            if (!Installed || ammo == null || ammo.type == 0) return 0;
            if (!_looked)
            {
                _looked = true;
                try
                {
                    Type ranged = AccessTools.TypeByName("BeyondStorage.Game.Ranged.Ranged");
                    _ammo = ranged != null ? AccessTools.Method(ranged, "GetAmmoCount", new[] { typeof(ItemValue) }) : null;
                    if (_ammo == null) Log.Warning("[MothUI] Beyond Storage 3: its ammo count was not found - the HUD counts only the ammo you carry.");
                }
                catch (Exception e)
                {
                    Log.Warning("[MothUI] Beyond Storage 3: " + e.Message);
                    _ammo = null;
                }
            }
            if (_ammo == null) return 0;
            try
            {
                return _ammo.Invoke(null, new object[] { ammo }) is int n ? Math.Max(0, n) : 0;
            }
            catch (Exception e)
            {
                _ammo = null;
                Log.Warning("[MothUI] Beyond Storage 3: its ammo count failed (" + (e.InnerException ?? e).Message + ") - the HUD counts only the ammo you carry.");
                return 0;
            }
        }
    }
}
