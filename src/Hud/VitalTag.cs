using System.Collections.Generic;
using UnityEngine;

namespace MothUI
{
    internal static class VitalTags
    {
        public static readonly Color Incoming = new Color32(120, 200, 110, 255);
        public static readonly Color Room = new Color32(163, 169, 175, 255);
        public static readonly Color Waste = new Color32(240, 150, 60, 255);

        public static string Text(EntityPlayerLocal player, bool water, out Color color)
        {
            color = Room;
            string mode = Config.FoodWaterTag;
            if (mode == "Off" || player == null || player.Stats == null || player.Buffs == null || player.IsDead()) return "";
            Stat s = water ? player.Stats.Water : player.Stats.Food;
            if (s == null) return "";
            float coming = Mathf.Max(0f, player.Buffs.GetCustomVar(water ? "$waterAmountAdd" : "$foodAmountAdd"));
            float full = s.ModifiedMax;
            if (mode == "Steel")
            {
                int n = Mathf.RoundToInt(s.Value + coming - full);
                if (n == 0) return "";
                color = n > 0 ? Waste : Room;
                return n > 0 ? "+" + n : "-" + (-n);
            }
            int c = Mathf.RoundToInt(coming);
            if (c >= 1)
            {
                color = Incoming;
                return "+" + c;
            }
            if (mode == "Simple") return "";
            int room = Mathf.RoundToInt(full - s.Value);
            return room >= 1 ? "-" + room : "";
        }

        public static string Coded(string tag, Color color) =>
            tag.Length == 0 ? "" : " [" + ColorUtility.ToHtmlStringRGB(color) + "]" + tag + "[-]";
    }

    public class XUiC_VitalTag : XUiController
    {
        const int Gap = 5;

        bool _water, _upright;
        string _besideName, _barName;
        XUiV_Label _text;
        XUiView _beside, _bar;
        Vector2i _besideHome, _barHome, _barSize;
        readonly List<XUiView> _barParts = new List<XUiView>();
        readonly List<Vector2i> _partSizes = new List<Vector2i>();
        string _tag = "";
        Color _color;
        float _refresh;
        int _shift;

        public override bool ParseAttribute(string _name, string _value)
        {
            switch (_name)
            {
                case "stat": _water = _value == "Water"; return true;
                case "beside": _besideName = _value; return true;
                case "bar": _barName = _value; return true;
                case "upright": _upright = _value == "true"; return true;
            }
            return base.ParseAttribute(_name, _value);
        }

        public override void Init()
        {
            base.Init();
            _text = GetChildById("mui_tagtext")?.ViewComponent as XUiV_Label;
            if (!string.IsNullOrEmpty(_besideName))
            {
                _beside = Parent?.GetChildById(_besideName)?.ViewComponent;
                if (_beside != null) _besideHome = _beside.Position;
            }

            XUiController box = string.IsNullOrEmpty(_barName) ? null : Parent?.GetChildById(_barName)?.Parent;
            _bar = box?.ViewComponent;
            if (_bar == null) return;
            _barHome = _bar.Position;
            _barSize = _bar.Size;
            foreach (XUiController c in box.Children)
            {
                if (c.ViewComponent == null) continue;
                _barParts.Add(c.ViewComponent);
                _partSizes.Add(c.ViewComponent.Size);
            }
        }

        public override void Update(float _dt)
        {
            base.Update(_dt);
            if ((_refresh -= _dt) <= 0f)
            {
                _refresh = 0.2f;
                string tag = VitalTags.Text(xui?.playerUI?.entityPlayer, _water, out Color color);
                if (tag != _tag || color != _color)
                {
                    _tag = tag;
                    _color = color;
                    IsDirty = true;
                }
            }
            if (IsDirty)
            {
                IsDirty = false;
                if (_text != null) _text.Color = _color;
                RefreshBindings();
            }

            int shift = 0;
            if (_tag.Length > 0 && _text?.label != null)
                shift = _upright ? _text.Size.y : Mathf.CeilToInt(_text.label.printedSize.x) + Gap;
            if (shift != _shift) Lay(shift);
        }

        void Lay(int shift)
        {
            _shift = shift;
            if (_beside != null && !_upright) _beside.Position = new Vector2i(_besideHome.x - shift, _besideHome.y);
            if (_bar == null) return;
            if (_upright)
            {
                _bar.Position = new Vector2i(_barHome.x, _barHome.y - shift);
                _bar.Size = new Vector2i(_barSize.x, Mathf.Max(8, _barSize.y - shift));
            }
            else _bar.Size = new Vector2i(Mathf.Max(8, _barSize.x - shift), _barSize.y);
            for (int i = 0; i < _barParts.Count; i++)
            {
                Vector2i s = _partSizes[i];
                _barParts[i].Size = _upright ? new Vector2i(s.x, Mathf.Max(8, s.y - shift)) : new Vector2i(Mathf.Max(8, s.x - shift), s.y);
            }
        }

        public override bool GetBindingValueInternal(ref string value, string bindingName)
        {
            if (bindingName == "mui_vitaltag")
            {
                value = _tag;
                return true;
            }
            return base.GetBindingValueInternal(ref value, bindingName);
        }
    }

    public class XUiC_GearVitalTags : XUiController
    {
        string _food = "", _water = "";
        float _refresh;

        public override void Update(float _dt)
        {
            base.Update(_dt);
            if ((_refresh -= _dt) <= 0f)
            {
                _refresh = 0.25f;
                EntityPlayerLocal player = xui?.playerUI?.entityPlayer;
                string food = VitalTags.Coded(VitalTags.Text(player, false, out Color fc), fc);
                string water = VitalTags.Coded(VitalTags.Text(player, true, out Color wc), wc);
                if (food != _food || water != _water)
                {
                    _food = food;
                    _water = water;
                    IsDirty = true;
                }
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
                case "mui_foodtag": value = _food; return true;
                case "mui_watertag": value = _water; return true;
            }
            return base.GetBindingValueInternal(ref value, bindingName);
        }
    }
}
