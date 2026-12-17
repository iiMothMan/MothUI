using System.Collections.Generic;
using UnityEngine;

namespace MothUI
{
    public class XUiC_FitPill : XUiController
    {
        const int Shade = 18;

        string _labelName = "lblText";
        int _pad = 20, _vpad = 8;
        XUiV_Label _label;
        readonly List<XUiView> _sprites = new List<XUiView>();
        int _width = -1, _height = -1, _minHeight;
        bool _shown = true;

        public override bool ParseAttribute(string _name, string _value)
        {
            switch (_name)
            {
                case "label": _labelName = _value; return true;
                case "pad":
                    if (int.TryParse(_value, out int p)) _pad = p;
                    return true;
                case "vpad":
                    if (int.TryParse(_value, out int v)) _vpad = v;
                    return true;
            }
            return base.ParseAttribute(_name, _value);
        }

        public override void Init()
        {
            base.Init();
            _label = Parent?.GetChildById(_labelName)?.ViewComponent as XUiV_Label;
            _minHeight = ViewComponent.Size.y;
            foreach (XUiController child in Children)
            {
                if (child.ViewComponent is XUiV_Sprite) _sprites.Add(child.ViewComponent);
                else if (child.ViewComponent is Kit.XUiV_MuiBox box)
                {
                    _sprites.Add(box);
                    box.RadiusAttr = (_minHeight / 2).ToString();
                }
            }
            if (_label == null) Log.Warning("[MothUI] FitPill: no label '" + _labelName + "' beside it.");
        }

        public override void Update(float _dt)
        {
            base.Update(_dt);
            UILabel label = _label?.label;
            bool show = label != null && !string.IsNullOrEmpty(label.text) && label.printedSize.x > 0f;
            if (show != _shown)
            {
                _shown = show;
                ViewComponent.IsVisible = show;
            }
            if (!show) return;
            int width = Mathf.CeilToInt(label.printedSize.x) + _pad * 2;
            int height = Mathf.Max(_minHeight, Mathf.CeilToInt(label.printedSize.y) + _vpad * 2);
            if (width == _width && height == _height) return;
            _width = width;
            _height = height;
            Vector2i at = _label.Position;
            ViewComponent.Position = new Vector2i(at.x - width / 2, at.y + height / 2);
            ViewComponent.Size = new Vector2i(width, height);
            foreach (XUiView s in _sprites)
            {
                bool shade = s.ID == "mui_shade";
                s.Size = shade ? new Vector2i(width + Shade * 2, height + Shade * 2) : new Vector2i(width, height);
            }
        }
    }
}
