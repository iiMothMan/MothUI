using System.Collections.Generic;
using UnityEngine;

namespace MothUI
{
    public class XUiC_Vitals : XUiController
    {
        const float FillSpeed = 2.5f;

        bool _show;
        int _level = -1, _into = -1, _need = -1, _stamina = -1;
        float _fill, _shownFill = -1f;

        public override void Update(float _dt)
        {
            base.Update(_dt);
            EntityPlayerLocal player = xui?.playerUI?.entityPlayer;
            Progression p = player?.Progression;
            if (p == null) return;
            bool show = !player.IsDead() && !xui.playerUI.windowManager.IsFullHUDDisabled() &&
                        (xui.DragAndDropWindow.InMenu || !xui.playerUI.windowManager.IsHUDPartialHidden());
            int need = p.GetExpForNextLevel();
            int into = Mathf.Max(0, need - p.ExpToNextLevel);
            int stamina = player.Stats != null ? Mathf.RoundToInt(player.Stats.Stamina.Value) : 0;
            bool max = p.Level >= Progression.MaxLevel;
            float target = max || need <= 0 ? 1f : Mathf.Clamp01(into / (float)need);

            _fill = target < _fill - 0.5f ? 0f : Mathf.MoveTowards(_fill, target, Mathf.Max(0.002f, Mathf.Abs(target - _fill)) * FillSpeed * _dt);
            if (show != _show || p.Level != _level || into != _into || need != _need || stamina != _stamina || Mathf.Abs(_fill - _shownFill) > 0.001f)
            {
                _show = show;
                _stamina = stamina;
                _level = p.Level;
                _into = into;
                _need = need;
                _shownFill = _fill;
                IsDirty = true;
            }
            if (IsDirty)
            {
                IsDirty = false;
                RefreshBindings();
            }
        }

        public override bool GetBindingValueInternal(ref string value, string bindingName)
        {
            switch (bindingName)
            {
                case "mui_show": value = _show.ToString(); return true;
                case "mui_level": value = string.Format(Localization.Get("mothuiLevel"), _level); return true;
                case "mui_xptext":
                    value = _level >= Progression.MaxLevel ? Localization.Get("mothuiMaxLevel")
                        : string.Format(Localization.Get("mothuiXp"), _into.ToString("N0"), _need.ToString("N0"));
                    return true;
                case "mui_xpfill": value = _shownFill.ToCultureInvariantString(); return true;
                case "mui_stamina": value = _stamina.ToString(); return true;
            }
            return base.GetBindingValueInternal(ref value, bindingName);
        }
    }

    public class XUiC_MothLocation : XUiC_Location
    {
        const int Row = 530, Pad = 14, IconX = 14, TextX = 36, Gap = 14, SkullCell = 24, Skull = 20, Shade = 18, MinWidth = 120;

        int _stage = -1;
        float _next;
        XUiV_Label _place, _stageLabel;
        XUiView _icon, _grid, _panel, _glass, _rim, _shade;
        readonly List<XUiView> _skulls = new List<XUiView>();
        int _laid = int.MinValue;

        public override void Init()
        {
            base.Init();
            _place = GetChildById("mui_place")?.ViewComponent as XUiV_Label;
            _stageLabel = GetChildById("mui_gamestage")?.ViewComponent as XUiV_Label;
            _icon = GetChildById("mui_icon")?.ViewComponent;
            XUiController grid = GetChildById("mui_skulls");
            _grid = grid?.ViewComponent;
            if (grid != null)
                foreach (XUiController c in grid.Children)
                    if (c.ViewComponent != null) _skulls.Add(c.ViewComponent);
            XUiController glass = GetChildById("mui_glass");
            _glass = glass?.ViewComponent;
            _panel = glass?.Parent?.ViewComponent;
            _rim = GetChildById("mui_rim")?.ViewComponent;
            _shade = GetChildById("mui_shade")?.ViewComponent;
        }

        void Layout()
        {
            if (_place?.label == null || _panel == null) return;
            int place = string.IsNullOrEmpty(_place.Text) ? 0 : Mathf.CeilToInt(_place.label.printedSize.x);

            int stage = _stageLabel?.label == null || !_stageLabel.IsVisible || string.IsNullOrEmpty(_stageLabel.Text)
                ? 0 : Mathf.CeilToInt(_stageLabel.label.printedSize.x);
            int skulls = 0;
            if (_grid != null && _grid.IsVisible)
                foreach (XUiView s in _skulls)
                    if (s.IsVisible) skulls++;
            int stageX = TextX + place + (place > 0 ? Gap : 0);
            int gridX = stageX + stage + (stage > 0 ? Gap : 0);
            int end = skulls > 0 ? gridX + (skulls - 1) * SkullCell + Skull : gridX - (stage > 0 || place > 0 ? Gap : 0);
            int width = Mathf.Max(MinWidth, end + Pad);
            int key = width * 1000003 + stageX * 1009 + gridX;
            if (key == _laid) return;
            _laid = key;
            int off = (Row - width) / 2;
            _panel.Position = new Vector2i(off, 0);
            var size = new Vector2i(width, 30);
            _panel.Size = size;
            if (_glass != null) _glass.Size = size;
            if (_rim != null) _rim.Size = size;
            if (_shade != null) _shade.Size = new Vector2i(width + Shade * 2, 30 + Shade * 2);
            if (_icon != null) _icon.Position = new Vector2i(off + IconX, -7);
            _place.Position = new Vector2i(off + TextX, -5);
            if (_stageLabel != null) _stageLabel.Position = new Vector2i(off + stageX, -5);
            if (_grid != null) _grid.Position = new Vector2i(off + gridX, -5);
        }

        public override void Update(float _dt)
        {
            base.Update(_dt);
            Layout();
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 1f;
            EntityPlayerLocal player = xui?.playerUI?.entityPlayer;
            int stage = player != null ? player.gameStage : 0;
            if (stage != _stage)
            {
                _stage = stage;

                RefreshBindings();
            }
        }

        public override bool GetBindingValueInternal(ref string value, string bindingName)
        {
            if (bindingName == "mui_gamestage")
            {
                value = _stage > 0 ? string.Format(Localization.Get("mothuiGameStage"), _stage) : "";
                return true;
            }
            return base.GetBindingValueInternal(ref value, bindingName);
        }
    }
}
