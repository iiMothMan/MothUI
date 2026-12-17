using System.Collections.Generic;
using UnityEngine;

namespace MothUI
{
    public class XUiC_VitalShape : XUiController
    {
        int _bar;
        XUiView _across, _upright;
        readonly List<XUiV_Sprite> _fills = new List<XUiV_Sprite>();
        int _shown = -1;

        public override bool ParseAttribute(string _name, string _value)
        {
            if (_name == "bar")
            {
                int.TryParse(_value, out _bar);
                _bar = Mathf.Clamp(_bar, 0, 3);
                return true;
            }
            return base.ParseAttribute(_name, _value);
        }

        public override void Init()
        {
            base.Init();
            _across = GetChildById("mui_across")?.ViewComponent;
            _upright = GetChildById("mui_upright")?.ViewComponent;
            Collect(this);
        }

        void Collect(XUiController c)
        {
            foreach (XUiController child in c.Children)
            {
                if (child.ViewComponent is XUiV_Sprite s && s.type == UIBasicSprite.Type.Filled) _fills.Add(s);
                Collect(child);
            }
        }

        public override void Update(float _dt)
        {
            base.Update(_dt);
            bool up = Config.BarUpright[_bar], reversed = Config.BarReversed[_bar];
            int state = (up ? 1 : 0) | (reversed ? 2 : 0);
            if (state == _shown) return;
            _shown = state;
            if (_across != null) _across.IsVisible = !up;
            if (_upright != null) _upright.IsVisible = up;
            foreach (XUiV_Sprite s in _fills) s.FillInvert = reversed;
        }
    }
}
