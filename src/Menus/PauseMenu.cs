using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace MothUI
{
    public class XUiC_MenuEye : XUiController
    {
        static readonly Color IconOn = new Color(0.945f, 0.953f, 0.961f, 1f), IconFaint = new Color(1f, 1f, 1f, 0.22f), IconHover = new Color(1f, 1f, 1f, 0.85f);
        static readonly Color BgOn = new Color(0.055f, 0.06f, 0.067f, 0.92f), BgHover = new Color(0.17f, 0.18f, 0.2f, 0.95f);

        readonly List<XUiView> _put = new List<XUiView>();
        XUiV_Sprite _icon, _bg, _rim;
        bool _hidden, _over;

        public override void Init()
        {
            base.Init();
            _icon = GetChildById("icon")?.ViewComponent as XUiV_Sprite;
            _bg = GetChildById("bg")?.ViewComponent as XUiV_Sprite;
            _rim = GetChildById("rim")?.ViewComponent as XUiV_Sprite;
            OnPress += (_sender, _button) => Toggle();
            OnHover += (_sender, _isOver) =>
            {
                _over = _isOver;
                Paint();
            };
        }

        public override void OnClose()
        {
            base.OnClose();
            if (_hidden) Toggle();
        }

        void Toggle()
        {
            XUiController window = this;
            while (window != null && !(window.ViewComponent is XUiV_Window)) window = window.Parent;
            if (window?.Children == null) return;
            if (!_hidden)
            {
                _put.Clear();
                foreach (XUiController c in window.Children)
                {
                    if (c == this || Holds(c) || c.ViewComponent == null || !c.ViewComponent.IsVisible) continue;
                    c.ViewComponent.IsVisible = false;
                    _put.Add(c.ViewComponent);
                }
                _hidden = true;
            }
            else
            {
                foreach (XUiView v in _put)
                    if (v.UiTransform != null) v.IsVisible = true;
                _put.Clear();
                _hidden = false;
            }
            Paint();
        }

        bool Holds(XUiController c)
        {
            for (XUiController p = Parent; p != null; p = p.Parent)
                if (p == c) return true;
            return false;
        }

        void Paint()
        {
            if (_icon != null)
            {
                _icon.SpriteName = _hidden ? "mui_n_eyeoff" : "mui_n_eye";
                _icon.Color = _hidden ? (_over ? IconHover : IconFaint) : IconOn;
            }
            if (_bg != null) _bg.Color = _hidden ? Color.clear : _over ? BgHover : BgOn;
            if (_rim != null) _rim.Color = _hidden ? Color.clear : new Color(1f, 1f, 1f, 0.16f);
        }
    }

    public class XUiC_ScreenCorner : XUiController
    {
        const int Margin = 28;
        bool _bottom;
        XUiView _title;

        public override bool ParseAttribute(string _name, string _value)
        {
            if (_name == "corner")
            {
                _bottom = _value.Trim().ToLowerInvariant().StartsWith("bottom");
                return true;
            }
            return base.ParseAttribute(_name, _value);
        }
        readonly List<XUiView> _buttons = new List<XUiView>();

        public override void Init()
        {
            base.Init();
            _title = GetChildById("mui_debugtitle")?.ViewComponent;
            foreach (string id in new[] { "btnExportPrefab", "btnTpPoi" })
            {
                XUiView v = GetChildById(id)?.ViewComponent;
                if (v != null) _buttons.Add(v);
            }
        }

        public override void Update(float _dt)
        {
            base.Update(_dt);
            XUiController window = Parent;
            while (window != null && !(window.ViewComponent is XUiV_Window)) window = window.Parent;
            if (window?.ViewComponent == null) return;
            Vector2i half = xui.GetXUiScreenSize() / 2;
            Vector2i win = window.ViewComponent.Position;
            var at = _bottom ? new Vector2i(-half.x + Margin - win.x, -half.y + Margin + ViewComponent.Size.y - win.y)
                             : new Vector2i(-half.x + Margin - win.x, half.y - Margin - win.y);
            if (ViewComponent.Position != at) ViewComponent.Position = at;
            bool any = false;
            foreach (XUiView b in _buttons) any |= b.IsVisible;
            if (_title != null && _title.IsVisible != any) _title.IsVisible = any;
        }
    }

    [HarmonyPatch(typeof(XUiC_ToggleButton), nameof(XUiC_ToggleButton.Init))]
    public static class DebugMenuToggles
    {
        public static void Postfix(XUiC_ToggleButton __instance)
        {
            if (__instance.WindowGroup?.Id != "ingameDebugMenu") return;
            if (__instance.GetChildById("clickable")?.ViewComponent is XUiV_Button button)
            {
                button.DefaultSpriteName = "mui_card";
                button.DefaultSpriteColor = new Color(1f, 1f, 1f, 0.05f);
                button.HoverSpriteName = "mui_card";
                button.HoverSpriteColor = new Color(1f, 1f, 1f, 0.14f);
                button.GlobalOpacityModifier = 0f;
            }
            if (__instance.GetChildById("border")?.ViewComponent is XUiV_Sprite border)
            {
                border.SpriteName = "mui_card_edge";
                border.Color = new Color(1f, 1f, 1f, 0.08f);
            }
            Vector2i boxAt = Vector2i.zero;
            int s = 16;
            if (__instance.GetChildById("tickbox")?.ViewComponent is XUiV_Sprite box)
            {
                box.SpriteName = "mui_box_edge";
                box.Color = new Color(1f, 1f, 1f, 0.55f);
                s = Mathf.Max(12, box.Size.y - 8);
                box.Size = new Vector2i(s, s);
                box.Position = boxAt = new Vector2i(box.Position.x + 2, box.Position.y - 4);
            }
            if (__instance.GetChildById("tickmark")?.ViewComponent is XUiV_Sprite tick)
            {
                tick.SpriteName = "mui_i_check";
                tick.Color = Config.Accent;
                tick.Size = new Vector2i(s - 4, s - 4);
                tick.Position = new Vector2i(boxAt.x + 2, boxAt.y - 2);
            }
        }
    }
}

namespace MothUI
{
    [HarmonyLib.HarmonyPatch(typeof(XUiC_OptionsDialogBase), nameof(XUiC_OptionsDialogBase.OnClose))]
    public static class OptionsBack
    {
        static int _closedAt = -1;

        public static void Init() => ModEvents.GameUpdate.RegisterHandler(OnGameUpdate);

        public static void Postfix()
        {
            if (GameStats.GetInt(EnumGameStats.GameState) != 0) _closedAt = UnityEngine.Time.frameCount;
        }

        static void OnGameUpdate(ref ModEvents.SGameUpdateData data)
        {
            if (_closedAt < 0 || UnityEngine.Time.frameCount < _closedAt + 2) return;
            _closedAt = -1;
            try
            {
                LocalPlayerUI ui = LocalPlayerUI.GetUIForPrimaryPlayer();
                GUIWindowManager wm = ui?.windowManager;
                if (wm == null || ui.entityPlayer == null || ui.entityPlayer.IsDead() || GameStats.GetInt(EnumGameStats.GameState) != 1) return;
                XUiWindowGroup options = XUiC_OptionsMenuNew.ParentSelector?.WindowGroup;
                if ((options != null && wm.IsWindowOpen(options.Id)) || wm.IsModalWindowOpen() || wm.IsWindowOpen(XUiC_InGameMenuWindow.ID)) return;
                wm.Open(XUiC_InGameMenuWindow.ID, _bModal: true);
            }
            catch (System.Exception e)
            {
                Log.Warning("[MothUI] back to the pause menu: " + e.Message);
            }
        }
    }
}
