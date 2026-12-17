using System.Collections.Generic;

namespace MothUI
{
    public class XUiC_MenuCover : XUiController
    {
        readonly HashSet<string> _names = new HashSet<string>();
        readonly List<XUiV_Window> _hidden = new List<XUiV_Window>();

        public override bool ParseAttribute(string _name, string _value)
        {
            if (_name == "windows")
            {
                foreach (string s in _value.Split(','))
                    if (s.Trim().Length > 0) _names.Add(s.Trim());
                return true;
            }
            return base.ParseAttribute(_name, _value);
        }

        public override void OnOpen()
        {
            base.OnOpen();
            Show();
            XUiController own = GearCrafting.WindowOf(this);
            foreach (XUiV_Window w in xui?.windows ?? new List<XUiV_Window>())
            {
                if (w == null || !w.IsOpen || !_names.Contains(w.ID) || w.Controller == own) continue;
                w.ForceVisible(0f);
                _hidden.Add(w);
            }
        }

        public override void OnClose()
        {
            Show();
            base.OnClose();
        }

        void Show()
        {
            foreach (XUiV_Window w in _hidden)
                if (w != null && w.IsOpen) w.ForceVisible(1f);
            _hidden.Clear();
        }
    }
}
