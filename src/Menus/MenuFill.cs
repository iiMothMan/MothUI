using System.Collections.Generic;
using UnityEngine;

namespace MothUI
{
    public class XUiC_MenuFill : XUiController
    {
        const float Gap = 20f, ButtonsTop = 80f, Band = 24f, Smallest = 60f;
        static readonly string[] Bars = { "dm_bar", "dm_bar_enabled" };
        static readonly HashSet<string> Skip = new HashSet<string> { "buttons", "dm_bar", "progress" };

        sealed class Piece
        {
            public XUiView V;
            public Vector2i Size, Pos;
            public bool Shift;
        }

        string _panel = "";
        readonly HashSet<string> _shift = new HashSet<string>();
        List<Piece> _pieces;
        float _bottom, _next;
        int _delta;

        public override bool ParseAttribute(string _name, string _value)
        {
            switch (_name)
            {
                case "panel": _panel = _value; return true;
                case "shift":
                    foreach (string s in _value.Split(','))
                        if (s.Trim().Length > 0) _shift.Add(s.Trim());
                    return true;
            }
            return base.ParseAttribute(_name, _value);
        }

        public override void OnOpen()
        {
            Fill();
            base.OnOpen();
            _next = 0f;
        }

        public override void Update(float _dt)
        {
            base.Update(_dt);
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 0.25f;
            Fill();
        }

        void Fill()
        {
            XUiController window = GearCrafting.WindowOf(this);
            Transform wt = window?.ViewComponent?.UiTransform;
            Camera cam = xui?.playerUI?.camera;
            if (wt == null || cam == null) return;
            if (_pieces == null && !Gather(window)) return;

            float stop = wt.InverseTransformPoint(cam.ViewportToWorldPoint(new Vector3(0.5f, 0f, 0f))).y + ButtonsTop + Gap;
            foreach (XUiController w in WindowGroup?.Controller?.Children ?? new List<XUiController>())
                foreach (string id in Bars)
                {
                    XUiView bar = w.GetChildById(id)?.ViewComponent;
                    if (bar?.UiTransform != null && bar.IsVisible && SaveInfoProvider.DataLimitEnabled)
                        stop = Mathf.Max(stop, wt.InverseTransformPoint(bar.UiTransform.position).y + Gap);
                }
            int delta = Mathf.Max(0, Mathf.FloorToInt(_bottom - stop));
            if (Mathf.Abs(delta - _delta) > 2) Apply(delta);
        }

        bool Gather(XUiController window)
        {
            XUiView panel = window.GetChildById(_panel)?.ViewComponent;
            if (panel == null) return false;
            _bottom = Bottom(panel);
            _pieces = new List<Piece>();
            Walk(window, false);
            return true;
        }

        void Walk(XUiController c, bool shifted)
        {
            if (c?.Children == null) return;
            foreach (XUiController child in c.Children)
            {
                XUiView v = child.ViewComponent;
                if (v == null || child == this || Skip.Contains(v.ID)) continue;
                bool shift = !shifted && _shift.Contains(v.ID);
                if (shift)
                    _pieces.Add(new Piece { V = v, Pos = v.Position, Size = v.Size, Shift = true });
                else if (!shifted && v.Size.y >= Smallest && !(v is XUiV_LabelBase || v is XUiV_Grid || v is XUiV_Table))
                {
                    float b = Bottom(v);
                    if (b >= _bottom - 1f && b <= _bottom + Band) _pieces.Add(new Piece { V = v, Pos = v.Position, Size = v.Size });
                }
                Walk(child, shifted || shift);
            }
        }

        static float Bottom(XUiView v)
        {
            float y = 0f;
            for (XUiController c = v.Controller; c != null && !(c.ViewComponent is XUiV_Window); c = c.Parent)
                if (c.ViewComponent != null) y += c.ViewComponent.PaddedPosition.y;
            UIWidget.Pivot pivot = v is XUiView_WidgetBased w ? w.Pivot : UIWidget.Pivot.TopLeft;
            switch (pivot)
            {
                case UIWidget.Pivot.TopLeft:
                case UIWidget.Pivot.Top:
                case UIWidget.Pivot.TopRight:
                    return y - v.Size.y;
                case UIWidget.Pivot.BottomLeft:
                case UIWidget.Pivot.Bottom:
                case UIWidget.Pivot.BottomRight:
                    return y;
                default:
                    return y - v.Size.y / 2f;
            }
        }

        void Apply(int delta)
        {
            _delta = delta;
            foreach (Piece p in _pieces)
            {
                if (p.V == null) continue;
                if (p.Shift) p.V.Position = new Vector2i(p.Pos.x, p.Pos.y - delta);
                else p.V.Size = new Vector2i(p.Size.x, p.Size.y + delta);
                if (p.V is XUiV_ScrollView sv) sv.scrollbarChanged();
            }
            Preview();
        }

        void Preview()
        {
            XUiC_WorldGenerationPreview pv = GearCrafting.WindowOf(this)?.GetChildByType<XUiC_WorldGenerationPreview>();
            RenderTextureSystem rts = pv?.renderTextureSystem;
            XUiV_Texture tex = pv?.uiPreviewTexture;
            if (rts?.RenderTex == null || rts.cam == null || tex == null) return;
            Vector2i s = tex.Size;
            if (s.x <= 0 || s.y <= 0 || (rts.RenderTex.width == s.x && rts.RenderTex.height == s.y)) return;
            RenderTexture old = rts.RenderTex;
            var made = new RenderTexture(s.x, s.y, 24);
            rts.cam.targetTexture = made;
            rts.RenderTex = made;
            tex.Texture = made;
            old.Release();
            Object.Destroy(old);
        }
    }
}
