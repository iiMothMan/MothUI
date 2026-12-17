using System.Collections.Generic;
using UnityEngine;

namespace MothUI
{
    public class XUiC_FitHint : XUiController
    {
        string _labelName = "mui_hinttext";
        int _vpad = 8;
        XUiV_Label _label;
        readonly List<KeyValuePair<XUiView, int>> _views = new List<KeyValuePair<XUiView, int>>();
        int _minHeight, _height = -1;

        public override bool ParseAttribute(string _name, string _value)
        {
            switch (_name)
            {
                case "label": _labelName = _value; return true;
                case "vpad":
                    if (int.TryParse(_value, out int v)) _vpad = v;
                    return true;
            }
            return base.ParseAttribute(_name, _value);
        }

        public override void Init()
        {
            base.Init();
            _minHeight = ViewComponent.Size.y;
            _label = GetChildById(_labelName)?.ViewComponent as XUiV_Label;
            Collect(this);
            if (_label == null) Log.Warning("[MothUI] FitHint: no label '" + _labelName + "' in it.");
        }

        void Collect(XUiController c)
        {
            foreach (XUiController child in c.Children)
            {
                if (child.ViewComponent == null || child.ViewComponent == _label) continue;
                _views.Add(new KeyValuePair<XUiView, int>(child.ViewComponent, child.ViewComponent.Size.y));
                Collect(child);
            }
        }

        public override void Update(float _dt)
        {
            base.Update(_dt);
            UILabel label = _label?.label;
            if (label == null || string.IsNullOrEmpty(label.text)) return;
            int height = Mathf.Max(_minHeight, -_label.Position.y + Mathf.CeilToInt(label.printedSize.y) + _vpad);
            if (height == _height) return;
            int grow = height - _minHeight;
            _height = height;
            ViewComponent.Size = new Vector2i(ViewComponent.Size.x, height);
            foreach (var v in _views) v.Key.Size = new Vector2i(v.Key.Size.x, v.Value + grow);
        }
    }
}
