using HarmonyLib;
using UnityEngine;

namespace MothUI
{
    [HarmonyPatch(typeof(XUiC_Toolbelt), nameof(XUiC_Toolbelt.ResolveShortcutSlot))]
    public static class ToolbeltIgnoreShift
    {
        public static void Prefix(ref bool shiftPressed)
        {
            if (Config.ToolbeltIgnoreShift) shiftPressed = false;
        }
    }

    [HarmonyPatch(typeof(XUiC_Toolbelt), nameof(XUiC_Toolbelt.WrapFocusWithinPage))]
    public static class ToolbeltWheelWrap
    {
        public static void Postfix(XUiC_Toolbelt __instance, int currentFocus, int direction, ref int __result)
        {
            ToolbeltConfig c = ToolbeltConfig.CurrentConfig;
            int n = c == null ? 0 : c.SlotsPerBar * c.BarsPerPage;
            if (n <= 0) return;
            int first = __instance.CurrentPage * n;
            int at = currentFocus - first;
            if (at < 0 || at >= n) at = direction >= 0 ? -1 : n;
            __result = first + ((at + (direction >= 0 ? 1 : -1)) % n + n) % n;
        }
    }

    [HarmonyPatch(typeof(XUiC_ToolbeltWindow), nameof(XUiC_ToolbeltWindow.Update))]
    public static class ToolbeltFit
    {
        const float LeftReserve = 440f, RightReserve = 384f;
        const float Bottom = 24f;
        const int Cell = 72, Gap = 6, Height = 66;

        static Vector2i _lastScreen;
        static float _lastBounds = -1f;
        static int _lastBar;
        static float _scale = 1f;
        static Vector2i _pos;

        public static void Postfix(XUiC_ToolbeltWindow __instance)
        {
            if (!(__instance.ViewComponent is XUiV_Window window) || window.UiTransform == null || window.ID != "windowToolbelt") return;
            int barWidth = ToolbeltConfig.CurrentConfig.SlotsPerBar * Cell - Gap;
            Vector2i screen = __instance.xui.GetXUiScreenSize();
            float bounds = GamePrefs.GetFloat(EnumGamePrefs.OptionsScreenBoundsValue);
            if (screen != _lastScreen || bounds != _lastBounds || barWidth != _lastBar)
            {
                _lastScreen = screen;
                _lastBounds = bounds;
                _lastBar = barWidth;
                float usable = screen.x * bounds;
                float room = usable - LeftReserve - RightReserve;
                _scale = Mathf.Clamp(room / barWidth, 0.5f, 1f);
                float centre = (LeftReserve - RightReserve) / 2f;
                if (barWidth / 2f <= usable / 2f - Mathf.Max(LeftReserve, RightReserve)) centre = 0f;
                _pos = new Vector2i(Mathf.RoundToInt(centre - barWidth * _scale / 2f), Mathf.RoundToInt(Bottom + Height * _scale));
            }
            if (window.Position != _pos) window.Position = _pos;
            HudLayout.ApplyWindow(window);
        }

        public static float Scale => _scale;
    }
}
