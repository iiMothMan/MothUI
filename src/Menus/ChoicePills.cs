using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace MothUI
{
    public class XUiC_ChoicePills : XUiController
    {
        const int Most = 4;
        const float Gap = 3f, Inset = 3f, CharWidth = 9.5f;
        static readonly Color Idle = new Color(1f, 1f, 1f, 0f), Hover = new Color(1f, 1f, 1f, 0.09f),
                              Text = new Color32(163, 169, 175, 255), TextOn = new Color32(255, 255, 255, 255),
                              TextOff = new Color32(96, 100, 104, 255);

        XUiC_ComboBoxBase _combo;
        readonly XUiController[] _pills = new XUiController[Most];
        readonly XUiV_Sprite[] _bgs = new XUiV_Sprite[Most];
        readonly XUiV_Label[] _texts = new XUiV_Label[Most];
        readonly List<string> _names = new List<string>();
        int _hover = -1, _count = -1;
        bool _on;

        public override void Init()
        {
            base.Init();
            _combo = Parent?.GetChildByType<XUiC_ComboBoxBase>();
            for (int i = 0; i < Most; i++)
            {
                int k = i;
                XUiController p = _pills[i] = GetChildById("p" + i);
                if (p == null) continue;
                _bgs[i] = p.GetChildById("bg")?.ViewComponent as XUiV_Sprite;
                _texts[i] = p.GetChildById("text")?.ViewComponent as XUiV_Label;
                p.OnPress += (_s, _b) => Pick(k);
                p.OnHover += (_s, over) => _hover = over ? k : _hover == k ? -1 : _hover;
            }
        }

        public override void OnOpen()
        {
            base.OnOpen();
            _count = -1;
            _hover = -1;
        }

        public override void Update(float _dt)
        {
            base.Update(_dt);
            if (_combo == null) return;
            if (Elements(_combo) != _count) Decide();
            if (!_on) return;
            int at = Index(), n = _names.Count;
            bool enabled = _combo.Enabled;
            Color accent = Config.Accent;
            for (int i = 0; i < n; i++)
            {
                Color bg = i == at ? accent : i == _hover && enabled ? Hover : Idle;
                if (_bgs[i] != null && _bgs[i].Color != bg) _bgs[i].Color = bg;
                Color t = !enabled ? TextOff : i == at ? TextOn : Text;
                if (_texts[i] != null && _texts[i].Color != t) _texts[i].Color = t;
            }
        }

        void Decide()
        {
            _count = Elements(_combo);
            _names.Clear();
            bool ok = Names(_combo, _names) && _names.Count >= 2 && _names.Count <= Most;
            if (ok)
            {
                float w = (ViewComponent.Size.x - 2f * Inset - Gap * (_names.Count - 1)) / _names.Count;
                foreach (string s in _names)
                    if (string.IsNullOrEmpty(s) || s.Length * CharWidth > w - 10f) ok = false;
                if (ok) Layout(w);
            }
            _on = ok;
            if (ViewComponent.IsVisible != ok) ViewComponent.IsVisible = ok;
            if (_combo.ViewComponent != null && _combo.ViewComponent.IsVisible == ok) _combo.ViewComponent.IsVisible = !ok;
        }

        void Layout(float w)
        {
            int h = ViewComponent.Size.y - 2 * (int)Inset;
            for (int i = 0; i < Most; i++)
            {
                XUiView p = _pills[i]?.ViewComponent;
                if (p == null) continue;
                bool shown = i < _names.Count;
                if (p.IsVisible != shown) p.IsVisible = shown;
                if (!shown) continue;
                int x = Mathf.RoundToInt(Inset + i * (w + Gap)), pw = Mathf.RoundToInt(w);
                p.Position = new Vector2i(x, -(int)Inset);
                p.Size = new Vector2i(pw, h);
                if (_bgs[i] != null) _bgs[i].Size = new Vector2i(pw, h);
                if (_texts[i] != null)
                {
                    _texts[i].Size = new Vector2i(pw - 6, _texts[i].Size.y);
                    _texts[i].Position = new Vector2i(pw / 2, -h / 2);
                    _texts[i].Text = _names[i];
                }
            }
        }

        int Index() => _combo is XUiC_ComboBoxBool b ? (b.Value ? 1 : 0) : _combo.IndexMarkerIndex;

        void Pick(int k)
        {
            if (!_on || _combo == null || !_combo.Enabled || k >= _names.Count) return;
            int guard = Most + 1;
            while (Index() != k && guard-- > 0)
                if (!(Index() < k ? _combo.TryPageUp() : _combo.TryPageDown())) break;
        }

        static int Elements(XUiC_ComboBoxBase c) => c is XUiC_ComboBoxBool ? 2 : List(c)?.Count ?? -1;

        static IList List(XUiC_ComboBoxBase c) => Generic(c, "XUiC_ComboBoxList`1")?.GetField("Elements")?.GetValue(c) as IList;

        static Type Generic(object o, string name)
        {
            for (Type t = o?.GetType(); t != null; t = t.BaseType)
                if (t.IsGenericType && t.GetGenericTypeDefinition().Name == name) return t;
            return null;
        }

        static bool Names(XUiC_ComboBoxBase c, List<string> into)
        {
            try
            {
                if (c is XUiC_ComboBoxBool b)
                {
                    foreach (bool v in new[] { false, true })
                        into.Add(b.CustomValueFormatter != null ? b.CustomValueFormatter(v)
                            : !string.IsNullOrEmpty(b.LocalizationPrefix) ? Localization.Get(b.LocalizationPrefix + (v ? "On" : "Off"))
                            : v ? "Yes" : "No");
                    return true;
                }
                Type list = Generic(c, "XUiC_ComboBoxList`1");
                if (list == null || !(list.GetField("Elements")?.GetValue(c) is IList elements)) return false;
                int min = (int)list.GetProperty("MinIndex").GetValue(c), max = (int)list.GetProperty("MaxIndex").GetValue(c);
                bool reverse = (bool)list.GetField("reverseList").GetValue(c);
                string prefix = list.GetProperty("LocalizationPrefix").GetValue(c) as string;
                bool anyCase = (bool)list.GetProperty("LocalizationKeyCaseInsensitive").GetValue(c);
                Delegate format = Generic(c, "XUiC_ComboBox`1")?.GetField("CustomValueFormatter")?.GetValue(c) as Delegate;
                max = Math.Min(max, elements.Count - 1);
                min = Math.Max(0, min);
                if (max - min + 1 > Most) return true;
                for (int i = 0; i <= max - min; i++)
                {
                    object e = elements[reverse ? max - i : min + i];
                    string text = format != null ? format.DynamicInvoke(e) as string
                        : e == null ? "" : !string.IsNullOrEmpty(prefix) ? Localization.Get(prefix + e, anyCase) : e.ToString();
                    into.Add(text ?? "");
                }
                return true;
            }
            catch (Exception e)
            {
                Log.Warning("[MothUI] options pills: " + e.Message);
                return false;
            }
        }
    }
}
