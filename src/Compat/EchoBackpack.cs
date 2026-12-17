using System;
using System.Reflection;
using HarmonyLib;

namespace MothUI
{
    public static class EchoBackpack
    {
        const int MaxPages = 9;

        static bool _looked, _told;
        static Type _api;
        static PropertyInfo _total, _page, _perPage;
        static MethodInfo _select;
        static XUiC_BackpackWindow _window;
        static XUiC_Backpack _grid;

        static Type Api
        {
            get
            {
                if (!_looked)
                {
                    _looked = true;
                    try
                    {
                        _api = AccessTools.TypeByName("Echo.AdaptiveBackpack.AdaptiveBackpackApi");
                        if (_api != null)
                        {
                            _total = AccessTools.Property(_api, "TotalBackpackSlots");
                            _page = AccessTools.Property(_api, "CurrentPage");
                            _perPage = AccessTools.Property(_api, "VisibleSlotsPerPage");
                            _select = AccessTools.Method(_api, "TrySelectPage", new[] { typeof(int) });
                            Log.Out("[MothUI] E C H O - Adaptive Backpack found: MothUI keeps its backpack, ECHO its size.");
                        }
                    }
                    catch (Exception e)
                    {
                        Log.Warning("[MothUI] E C H O - Adaptive Backpack: " + e.Message);
                        _api = null;
                    }
                }
                return _api;
            }
        }

        public static bool Installed => Api != null;

        public static int TotalSlots()
        {
            try { return Installed && _total?.GetValue(null) is int n ? n : 0; }
            catch (Exception) { return 0; }
        }

        public static int MostSlots()
        {
            int now = TotalSlots();
            if (now <= 0) return 0;
            try
            {
                int per = _perPage?.GetValue(null) is int p ? p : 0;
                return Math.Max(now, per * MaxPages);
            }
            catch (Exception) { return now; }
        }

        static XUiC_Backpack Grid(XUiC_BackpackWindow window)
        {
            if (window != _window)
            {
                _window = window;
                _grid = window?.GetChildByType<XUiC_Backpack>();
            }
            return _grid;
        }

        public static int GridCells(XUiC_BackpackWindow window) => Grid(window)?.GetItemStackControllers()?.Length ?? 0;

        [HarmonyPatch(typeof(XUiC_Backpack), nameof(XUiC_Backpack.getUISlots))]
        static class Patch_UiSlots
        {
            static void Postfix(XUiC_Backpack __instance, ref ItemStack[] __result)
            {
                if (__result == null || !Installed) return;
                int n = __instance.BackpackSlots;
                if (n <= 0 || __result.Length == n) return;
                var cut = new ItemStack[n];
                for (int i = 0; i < n; i++) cut[i] = i < __result.Length ? __result[i] : ItemStack.Empty;
                __result = cut;
            }
        }

        [HarmonyPatch(typeof(XUiC_BackpackWindow), nameof(XUiC_BackpackWindow.Update))]
        static class Patch_Page
        {
            static void Postfix(XUiC_BackpackWindow __instance)
            {
                if (!Installed || _page == null || _select == null) return;
                int slots = __instance?.xui?.PlayerInventory?.Backpack?.SlotCount ?? 0, cells = GridCells(__instance);
                if (cells > 0 && slots > cells)
                {
                    if (!_told)
                    {
                        _told = true;
                        Log.Warning("[MothUI] E C H O - Adaptive Backpack: the bag is " + slots + " slots, MothUI's backpack grid " + cells +
                                    " - ECHO pages it (Shift + mouse wheel) until the world is loaded again.");
                        Messages.Show(string.Format(Localization.Get("mothuiEchoGrew"), slots, cells));
                    }
                    return;
                }
                try
                {
                    if (_page.GetValue(null) is int p && p != 0) _select.Invoke(null, new object[] { 0 });
                }
                catch (Exception) { _page = null; }
            }
        }
    }
}
