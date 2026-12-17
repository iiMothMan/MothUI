using HarmonyLib;
using UnityEngine;

namespace MothUI
{
    [HarmonyPatch(typeof(XUiC_ColorPicker))]
    public static class ColourPicker
    {
        [HarmonyPrefix]
        [HarmonyPatch(nameof(XUiC_ColorPicker.SvPickerC_OnPress))]
        static bool SvPress(XUiC_ColorPicker __instance) => !Pick(__instance, true);

        [HarmonyPrefix]
        [HarmonyPatch(nameof(XUiC_ColorPicker.SvPickerC_OnDrag))]
        static bool SvDrag(XUiC_ColorPicker __instance) => !Pick(__instance, true);

        [HarmonyPrefix]
        [HarmonyPatch(nameof(XUiC_ColorPicker.HPickerC_OnPress))]
        static bool HuePress(XUiC_ColorPicker __instance) => !Pick(__instance, false);

        [HarmonyPrefix]
        [HarmonyPatch(nameof(XUiC_ColorPicker.HPickerC_OnDrag))]
        static bool HueDrag(XUiC_ColorPicker __instance) => !Pick(__instance, false);

        static bool Pick(XUiC_ColorPicker p, bool square)
        {
            XUiV_Texture view = square ? p.svPicker : p.hPicker;
            if (view?.uiTexture == null || p.xui?.playerUI == null) return false;
            Vector3[] c = view.uiTexture.worldCorners;
            Vector3 mouse = XUiC_CraftTab.Mouse(p.xui);
            float across = Mathf.Clamp01(Mathf.InverseLerp(c[0].x, c[2].x, mouse.x));
            float down = Mathf.Clamp01(Mathf.InverseLerp(c[1].y, c[0].y, mouse.y));
            if (square)
            {
                p.saturation = across;
                p.vibrance = down;
                Pointer(p);
            }
            else
            {
                float hue = (1f - down) * 360f;
                if (Mathf.Abs(hue - p.hue) > 0.01f)
                {
                    p.hue = hue;
                    Redraw(p);
                }
            }
            p.isLocalDirty = true;
            return true;
        }

        static void Pointer(XUiC_ColorPicker p)
        {
            XUiV_Sprite dot = p.selectedColorSatValPointerSprite;
            if (dot?.UiTransform == null || p.svPicker == null) return;
            float x = p.saturation * p.svPicker.Size.x, y = p.vibrance * p.svPicker.Size.y;
            dot.IsVisible = true;
            dot.Position = new Vector2i((int)x, -(int)y);
            dot.UiTransform.localPosition = new Vector3(x, -y);
        }

        static void Redraw(XUiC_ColorPicker p)
        {
            Texture old = p.svPicker?.Texture;
            p.setupSaturationVibranceTexture();
            if (old != null && old != p.svPicker.Texture) Object.Destroy(old);
        }

        [HarmonyPrefix]
        [HarmonyPatch(nameof(XUiC_ColorPicker.SelectedColor), MethodType.Setter)]
        static bool Handed(XUiC_ColorPicker __instance, Color value, out float __state)
        {
            __state = __instance.hue;
            Color mine = HSVUtil.ConvertHsvToRgb(__instance.hue, __instance.saturation, __instance.vibrance, 1f);
            const float step = 1.5f / 255f;
            if (Mathf.Abs(mine.r - value.r) > step || Mathf.Abs(mine.g - value.g) > step || Mathf.Abs(mine.b - value.b) > step) return true;
            __state = float.NaN;
            __instance.selectedColor = value;
            if (__instance.selectedColorSprite != null) __instance.selectedColorSprite.Color = value;
            return false;
        }

        [HarmonyPostfix]
        [HarmonyPatch(nameof(XUiC_ColorPicker.SelectedColor), MethodType.Setter)]
        static void HandedAfter(XUiC_ColorPicker __instance, float __state)
        {
            if (float.IsNaN(__state) || __instance.saturation > 0.002f && __instance.vibrance > 0.002f) return;
            if (Mathf.Abs(__instance.hue - __state) < 0.01f) return;
            __instance.hue = __state;
            Redraw(__instance);
        }
    }
}
