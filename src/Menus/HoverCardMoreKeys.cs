using HarmonyLib;
using Platform;
using UnityEngine;

namespace MothUI
{
    public static class HoverCardMoreKeys
    {
        static KeyCode KeyOf(XUiC_ItemActionEntry entry)
        {
            XUiC_ItemActionList list = XUiC_HoverCard.KeyList;
            if (list == null || entry?.ItemActionEntry == null || entry.ItemActionEntry.ShortCut != BaseItemActionEntry.GamepadShortCut.None)
                return KeyCode.None;
            int past = 0;
            foreach (XUiC_ItemActionEntry e in list.entryList)
            {
                if (e?.ItemActionEntry == null || e.ItemActionEntry.ShortCut != BaseItemActionEntry.GamepadShortCut.None) continue;
                if (e == entry) return past == 0 ? Config.CardKey5 : past == 1 ? Config.CardKey6 : KeyCode.None;
                past++;
            }
            return KeyCode.None;
        }

        static string Cap(KeyCode key) => key == KeyCode.Mouse3 ? "M4" : key == KeyCode.Mouse4 ? "M5" : key.ToString();

        [HarmonyPatch(typeof(XUiC_ItemActionEntry), nameof(XUiC_ItemActionEntry.UpdateBindingsVisibility))]
        public static class Show
        {
            public static void Postfix(XUiC_ItemActionEntry __instance)
            {
                if (__instance.keyboardButton == null || PlatformManager.NativePlatform?.Input?.CurrentInputStyle != PlayerInputManager.InputStyle.Keyboard) return;
                KeyCode key = KeyOf(__instance);
                if (key == KeyCode.None) return;
                __instance.keyboardButton.Text = Cap(key);
                __instance.keyboardButton.IsVisible = true;
            }
        }

        [HarmonyPatch(typeof(XUiC_ItemActionList), nameof(XUiC_ItemActionList.Update))]
        public static class Press
        {
            public static void Postfix(XUiC_ItemActionList __instance)
            {
                if (__instance != XUiC_HoverCard.KeyList || !XUiC_HoverCard.OwnsKeys || !Input.anyKeyDown) return;
                if (PlatformManager.NativePlatform?.Input?.CurrentInputStyle != PlayerInputManager.InputStyle.Keyboard) return;
                if (__instance.xui.playerUI.windowManager.IsInputActive()) return;
                if (Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt) || InputUtils.ControlKeyPressed) return;
                foreach (XUiC_ItemActionEntry e in __instance.entryList)
                {
                    KeyCode key = KeyOf(e);
                    if (key == KeyCode.None || !Input.GetKeyDown(key)) continue;
                    e.Background.Pressed(-1);
                    return;
                }
            }
        }
    }
}
