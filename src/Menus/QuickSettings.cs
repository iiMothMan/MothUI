using System;
using System.Collections.Generic;
using System.Globalization;
using Audio;
using UnityEngine;

namespace MothUI
{
    public class XUiC_QuickSettings : XUiController
    {
        static readonly Color Normal = new Color(1f, 1f, 1f, 0.04f), Hover = new Color(1f, 1f, 1f, 0.14f);

        static readonly float[] Sizes = { 0.8f, 0.9f, 1f, 1.15f, 1.3f, 1.5f, 1.75f };
        static readonly string[] Cards = { "Hover", "Slim", "Full" };
        const float RollTime = 0.14f;
        const int Travel = 26;

        sealed class Row
        {
            public Func<string> Value;
            public Func<bool> Lit;
            public XUiV_Label Text;
            public XUiView View;
            public XUiV_Sprite Bg;
            public Action Next;
        }

        readonly Row[] _rows = new Row[4];
        XUiView _roll, _tab;
        int _pressedFrame = -1;
        bool _logged;
        Vector2i _home;
        XUiV_Sprite _tabBg, _tabIcon;
        XUiV_Label _tabText;
        UIPanel _fade;
        bool _panels, _pinned;
        float _out, _next;

        public override void Init()
        {
            base.Init();
            XUiController roll = GetChildById("mui_quickpanel");
            _roll = roll?.ViewComponent;
            if (_roll != null) _home = _roll.Position;
            XUiController tab = GetChildById("mui_quicktab");
            _tab = tab?.ViewComponent;
            _tabBg = tab?.GetChildById("lit")?.ViewComponent as XUiV_Sprite;
            _tabText = tab?.GetChildById("title")?.ViewComponent as XUiV_Label;
            _tabIcon = tab?.GetChildById("icon")?.ViewComponent as XUiV_Sprite;
            if (tab != null) tab.OnPress += (_s, _b) => { if (!Hit(_tab, Mouse())) _pinned = !_pinned; };

            Hook(0, () => OnOff(Config.HoverCard), () => Config.HoverCard,
                () => QuickOptions.Set("HoverCard", (!Config.HoverCard).ToString()));
            Hook(1, () => Localization.Get("mothuiItemCard" + Cards[Mathf.Clamp(Config.ItemCardMode, 0, 2)]), () => true,
                () => QuickOptions.Set("ItemCard", Cards[(Mathf.Clamp(Config.ItemCardMode, 0, 2) + 1) % Cards.Length]));
            Hook(2, () => OnOff(Config.MenuBlur), () => Config.MenuBlur,
                () => QuickOptions.Set("MenuBlur", (!Config.MenuBlur).ToString()));
            Hook(3, () => Mathf.RoundToInt(Config.TextScale * 100f) + "%", () => true, () =>
            {
                float next = Sizes[0];
                foreach (float s in Sizes)
                    if (s > Config.TextScale + 0.01f) { next = s; break; }
                QuickOptions.Set("TextScale", next.ToString("0.##", CultureInfo.InvariantCulture));
            });
        }

        static string OnOff(bool on) => Localization.Get(on ? "mothuiOnOffTrue" : "mothuiOnOffFalse");

        void Hook(int i, Func<string> value, Func<bool> lit, Action next)
        {
            XUiController row = GetChildById("mui_q" + i);
            if (row == null) return;
            Row r = _rows[i] = new Row
            {
                Value = value, Lit = lit, Next = next, View = row.ViewComponent,
                Text = row.GetChildById("value")?.ViewComponent as XUiV_Label,
                Bg = row.GetChildById("bg")?.ViewComponent as XUiV_Sprite,
            };
            row.OnPress += (_s, _b) => { if (!Hit(r.View, Mouse())) Press(r, false); };
        }

        void Press(Row r, bool sound)
        {
            if (_pressedFrame == Time.frameCount) return;
            _pressedFrame = Time.frameCount;
            if (sound) Manager.PlayInsidePlayerHead("craft_click_craft");
            r.Next();
            _next = 0f;
        }

        static bool Hit(XUiView v, Vector3 mouse) => XUiC_CraftTab.Hit(v, mouse);

        Vector3 Mouse()
        {
            Vector2 screen = xui.playerUI.CursorController.GetScreenPosition();
            return xui.playerUI.camera.ScreenToWorldPoint(new Vector3(screen.x, screen.y, 0f));
        }

        public override void OnOpen()
        {
            base.OnOpen();
            Panels();
            _next = 0f;
        }

        public override void OnClose()
        {
            base.OnClose();
            _pinned = false;
            _out = 0f;
            Roll();
        }

        void Panels()
        {
            if (_panels || ViewComponent?.UiTransform == null || _roll?.UiTransform == null) return;
            _panels = true;
            try
            {
                GameObject root = ViewComponent.UiTransform.gameObject;
                UIPanel window = root.transform.parent != null ? root.transform.parent.GetComponentInParent<UIPanel>() : null;
                int depth = window != null ? window.depth : 1;
                UIPanel over = root.GetComponent<UIPanel>();
                if (over == null) over = root.AddComponent<UIPanel>();
                over.depth = depth + 1;
                GameObject rollGo = _roll.UiTransform.gameObject;
                _fade = rollGo.GetComponent<UIPanel>();
                if (_fade == null) _fade = rollGo.AddComponent<UIPanel>();
                _fade.depth = depth + 2;
                _fade.alpha = 0f;
                NGUITools.MarkParentAsChanged(root);
            }
            catch (Exception e)
            {
                Log.Warning("[MothUI] quick settings: " + e.Message);
            }
        }

        public override void Update(float _dt)
        {
            base.Update(_dt);
            Vector3 mouse = Mouse();
            Row under = null;
            bool onTab = Hit(_tab, mouse), onPanel = _out > 0f && Hit(_roll, mouse);
            foreach (Row r in _rows)
            {
                if (r == null) continue;
                bool on = _out >= 0.99f && Hit(r.View, mouse);
                if (on) under = r;
                if (r.Bg != null && r.Bg.Color != (on ? Hover : Normal)) r.Bg.Color = on ? Hover : Normal;
            }

            if (Input.GetMouseButtonUp(0))
            {
                if (onTab)
                {
                    _pinned = !_pinned;
                    Manager.PlayInsidePlayerHead("craft_click_craft");
                }
                else if (onPanel)
                {
                    if (under != null) Press(under, true);
                    else if (!_logged && _out >= 0.99f)
                    {
                        _logged = true;
                        Log.Out("[MothUI] quick settings: a click on the panel found no row (cursor " + mouse + ", panel " +
                                NGUIMath.CalculateAbsoluteWidgetBounds(_roll.UiTransform) + ")");
                    }
                }
                else _pinned = false;
            }
            bool open = _pinned;
            float target = open ? 1f : 0f;
            if (_out != target)
            {
                _out = Mathf.MoveTowards(_out, target, Time.unscaledDeltaTime / RollTime);
                Roll();
            }
            if (_tabBg != null)
            {
                Color c = open ? XUiC_CraftTab.Lit : XUiC_CraftTab.Unlit;
                if (_tabBg.Color != c) _tabBg.Color = c;
            }
            {
                Color c = open || onTab ? (Color)new Color32(241, 243, 245, 255) : new Color32(163, 169, 175, 255);
                if (_tabText != null && _tabText.Color != c) _tabText.Color = c;
                if (_tabIcon != null && _tabIcon.Color != c) _tabIcon.Color = c;
            }
            if (_out <= 0f || Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 0.25f;
            Color accent = Config.Accent, white = new Color32(241, 243, 245, 255), grey = new Color32(140, 145, 150, 255);
            foreach (Row r in _rows)
            {
                if (r?.Text == null) continue;
                string text = r.Value();
                if (r.Text.Text != text) r.Text.Text = text;
                Color c = r.Lit() ? (r == _rows[1] || r == _rows[3] ? white : accent) : grey;
                if (r.Text.Color != c) r.Text.Color = c;
            }
        }

        void Roll()
        {
            if (_roll == null) return;
            bool shown = _out > 0f;
            if (_roll.IsVisible != shown) _roll.IsVisible = shown;
            if (!shown) return;
            float e = 1f - (1f - _out) * (1f - _out);
            var at = new Vector2i(_home.x - Mathf.RoundToInt((1f - e) * Travel), _home.y);
            if (_roll.Position != at) _roll.Position = at;
            if (_roll.UiTransform != null)
                _roll.UiTransform.localPosition = new Vector3(at.x, at.y, _roll.UiTransform.localPosition.z);
            if (_fade != null) _fade.alpha = e;
        }
    }
}
