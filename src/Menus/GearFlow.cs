using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace MothUI
{
    public class XUiC_GearFlow : XUiController
    {
        int _pitch = 54, _cols = 7;
        string _below = "mui_below", _panelName = "mui_tabpanel", _tabs = "";
        XUiController _window;
        XUiView _belowView;
        Vector2i _belowHome;
        XUiV_Label _note;
        Kit.XUiV_MuiBox _panel;
        readonly List<XUiController> _ours = new List<XUiController>(), _theirs = new List<XUiController>();
        readonly Dictionary<string, string> _dockAt = new Dictionary<string, string>(), _whenAt = new Dictionary<string, string>();
        readonly List<KeyValuePair<XUiController, string>> _docked = new List<KeyValuePair<XUiController, string>>();
        readonly List<KeyValuePair<XUiView, string>> _when = new List<KeyValuePair<XUiView, string>>();
        bool _ready;
        float _next;
        int _shownTheirs = -1, _shownTabs = -1;

        public override bool ParseAttribute(string _name, string _value)
        {
            switch (_name)
            {
                case "pitch":
                    int.TryParse(_value, out _pitch);
                    return true;
                case "cols":
                    int.TryParse(_value, out _cols);
                    _cols = Mathf.Max(1, _cols);
                    return true;
                case "below":
                    _below = _value;
                    return true;
                case "panel":
                    _panelName = _value;
                    return true;
                case "tabs":
                    _tabs = _value;
                    return true;
                case "docks":
                    Pairs(_value, _dockAt);
                    return true;
                case "when":
                    Pairs(_value, _whenAt);
                    return true;
            }
            return base.ParseAttribute(_name, _value);
        }

        static void Pairs(string text, Dictionary<string, string> into)
        {
            foreach (string one in text.Split(';'))
            {
                int eq = one.IndexOf('=');
                if (eq > 0) into[one.Substring(0, eq).Trim()] = one.Substring(eq + 1).Trim();
            }
        }

        public override void Init()
        {
            base.Init();
            _window = GearCrafting.WindowOf(this);
            _belowView = _window?.GetChildById(_below)?.ViewComponent;
            if (_belowView != null) _belowHome = _belowView.Position;
            _note = _window?.GetChildById("mui_flownote")?.ViewComponent as XUiV_Label;
            _panel = _window?.GetChildById(_panelName)?.ViewComponent as Kit.XUiV_MuiBox;
            foreach (KeyValuePair<string, string> w in _whenAt)
            {
                XUiView v = _window?.GetChildById(w.Key)?.ViewComponent;
                if (v != null) _when.Add(new KeyValuePair<XUiView, string>(v, w.Value));
            }
        }

        public override void OnOpen()
        {
            base.OnOpen();
            _next = 0f;
        }

        public override void Update(float _dt)
        {
            base.Update(_dt);
            if (_window == null) return;
            if (!_ready) Collect();
            Tabs();
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 0.5f;
            Place();
        }

        void Collect()
        {
            _ready = true;
            var stacks = new List<XUiController>();
            Gather(_window, stacks);
            foreach (XUiController s in stacks)
            {
                XUiController h = Holder(s);
                string id = h?.ViewComponent?.ID ?? "";
                if (h == null || id.StartsWith("mui_slot") || _ours.Contains(h) || _theirs.Contains(h) || _docked.Exists(d => d.Key == h)) continue;
                if (_dockAt.TryGetValue(id, out string tab)) _docked.Add(new KeyValuePair<XUiController, string>(h, tab));
                else (id.StartsWith("mui_flow") ? _ours : _theirs).Add(h);
            }
            if (_theirs.Count > 0)
                Log.Out("[MothUI] gear panel: " + _theirs.Count + " slot(s) from other mods in the survival gear row");
        }

        static void Gather(XUiController c, List<XUiController> into)
        {
            foreach (XUiController k in c.Children)
            {
                if (k is XUiC_EquipmentStack || k is XUiC_ItemStack) into.Add(k);
                else Gather(k, into);
            }
        }

        XUiController Holder(XUiController s)
        {
            XUiController h = s;
            while (h.Parent != null && h.Parent != _window && h.Parent.ViewComponent?.ID != "mui_gear") h = h.Parent;
            return h.Parent == null ? null : h;
        }

        Vector2i InWindow(XUiController c)
        {
            int x = 0, y = 0;
            for (; c != null && c != _window; c = c.Parent)
            {
                if (c.ViewComponent == null) continue;
                x += c.ViewComponent.Position.x;
                y += c.ViewComponent.Position.y;
            }
            return new Vector2i(x, y);
        }

        void Tabs()
        {
            if (_panel == null) return;
            int bits = 0, bit = 1;
            foreach (KeyValuePair<XUiController, string> d in _docked)
            {
                if (d.Key.ViewComponent != null && d.Key.ViewComponent.IsVisible) bits |= bit;
                bit <<= 1;
            }
            foreach (KeyValuePair<XUiView, string> w in _when)
            {
                if (w.Key.IsVisible) bits |= bit;
                bit <<= 1;
            }
            if (bits == _shownTabs) return;
            _shownTabs = bits;
            var parts = new List<string>();
            if (_tabs.Length > 0) parts.Add(_tabs);
            bit = 1;
            foreach (KeyValuePair<XUiController, string> d in _docked)
            {
                if ((bits & bit) != 0) parts.Add(d.Value);
                bit <<= 1;
            }
            foreach (KeyValuePair<XUiView, string> w in _when)
            {
                if ((bits & bit) != 0) parts.Add(w.Value);
                bit <<= 1;
            }
            _panel.TabAttr = string.Join(";", parts.ToArray());
        }

        static void Move(XUiView v, Vector2i at)
        {
            if (v.Position == at) return;
            v.Position = at;
            if (v.UiTransform != null) v.UiTransform.localPosition = new Vector3(at.x, at.y, v.UiTransform.localPosition.z);
        }

        static float Num(string s) =>
            float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out float v) ? v : 0f;

        void Place()
        {
            Vector2i box = _panel != null ? InWindow(_panel.Controller) : new Vector2i(0, 0);
            int boxW = _panel != null ? _panel.Size.x : 0;
            foreach (KeyValuePair<XUiController, string> d in _docked)
            {
                XUiView v = d.Key.ViewComponent;
                string[] t = d.Value.Split(',');
                if (v == null || !v.IsVisible || t.Length != 4) continue;
                float at = Num(t[1]), length = Num(t[2]), depth = Num(t[3]);
                int x = t[0].Trim() == "left" ? -Mathf.RoundToInt((depth + v.Size.x) / 2f) : boxW + Mathf.RoundToInt((depth - v.Size.x) / 2f);
                int y = -Mathf.RoundToInt(at + (length - v.Size.y) / 2f);
                Vector2i parent = InWindow(d.Key.Parent);
                Move(v, new Vector2i(box.x + x - parent.x, box.y + y - parent.y));
            }

            Vector2i origin = InWindow(this);
            var shown = new List<XUiController>();
            int theirs = 0;
            foreach (List<XUiController> list in new[] { _ours, _theirs })
                foreach (XUiController h in list)
                {
                    if (h.ViewComponent == null || !h.ViewComponent.IsVisible) continue;
                    shown.Add(h);
                    if (list == _theirs) theirs++;
                }
            int width = ViewComponent != null ? ViewComponent.Size.x : _cols * _pitch;
            for (int i = 0; i < shown.Count; i++)
            {
                XUiView v = shown[i].ViewComponent;
                int inLine = Mathf.Min(_cols, shown.Count - i / _cols * _cols);
                int left = (width - ((inLine - 1) * _pitch + v.Size.x)) / 2;
                Vector2i parent = InWindow(shown[i].Parent);
                Move(v, new Vector2i(origin.x + left + i % _cols * _pitch - parent.x, origin.y - i / _cols * _pitch - parent.y));
            }
            int rows = Mathf.Max(1, (shown.Count + _cols - 1) / _cols);
            if (_belowView != null)
            {
                var below = new Vector2i(_belowHome.x, _belowHome.y - (rows - 1) * _pitch);
                Move(_belowView, below);
            }
            if (_note != null && theirs != _shownTheirs)
            {
                _shownTheirs = theirs;
                _note.Text = theirs > 0 ? string.Format(Localization.Get("mothuiFromMods"), theirs) : "";
            }
        }
    }
}
