using HarmonyLib;

namespace MothUI
{
    public class XUiC_KeypadPad : XUiController
    {
        XUiC_KeypadWindow _window;
        XUiC_TextInput _field;

        public override void Init()
        {
            base.Init();
            _window = GetParentByType<XUiC_KeypadWindow>();
            _field = _window?.GetChildById("txtPassword") as XUiC_TextInput;
            for (int d = 0; d <= 9; d++)
            {
                string digit = d.ToString();
                if (GetChildById("mui_k" + d) is XUiC_SimpleButton b) b.OnPressed += (_s, _m) => Type(digit);
            }
            if (GetChildById("mui_kback") is XUiC_SimpleButton back) back.OnPressed += (_s, _m) => Back();
            if (GetChildById("mui_kopen") is XUiC_SimpleButton open) open.OnPressed += (_s, _m) => _window?.BtnOk_OnPressed(this, 0);
        }

        void Type(string digit)
        {
            if (_field == null) return;
            string t = _field.Text ?? "";
            if (_field.CharacterLimit > 0 && t.Length >= _field.CharacterLimit) return;
            _field.Text = t + digit;
        }

        void Back()
        {
            if (_field == null) return;
            string t = _field.Text ?? "";
            if (t.Length > 0) _field.Text = t.Substring(0, t.Length - 1);
        }
    }

    [HarmonyPatch(typeof(ItemActionEntryScrap), nameof(ItemActionEntryScrap.OnActivated))]
    public static class ScrapConfirm
    {
        const float Hold = 0.6f;
        static bool _confirmed;

        public static bool Prefix(ItemActionEntryScrap __instance)
        {
            if (_confirmed || !Config.ScrapConfirm) return true;
            if (!(__instance.ItemController is IItemStackController slot)) return true;
            ItemStack stack = slot.ItemStack;
            if (stack == null || stack.IsEmpty() || !stack.itemValue.HasQuality) return true;
            XUi xui = __instance.ItemController.xui;
            if (xui == null) return true;
            ItemStack asked = stack.Clone();
            string name = asked.itemValue.ItemClass?.GetLocalizedItemName() ?? "";
            string text = string.Format(Localization.Get("mothuiScrapText"), name, asked.itemValue.Quality);
            XUiC_MessageBoxWindowGroup.ShowConfirmCancel(xui, Localization.Get("mothuiScrapTitle"), text, "", () =>
            {
                ItemStack now = slot.ItemStack;
                if (now == null || now.itemValue.type != asked.itemValue.type || now.itemValue.Quality != asked.itemValue.Quality ||
                    now.count != asked.count) return;
                _confirmed = true;
                try { __instance.OnActivated(); }
                finally { _confirmed = false; }
            }, null, Config.HoldsToggle ? 0f : Hold, _openMainMenuOnClose: false, _modal: false);

            if (!Config.HoldsToggle && xui.FindWindowGroupByName(XUiC_MessageBoxWindowGroup.id) is XUiC_MessageBoxWindowGroup box &&
                box.Buttons != null && box.Buttons.Length > 0)
                box.Buttons[0].HoldTime = Hold;
            return false;
        }
    }
}
