using System.Collections.Generic;
using UnityEngine;

namespace MothUI
{
    public class XUiC_MessageFeed : XUiController
    {
        const int Gap = 6;
        const float StaleSeconds = 4f;

        static XUiC_MessageFeed _instance;
        readonly List<XUiC_MessageEntry> _rows = new List<XUiC_MessageEntry>();
        readonly List<XUiC_MessageEntry> _order = new List<XUiC_MessageEntry>();
        bool _shownOnce;

        public static bool Ready => _instance != null && _instance._rows.Count > 0;

        public override void Init()
        {
            base.Init();
            GetChildrenByType(_rows);
            _instance = this;
            if (_rows.Count == 0) Log.Warning("[MothUI] The message window has no rows; game messages stay where the game puts them.");
        }

        public override void Cleanup()
        {
            base.Cleanup();
            if (_instance == this) _instance = null;
        }

        public override void Update(float _dt)
        {
            base.Update(_dt);
            EntityPlayerLocal player = xui?.playerUI?.entityPlayer;
            if (player != null && player.IsDead())
            {
                foreach (XUiC_MessageEntry row in _order) row.FadeOut();
                Messages.Queue.Clear();
            }

            ErrorConsole.Note();
            foreach (Messages.Pending message in Messages.Queue)
            {
                if (message.Unpin) Unpin(message.PinKey);
                else if (message.PinKey != null) TakePinned(message);
                else if (!_shownOnce || Time.time - message.Time <= StaleSeconds) Take(message);
            }
            Messages.Queue.Clear();
            _shownOnce = true;

            int shown = 0;
            foreach (XUiC_MessageEntry row in _order)
                if (!row.Pinned && !row.Leaving && ++shown > Config.MaxMessages) row.FadeOut();

            _order.RemoveAll(row => !row.Active);
            int y = 0;
            foreach (XUiC_MessageEntry row in _order)
            {
                row.TargetY = -y;
                y += row.Height + Gap;
            }
        }

        int PinnedCount()
        {
            int n = 0;
            while (n < _order.Count && _order[n].PinKey != null) n++;
            return n;
        }

        void Take(Messages.Pending message)
        {
            XUiC_MessageEntry row = _order.Find(r => !r.Pinned && !r.Leaving && r.Text == message.Text);
            if (row != null) row.Repeat();
            else
            {
                row = FreeRow();
                row.Begin(message.Text, message.Kind, null);
                row.Style(message);
            }
            Sounds.Play(message.Sound);
            _order.Remove(row);
            _order.Insert(PinnedCount(), row);
        }

        void TakePinned(Messages.Pending message)
        {
            XUiC_MessageEntry row = _order.Find(r => !r.Leaving && r.PinKey == message.PinKey);
            if (row != null)
            {
                if (row.Text != message.Text)
                {
                    row.Begin(message.Text, message.Kind, message.PinKey);
                    row.Style(message);
                }
                return;
            }
            row = FreeRow();
            row.Begin(message.Text, message.Kind, message.PinKey);
            row.Style(message);
            _order.Remove(row);
            _order.Insert(PinnedCount(), row);
        }

        void Unpin(string key)
        {
            foreach (XUiC_MessageEntry row in _order)
                if (row.PinKey == key) row.FadeOut();
        }

        XUiC_MessageEntry FreeRow()
        {
            XUiC_MessageEntry row = _rows.Find(r => !r.Active);
            if (row != null) return row;
            for (int i = _order.Count - 1; i >= 0; i--)
                if (!_order[i].Pinned) return _order[i];
            return _order[_order.Count - 1];
        }
    }

    public class XUiC_MessageEntry : XUiController
    {
        const float InSeconds = 0.22f, OutSeconds = 0.6f, SlideIn = 28f, MoveSpeed = 14f, RimAlpha = 0.094f;
        const float GlowDelay = 0.1f, GlowSeconds = 1.1f, GlowPeak = 0.3f, GlowAlpha = 0.6f;
        const int EdgeX = 8, EdgeWidth = 3, EdgeInsetY = 8, PadLeft = 21, PadRight = 16, PadY = 8, MinHeight = 38;
        const int RingSize = 30, IconSize = 16, IconTextX = PadLeft + RingSize + 12, SubGap = 2, GlowOut = 18;

        static readonly Color TextColor = new Color32(213, 216, 219, 255);
        static readonly Color SubColor = new Color32(163, 169, 175, 255);
        static readonly Color InfoColor = new Color(1f, 1f, 1f, 0.4f);
        static readonly Color GoodColor = new Color32(111, 207, 142, 255);

        enum State { Idle, In, Hold, Out }

        XUiV_Sprite _glass, _rim, _edge, _glow, _ring, _icon;
        XUiV_Label _label, _sub;
        State _state;
        float _t, _hold, _alpha, _y, _glowT = -1f;
        bool _placed, _hasStrip, _itemIcon;
        int _width;
        MessageKind _kind;
        Color _strip;

        public string Text { get; private set; }

        public string PinKey { get; private set; }
        public bool Pinned => PinKey != null && _state != State.Out;
        public bool Active => _state != State.Idle;
        public bool Leaving => _state == State.Out;
        public int Height { get; private set; } = MinHeight;
        public int TargetY { get; set; }

        public override void Init()
        {
            base.Init();
            _glass = GetChildById("glass")?.ViewComponent as XUiV_Sprite;
            _rim = GetChildById("rim")?.ViewComponent as XUiV_Sprite;
            _edge = GetChildById("edge")?.ViewComponent as XUiV_Sprite;
            _label = GetChildById("text")?.ViewComponent as XUiV_Label;
            _glow = GetChildById("glow")?.ViewComponent as XUiV_Sprite;
            _ring = GetChildById("ring")?.ViewComponent as XUiV_Sprite;
            _icon = GetChildById("icon")?.ViewComponent as XUiV_Sprite;
            _sub = GetChildById("sub")?.ViewComponent as XUiV_Label;
            ViewComponent.IsVisible = false;
        }

        internal void Style(Messages.Pending m)
        {
            _hasStrip = m.HasStrip;
            _strip = m.Strip;
            _glowT = m.Glow && m.HasStrip ? 0f : -1f;
            if (m.Seconds > 0f) _hold = m.Seconds;
            bool sub = !string.IsNullOrEmpty(m.Sub);
            if (_sub != null)
            {
                _sub.Text = sub ? m.Sub : "";
                _sub.IsVisible = sub;
            }
            bool icon = !string.IsNullOrEmpty(m.Icon) && _ring != null && _icon != null;
            if (_ring != null) _ring.IsVisible = icon;
            if (_icon != null) _icon.IsVisible = icon;
            _itemIcon = icon && Banners.SetIcon(_icon, m.Icon);
            _width = 0;
            ApplyAlpha();
        }

        public void Begin(string text, MessageKind kind, string pinKey)
        {
            Text = text;
            PinKey = pinKey;
            _kind = kind;
            _hold = Config.MessageSeconds + Mathf.Min(4f, Mathf.Max(0, text.Length - 60) * 0.04f);
            if (_state == State.Idle)
            {
                _state = State.In;
                _t = 0f;
                _alpha = 0f;
                _placed = false;
            }
            else if (_state == State.Out)
            {
                _state = State.In;
                _t = _alpha * InSeconds;
            }
            else if (_state == State.Hold)
            {
                _t = 0f;
            }
            _width = 0;
            Height = MinHeight;
            if (_label != null) _label.Text = text;
            ApplyAlpha();
            ViewComponent.IsVisible = true;
        }

        public void Repeat()
        {
            if (_state == State.Out) { _state = State.In; _t = _alpha * InSeconds; }
            else if (_state == State.Hold) _t = 0f;
        }

        public void FadeOut()
        {
            if (_state == State.In || _state == State.Hold) { _state = State.Out; _t = (1f - _alpha) * OutSeconds; }
        }

        public override void Update(float _dt)
        {
            base.Update(_dt);
            if (_state == State.Idle) return;

            Measure();
            _t += _dt;
            if (_glowT >= 0f) _glowT += _dt;
            float slide = 0f;
            switch (_state)
            {
                case State.In:
                    float k = Mathf.Clamp01(_t / InSeconds);
                    _alpha = k;
                    slide = -SlideIn * (1f - k) * (1f - k);
                    if (k >= 1f) { _state = State.Hold; _t = 0f; }
                    break;
                case State.Hold:
                    _alpha = 1f;
                    if (PinKey == null && _t >= _hold) { _state = State.Out; _t = 0f; }
                    break;
                case State.Out:
                    _alpha = 1f - Mathf.Clamp01(_t / OutSeconds);
                    if (_alpha <= 0f)
                    {
                        _state = State.Idle;
                        PinKey = null;
                        ViewComponent.IsVisible = false;
                        return;
                    }
                    break;
            }

            if (Config.ReduceMotion) slide = 0f;
            _y = _placed && !Config.ReduceMotion ? Mathf.Lerp(_y, TargetY, 1f - Mathf.Exp(-MoveSpeed * _dt)) : TargetY;
            _placed = true;
            ViewComponent.Position = new Vector2i(Mathf.RoundToInt(slide), Mathf.RoundToInt(_y));
            ApplyAlpha();
        }

        void Measure()
        {
            UILabel label = _label?.label;
            if (label == null) return;
            Vector2 size = label.printedSize;
            if (size.x <= 0f) return;
            bool icon = _ring != null && _ring.IsVisible, sub = _sub != null && _sub.IsVisible && _sub.label != null;
            Vector2 subSize = sub ? _sub.label.printedSize : Vector2.zero;
            int x = icon ? IconTextX : PadLeft;
            int titleH = Mathf.CeilToInt(size.y), textH = titleH + (sub ? SubGap + Mathf.CeilToInt(subSize.y) : 0);
            int width = Mathf.CeilToInt(Mathf.Max(size.x, subSize.x)) + x + PadRight;
            int height = Mathf.Max(icon ? RingSize + PadY * 2 : MinHeight, textH + PadY * 2);
            if (width == _width && height == Height) return;
            _width = width;
            Height = height;
            var whole = new Vector2i(width, height);
            if (_glass != null) _glass.Size = whole;
            if (_rim != null) _rim.Size = whole;
            if (_edge != null)
            {
                _edge.Position = new Vector2i(EdgeX, -EdgeInsetY);
                _edge.Size = new Vector2i(EdgeWidth, height - EdgeInsetY * 2);
            }
            int top = -(height - textH) / 2;
            _label.Position = new Vector2i(x, top);
            if (sub) _sub.Position = new Vector2i(x, top - titleH - SubGap);
            if (icon)
            {
                int ringY = -(height - RingSize) / 2;
                _ring.Position = new Vector2i(PadLeft, ringY);
                _icon.Position = new Vector2i(PadLeft + (RingSize - IconSize) / 2, ringY - (RingSize - IconSize) / 2);
            }
            if (_glow != null)
            {
                _glow.Position = new Vector2i(-GlowOut, GlowOut);
                _glow.Size = new Vector2i(width + GlowOut * 2, height + GlowOut * 2);
            }
            ViewComponent.Size = whole;
        }

        void ApplyAlpha()
        {
            Color kind = _hasStrip ? _strip : _kind == MessageKind.Warning ? Config.Accent : _kind == MessageKind.Good ? GoodColor : InfoColor;
            if (_glass != null) _glass.Color = new Color(Theme.GlassRgb.r, Theme.GlassRgb.g, Theme.GlassRgb.b, Config.Glass * _alpha);
            if (_rim != null) _rim.Color = new Color(1f, 1f, 1f, RimAlpha * _alpha);
            if (_edge != null) _edge.Color = new Color(kind.r, kind.g, kind.b, (_hasStrip ? 1f : kind.a) * _alpha);
            if (_label != null) _label.Color = new Color(TextColor.r, TextColor.g, TextColor.b, _alpha);
            if (_sub != null && _sub.IsVisible) _sub.Color = new Color(SubColor.r, SubColor.g, SubColor.b, _alpha);
            if (_ring != null && _ring.IsVisible) _ring.Color = new Color(kind.r, kind.g, kind.b, _alpha);
            if (_icon != null && _icon.IsVisible)
                _icon.Color = _itemIcon ? new Color(1f, 1f, 1f, _alpha) : new Color(kind.r, kind.g, kind.b, _alpha);
            if (_glow != null)
            {
                float g = (_glowT - GlowDelay) / GlowSeconds, a = 0f;
                if (_glowT >= 0f && g >= 0f && g <= 1f && !Config.ReduceMotion)
                    a = g < GlowPeak ? g / GlowPeak : 1f - (g - GlowPeak) / (1f - GlowPeak);
                _glow.Color = new Color(kind.r, kind.g, kind.b, GlowAlpha * a * _alpha);
            }
        }
    }
}
