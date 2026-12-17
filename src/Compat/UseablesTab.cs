using System;
using Audio;
using HarmonyLib;
using UnityEngine;

namespace MothUI
{
    public class XUiC_UseablesTab : XUiController
    {
        const string WindowName = "windowUseables";
        const float Travel = 26f;
        const float RollTime = 0.14f;

        public static bool Out { get; private set; }

        XUiV_Sprite _lit, _icon;
        XUiView _gear;
        XUiV_Window _useables;
        XUiController _useablesCtl;
        Vector2 _roll = new Vector2(442f, -562f);
        bool _open, _allowed = true;
        float _out, _nextCheck;

        public override bool ParseAttribute(string _name, string _value)
        {
            if (_name == "roll")
            {
                string[] p = _value.Split(',');
                if (p.Length == 2 && int.TryParse(p[0].Trim(), out int x) && int.TryParse(p[1].Trim(), out int y)) _roll = new Vector2(x, y);
                return true;
            }
            return base.ParseAttribute(_name, _value);
        }

        public override void Init()
        {
            base.Init();
            _lit = GetChildById("lit")?.ViewComponent as XUiV_Sprite;
            _icon = GetChildById("icon")?.ViewComponent as XUiV_Sprite;
            XUiController w = this;
            while (w.Parent != null && !(w.ViewComponent is XUiV_Window)) w = w.Parent;
            _gear = w.ViewComponent;
            OnPress += (_s, _b) => { if (!Hit(ViewComponent, Mouse())) Toggle(); };
        }

        XUiV_Window Useables()
        {
            if (_useables == null)
            {
                _useables = xui.GetWindow(WindowName);
                _useablesCtl = _useables?.Controller;
            }
            return _useables;
        }

        static bool Hit(XUiView v, Vector3 mouse) => XUiC_CraftTab.Hit(v, mouse);

        Vector3 Mouse()
        {
            Vector2 screen = xui.playerUI.CursorController.GetScreenPosition();
            return xui.playerUI.camera.ScreenToWorldPoint(new Vector3(screen.x, screen.y, 0f));
        }

        void Toggle()
        {
            _open = !_open;
            Manager.PlayInsidePlayerHead("craft_click_craft");
        }

        public override void OnOpen()
        {
            base.OnOpen();
            _nextCheck = 0f;
        }

        public override void OnClose()
        {
            base.OnClose();
            _open = false;
            _out = 0f;
            Out = false;
            XUiV_Window u = Useables();
            if (u != null && u.IsVisible) u.IsVisible = false;
        }

        public override void Update(float _dt)
        {
            base.Update(_dt);
            XUiV_Window u = Useables();

            if (Time.unscaledTime >= _nextCheck)
            {
                _nextCheck = Time.unscaledTime + 0.5f;
                string v = "";
                _allowed = u != null && (_useablesCtl == null || !_useablesCtl.GetBindingValue(ref v, "bs_show_useables") ||
                                         !bool.TryParse(v, out bool on) || on);
                if (ViewComponent != null && ViewComponent.IsVisible != _allowed) ViewComponent.IsVisible = _allowed;
            }
            if (!_allowed) _open = false;
            else if (Input.GetMouseButtonUp(0))
            {
                Vector3 mouse = Mouse();
                if (Hit(ViewComponent, mouse)) Toggle();
                else if (_open && !(u != null && u.IsVisible && Hit(u, mouse))) _open = false;
            }
            float target = _open ? 1f : 0f;
            if (_out != target) _out = Mathf.MoveTowards(_out, target, Time.unscaledDeltaTime / RollTime);
            Out = _out > 0f;
            if (u != null)
            {
                if (u.IsVisible != Out) u.IsVisible = Out;
                if (Out) Place(u);
            }
            Color tint = _open || Hit(ViewComponent, Mouse()) ? (Color)new Color32(241, 243, 245, 255) : new Color32(163, 169, 175, 255);
            if (_icon != null && _icon.Color != tint) _icon.Color = tint;
            Color lit = _open ? XUiC_CraftTab.Lit : XUiC_CraftTab.Unlit;
            if (_lit != null && _lit.Color != lit) _lit.Color = lit;
        }

        void Place(XUiV_Window u)
        {
            if (u.UiTransform == null || _gear?.UiTransform == null) return;
            float e = 1f - (1f - _out) * (1f - _out);
            Vector3 at = _gear.UiTransform.TransformPoint(new Vector3(_roll.x - (1f - e) * Travel, _roll.y, 0f));
            at.z = u.UiTransform.position.z;
            if ((u.UiTransform.position - at).sqrMagnitude > 1e-10f) u.UiTransform.position = at;
            Vector3 scale = _gear.UiTransform.lossyScale, parent = u.UiTransform.parent != null ? u.UiTransform.parent.lossyScale : Vector3.one;
            if (parent.x > 0f)
            {
                var local = new Vector3(scale.x / parent.x, scale.y / parent.y, 1f);
                if ((u.UiTransform.localScale - local).sqrMagnitude > 1e-6f) u.UiTransform.localScale = local;
            }
        }

        [HarmonyPatch(typeof(XUiV_Window), nameof(XUiV_Window.OnOpen))]
        static class Patch_Open
        {
            static void Postfix(XUiV_Window __instance)
            {
                if (__instance.ID != WindowName || !BeyondStorage.Installed) return;
                try
                {
                    if (__instance.IsVisible != Out) __instance.IsVisible = Out;
                }
                catch (Exception e)
                {
                    Log.Warning("[MothUI] Beyond Storage 3's Useables window: " + e.Message);
                }
            }
        }
    }
}
