using System;
using System.Collections.Generic;
using System.Globalization;
using Unity.Collections;
using UnityEngine;

namespace MothUI.Kit
{
    public class MuiTexture : UITexture
    {
        public float Px = 1f;
        public override float pixelSize => Px;
    }

    static class KitTextures
    {
        sealed class Entry { public Texture2D Tex; public int Refs; public long Bytes; }
        static readonly Dictionary<string, Entry> All = new Dictionary<string, Entry>();

        static readonly List<string> Idle = new List<string>();
        static long _idleBytes;
        const long IdleBudget = 64L << 20;

        static uint[] _pixels = new uint[0];

        public static Texture2D Take(string key, int w, int h, Action<uint[]> paint)
        {
            if (All.TryGetValue(key, out Entry e))
            {
                if (e.Refs++ == 0)
                {
                    Idle.Remove(key);
                    _idleBytes -= e.Bytes;
                }
                return e.Tex;
            }
            long t0 = PerfProbe.On ? System.Diagnostics.Stopwatch.GetTimestamp() : 0L;
            int n = w * h;
            if (_pixels.Length < n) _pixels = new uint[n];
            paint(_pixels);
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = "MothUI.Kit", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            NativeArray<uint> raw = tex.GetRawTextureData<uint>();
            NativeArray<uint>.Copy(_pixels, 0, raw, 0, n);
            tex.Apply(false, true);
            if (PerfProbe.On) PerfProbe.Painted(System.Diagnostics.Stopwatch.GetTimestamp() - t0);
            All[key] = new Entry { Tex = tex, Refs = 1, Bytes = (long)w * h * 4 };
            return tex;
        }

        public static void Give(string key)
        {
            if (key == null || !All.TryGetValue(key, out Entry e) || e.Refs <= 0) return;
            if (--e.Refs > 0) return;
            Idle.Add(key);
            _idleBytes += e.Bytes;
            while (_idleBytes > IdleBudget && Idle.Count > 0)
            {
                Entry old = All[Idle[0]];
                All.Remove(Idle[0]);
                Idle.RemoveAt(0);
                _idleBytes -= old.Bytes;
                UnityEngine.Object.Destroy(old.Tex);
            }
        }
    }

    public class XUiV_MuiBox : XUiV_TextureBased
    {
        readonly BoxPaint _paint = new BoxPaint();
        bool _accentBody, _accentShadow, _paintDirty = true;
        int _versionSeen = -1;
        float _px;
        Vector2i _paintedSize = new Vector2i(-1, -1);
        Vector2Int _paintedPixels = new Vector2Int(-1, -1);

        MuiTexture _body, _shadow;
        Texture2D _bodyTex, _shadowTex;
        string _bodyKey, _shadowKey;
        bool _bodySliced, _shadowSliced;
        int _bodyB, _shadowB, _reachPx;
        UIRoot _root;
        Camera _cam;

        int _flex;
        float _gap;
        int _align, _justify;
        bool _fitW, _fitH;
        float _contentW, _contentH;
        bool _hasContent;
        readonly List<XUiView> _kids = new List<XUiView>();
        readonly List<float> _main = new List<float>(), _cross = new List<float>(), _grow = new List<float>();

        public XUiV_MuiBox(XUi _xui, string _id) : base(_xui, _id) { }

        string _radius, _fill, _fillTo, _gradient, _stroke, _strokeColor, _shadowText;

        [XuiXmlAttribute("radius")]
        public string RadiusAttr { get => _radius; set => SetPaint(ref _radius, value); }

        [XuiXmlAttribute("fill")]
        public string FillAttr { get => _fill; set => SetPaint(ref _fill, value); }

        [XuiXmlAttribute("fill_to")]
        public string FillToAttr { get => _fillTo; set => SetPaint(ref _fillTo, value); }

        [XuiXmlAttribute("gradient")]
        public string GradientAttr { get => _gradient; set => SetPaint(ref _gradient, value); }

        [XuiXmlAttribute("stroke")]
        public string StrokeAttr { get => _stroke; set => SetPaint(ref _stroke, value); }

        [XuiXmlAttribute("stroke_color")]
        public string StrokeColorAttr { get => _strokeColor; set => SetPaint(ref _strokeColor, value); }

        [XuiXmlAttribute("shadow")]
        public string ShadowAttr { get => _shadowText; set => SetPaint(ref _shadowText, value); }

        string _topLight;

        [XuiXmlAttribute("top_light")]
        public string TopLightAttr { get => _topLight; set => SetPaint(ref _topLight, value); }

        string _tab;
        int _tabLeftPx, _tabRightPx;

        [XuiXmlAttribute("tab")]
        public string TabAttr { get => _tab; set => SetPaint(ref _tab, value); }

        static float RadiusOf(string text)
        {
            text = (text ?? "").Trim();
            if (text.StartsWith("mui_", StringComparison.Ordinal))
            {
                string shape = text.EndsWith("_edge", StringComparison.Ordinal) ? text.Substring(0, text.Length - 5) : text;
                switch (shape)
                {
                    case "mui_panel": return 12f;
                    case "mui_card": return 8f;
                    case "mui_slot": return 9f;
                    case "mui_box": return 4f;
                    case "mui_px": return 0f;
                }
                if (shape == "mui_disc" || shape.StartsWith("mui_pill", StringComparison.Ordinal)) return 9999f;
                return 0f;
            }
            return Math.Max(0f, Num(text));
        }

        [XuiXmlAttribute("flex")]
        public string FlexAttr { get => _flex == 1 ? "row" : _flex == 2 ? "column" : "none"; set { _flex = value == "row" ? 1 : value == "column" ? 2 : 0; SetDirty(); } }

        [XuiXmlAttribute("gap")]
        public string GapAttr { get => F(_gap); set { _gap = Num(value); SetDirty(); } }

        [XuiXmlAttribute("align")]
        public string AlignAttr { get => _align.ToString(); set { _align = value == "center" ? 1 : value == "end" ? 2 : value == "stretch" ? 3 : 0; SetDirty(); } }

        [XuiXmlAttribute("justify")]
        public string JustifyAttr { get => _justify.ToString(); set { _justify = value == "center" ? 1 : value == "end" ? 2 : value == "between" ? 3 : 0; SetDirty(); } }

        [XuiXmlAttribute("fit")]
        public string FitAttr
        {
            get => _fitW ? (_fitH ? "both" : "width") : _fitH ? "height" : "none";
            set { _fitW = value == "width" || value == "both"; _fitH = value == "height" || value == "both"; SetDirty(); }
        }

        void SetPaint(ref string field, string value)
        {
            if (field == value) return;
            field = value;
            _paintDirty = true;
            SetDirty();
        }

        void ReadPaint(float k)
        {
            _accentBody = _accentShadow = false;
            _paint.Radius = RadiusOf(_radius);
            _paint.TopLight = _topLight == "true";
            float stroke = Math.Max(0f, Num(_stroke));

            _paint.Stroke = stroke > 0f ? Mathf.Max(1f, Mathf.Floor(stroke * k + 0.01f)) / k : 0f;
            _paint.Fill = Col(_fill, ref _accentBody);
            _paint.FillTo = Col(_fillTo, ref _accentBody);
            _paint.StrokeColor = Col(_strokeColor, ref _accentBody);
            _paint.GradientDeg = !string.IsNullOrEmpty(_gradient) && _gradient != "none" ? Num(_gradient)
                : !string.IsNullOrEmpty(_fillTo) ? 180f : float.NaN;
            var tabs = new List<BoxPaint.Tab>();
            foreach (string one in (_tab ?? "").Split(';'))
            {
                string[] tab = one.Split(',');
                if (tab.Length != 4 || (tab[0].Trim() != "left" && tab[0].Trim() != "right")) continue;
                var t = new BoxPaint.Tab { Side = tab[0].Trim() == "left" ? 1 : 2, At = Num(tab[1]), Length = Num(tab[2]), Depth = Num(tab[3]) };
                if (t.Length > 0f && t.Depth > 0f) tabs.Add(t);
            }
            _paint.Tabs = tabs.ToArray();
            _paint.ShadowX = _paint.ShadowY = _paint.Blur = _paint.Spread = 0f;
            _paint.ShadowColor = Rgba.Clear;
            string[] parts = (_shadowText ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length >= 5)
            {
                _paint.ShadowX = Num(parts[0]);
                _paint.ShadowY = Num(parts[1]);
                _paint.Blur = Math.Max(0f, Num(parts[2]));
                _paint.Spread = Num(parts[3]);
                _paint.ShadowColor = Col(string.Join(" ", parts, 4, parts.Length - 4), ref _accentShadow);
            }
        }

        static string F(float v) => float.IsNaN(v) ? "" : v.ToString("0.###", CultureInfo.InvariantCulture);

        static float Num(string s) =>
            float.TryParse(s ?? "", NumberStyles.Float, CultureInfo.InvariantCulture, out float v) ? v : 0f;

        const float HighGlass = 0.93f;

        static Rgba Col(string s, ref bool usesAccent)
        {
            s = (s ?? "").Trim();
            if (s.Length == 0 || s == "none" || s == "transparent") return Rgba.Clear;
            if (s == "glass")
            {
                usesAccent = true;
                Color g = Theme.GlassRgb;
                float a = Config.HighContrast ? Mathf.Max(Config.Glass, HighGlass) : Config.Glass;
                return new Rgba(g.r, g.g, g.b, Mathf.Clamp01(a));
            }

            if (s.StartsWith("theme:", StringComparison.OrdinalIgnoreCase))
            {
                usesAccent = true;
                bool dummy = false;
                Rgba c = Col(s.Substring(6), ref dummy);
                float glass = (Config.HighContrast ? Mathf.Max(Config.Glass, HighGlass) : Config.Glass) / 0.62f;
                return new Rgba(c.R, c.G, c.B, Mathf.Clamp01(c.A * glass));
            }

            if (s.StartsWith("rim:", StringComparison.OrdinalIgnoreCase))
            {
                usesAccent = true;
                bool dummy = false;
                Rgba c = Col(s.Substring(4), ref dummy);
                if (Config.HighContrast) c.A = Mathf.Min(0.6f, c.A * 3f + 0.06f);
                return c;
            }
            if (s.StartsWith("faint", StringComparison.OrdinalIgnoreCase))
            {
                usesAccent = true;
                int colon = s.IndexOf(':');
                float a = colon > 0 ? Mathf.Clamp01(Num(s.Substring(colon + 1)) / 255f) : 0.09f;
                if (Config.HighContrast) a = Mathf.Min(0.6f, a * 3f + 0.06f);
                return new Rgba(1f, 1f, 1f, a);
            }
            if (s.StartsWith("accent", StringComparison.OrdinalIgnoreCase))
            {
                usesAccent = true;
                Color a = Config.Accent;
                float alpha = 1f;
                int colon = s.IndexOf(':');
                if (colon > 0) alpha = Mathf.Clamp01(Num(s.Substring(colon + 1)) / 255f);
                return new Rgba(a.r, a.g, a.b, alpha);
            }
            if (s[0] == '#' && (s.Length == 7 || s.Length == 9) &&
                uint.TryParse(s.Substring(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint hex))
            {
                if (s.Length == 7) hex = (hex << 8) | 0xFF;
                return new Rgba((hex >> 24 & 255) / 255f, (hex >> 16 & 255) / 255f, (hex >> 8 & 255) / 255f, (hex & 255) / 255f);
            }
            string[] p = s.Split(',');
            if (p.Length >= 3)
                return new Rgba(Num(p[0]) / 255f, Num(p[1]) / 255f, Num(p[2]) / 255f, p.Length > 3 ? Num(p[3]) / 255f : 1f);
            return Rgba.Clear;
        }

        public override void SetDefaults(XUiController _parent)
        {
            base.SetDefaults(_parent);
            GlobalOpacityModifier = 0f;
        }

        public override void InitView()
        {
            base.InitView();
            _shadow = Child("mui_shade");
            _body = Child("mui_body");
            _paintDirty = true;
            SetDirty();
        }

        MuiTexture Child(string name)
        {
            var go = new GameObject(name) { layer = uiTransform.gameObject.layer };
            go.transform.SetParent(uiTransform, false);
            var t = go.AddComponent<MuiTexture>();
            t.pivot = UIWidget.Pivot.TopLeft;
            t.enabled = false;
            return t;
        }

        public override void Cleanup()
        {
            base.Cleanup();
            KitTextures.Give(_bodyKey);
            KitTextures.Give(_shadowKey);
            _bodyKey = _shadowKey = null;
        }

        Matrix4x4 _seenMatrix;
        int _seenW = -1, _seenH, _seenScreenW, _seenScreenH;
        static int _screenFrame = -1, _screenW, _screenH;

        bool Moved()
        {
            if (uiTransform == null || widget == null) return true;
            if (_screenFrame != Time.frameCount)
            {
                _screenFrame = Time.frameCount;
                _screenW = Screen.width;
                _screenH = Screen.height;
            }
            Matrix4x4 m = uiTransform.localToWorldMatrix;
            int w = widget.width, h = widget.height;
            if (w == _seenW && h == _seenH && _screenW == _seenScreenW && _screenH == _seenScreenH && m == _seenMatrix) return false;
            _seenMatrix = m;
            _seenW = w;
            _seenH = h;
            _seenScreenW = _screenW;
            _seenScreenH = _screenH;
            return true;
        }

        public override void Update(float _dt)
        {
            bool moved = Moved();
            if (moved || size != _paintedSize || ((_accentBody || _accentShadow) && Config.Version != _versionSeen))
            {
                float px = PixelsAUnit();
                bool whole = (_bodyTex != null && !_bodySliced) || (_shadowTex != null && !_shadowSliced);
                if (Mathf.Abs(px - _px) > 0.001f || size != _paintedSize ||
                    (whole && ScreenSize(out Vector2Int pixels) && Resized(pixels)) ||
                    ((_accentBody || _accentShadow) && Config.Version != _versionSeen))
                {
                    _paintDirty = true;
                    SetDirty();
                }
            }
            base.Update(_dt);
            if (_flex != 0) Layout();
            if (moved) Place();
        }

        bool Resized(Vector2Int pixels) => _paint.HasTab
            ? Mathf.Abs(pixels.x - _paintedPixels.x) > 1 || Mathf.Abs(pixels.y - _paintedPixels.y) > 1
            : pixels != _paintedPixels;

        float PixelsAUnit()
        {
            if (uiTransform == null) return 1f;
            if (_root == null) _root = NGUITools.FindInParents<UIRoot>(uiTransform);
            if (_root == null) return 1f;
            float rootScale = Mathf.Abs(_root.transform.lossyScale.y), mine = Mathf.Abs(uiTransform.lossyScale.y);
            float psa = _root.pixelSizeAdjustment;
            if (rootScale <= 0f || mine <= 0f || psa <= 0f) return 1f;
            return Mathf.Clamp(Mathf.Round(mine / rootScale / psa * 50f) / 50f, 0.25f, 6f);
        }

        bool ScreenRect(out Vector3 tl, out Vector3 br)
        {
            tl = br = Vector3.zero;
            if (uiTransform == null || widget == null) return false;
            if (_cam == null) _cam = NGUITools.FindCameraForLayer(uiTransform.gameObject.layer);
            if (_cam == null) return false;
            Vector3[] lc = widget.localCorners;
            tl = _cam.WorldToScreenPoint(uiTransform.TransformPoint(lc[1]));
            br = _cam.WorldToScreenPoint(uiTransform.TransformPoint(lc[3]));
            tl.x = Mathf.Round(tl.x);
            tl.y = Mathf.Round(tl.y);
            br.x = Mathf.Round(br.x);
            br.y = Mathf.Round(br.y);
            return br.x > tl.x && tl.y > br.y;
        }

        bool ScreenSize(out Vector2Int pixels)
        {
            pixels = default;
            if (!ScreenRect(out Vector3 tl, out Vector3 br)) return false;
            pixels = new Vector2Int(Mathf.RoundToInt(br.x - tl.x), Mathf.RoundToInt(tl.y - br.y));
            return true;
        }

        Vector3 ToLocal(Vector3 screen) => uiTransform.InverseTransformPoint(_cam.ScreenToWorldPoint(screen));

        void Place()
        {
            if (_body == null || _shadow == null) return;
            if (!ScreenRect(out Vector3 tl, out Vector3 br))
            {
                if (widget == null) return;
                Vector3[] lc = widget.localCorners;
                if (_body.enabled)
                    Fit(_body, lc[1] - new Vector3(_paint.TabReach(1), 0f, 0f), lc[3] + new Vector3(_paint.TabReach(2), 0f, 0f));
                if (_shadow.enabled)
                {
                    float e = _reachPx / Mathf.Max(0.25f, _px);
                    Fit(_shadow, lc[1] + new Vector3(-e, e, 0f), lc[3] + new Vector3(e, -e, 0f));
                }
                return;
            }
            if (_body.enabled)
            {
                int l = _paint.HasTab ? _tabLeftPx : 0, r = _paint.HasTab ? _tabRightPx : 0;
                Fit(_body, ToLocal(new Vector3(tl.x - l, tl.y, tl.z)), ToLocal(new Vector3(br.x + r, br.y, br.z)));
            }
            if (_shadow.enabled)
            {
                int e = _reachPx;
                Fit(_shadow, ToLocal(new Vector3(tl.x - e, tl.y + e, tl.z)), ToLocal(new Vector3(br.x + e, br.y - e, br.z)));
            }
        }

        static void Fit(MuiTexture child, Vector3 tl, Vector3 br)
        {
            float w = br.x - tl.x, h = tl.y - br.y;
            if (w <= 0f || h <= 0f)
            {
                if (child.enabled) child.enabled = false;
                return;
            }
            int iw = Mathf.Max(2, Mathf.RoundToInt(w)), ih = Mathf.Max(2, Mathf.RoundToInt(h));
            if (child.width != iw || child.height != ih) child.SetDimensions(iw, ih);
            Transform t = child.cachedTransform;
            var scale = new Vector3(w / iw, h / ih, 1f);
            if ((t.localScale - scale).sqrMagnitude > 1e-10f) t.localScale = scale;
            var pos = new Vector3(tl.x, tl.y, 0f);
            if ((t.localPosition - pos).sqrMagnitude > 1e-8f) t.localPosition = pos;
        }

        public override void updateData()
        {
            base.updateData();

            if (_paintDirty) Paint();

            if (!uiTexture.enabled) uiTexture.enabled = true;

            Color c = uiTexture.color;
            c.a = 1f;
            Apply(_body, _bodyTex, _bodySliced, _bodyB, c, widget.depth);
            Apply(_shadow, _shadowTex, _shadowSliced, _shadowB, c, widget.depth - 1);
            Place();
        }

        void Apply(MuiTexture child, Texture2D tex, bool sliced, int b, Color c, int depth)
        {
            if (child == null) return;
            bool on = tex != null;
            if (child.enabled != on) child.enabled = on;
            if (!on) return;
            if (child.mainTexture != tex) child.mainTexture = tex;
            child.type = sliced ? UIBasicSprite.Type.Sliced : UIBasicSprite.Type.Simple;
            child.border = sliced ? new Vector4(b, b, b, b) : Vector4.zero;
            child.Px = sliced ? 1f / Mathf.Max(0.25f, _px) : 1f;
            if (child.color != c) child.color = c;
            if (child.depth != depth) child.depth = depth;
        }

        const int MaxTex = 2048;

        void Paint()
        {
            _paintDirty = false;
            float k = _px = PixelsAUnit();
            _versionSeen = Config.Version;
            ReadPaint(k);

            _paint.Radius = Mathf.Min(_paint.Radius, Mathf.Min(Mathf.Max(1, size.x), Mathf.Max(1, size.y)) / 2f);
            _paintedSize = size;
            if (!ScreenSize(out Vector2Int pixels))
                pixels = new Vector2Int(Mathf.Max(1, Mathf.RoundToInt(size.x * k)), Mathf.Max(1, Mathf.RoundToInt(size.y * k)));
            _paintedPixels = pixels;
            int pw = Mathf.Max(2, pixels.x), ph = Mathf.Max(2, pixels.y);

            int sw = Mathf.Min(pw, Mathf.FloorToInt(size.x * k)), sh = Mathf.Min(ph, Mathf.FloorToInt(size.y * k));
            string ks = k.ToString("0.00", CultureInfo.InvariantCulture);
            Texture = null;

            string oldBody = _bodyKey;
            _bodyKey = null;
            _bodyTex = null;
            if (_paint.HasBody)
            {
                int b = Mathf.CeilToInt(Mathf.Max(_paint.Radius, _paint.Stroke) * k) + 2;
                int t = 2 * b + 1;
                if (_paint.HasTab)
                {
                    float ke = size.y > 0 ? (float)ph / size.y : k;
                    float left = _paint.TabReach(1), right = _paint.TabReach(2);
                    _tabLeftPx = left > 0f ? Mathf.Max(1, Mathf.RoundToInt(left * ke)) : 0;
                    _tabRightPx = right > 0f ? Mathf.Max(1, Mathf.RoundToInt(right * ke)) : 0;
                    int all = pw + _tabLeftPx + _tabRightPx;
                    int tw = Mathf.Min(MaxTex, all), th = Mathf.Min(MaxTex, ph);
                    float f = Mathf.Min(1f, Mathf.Min((float)tw / all, (float)th / ph)), kk = ke * f;
                    float bx = _tabLeftPx * f;
                    _bodyKey = "T|" + _paint.BodyKey() + "|" + ke.ToString("0.0000", CultureInfo.InvariantCulture) + "|" + tw + "x" + th;
                    _bodyTex = KitTextures.Take(_bodyKey, tw, th, px => KitRaster.Body(px, true, tw, th, _paint, kk, bx, 0f, pw * f, ph * f));
                    _bodySliced = false;
                    _bodyB = 0;
                }
                else if (!_paint.HasGradient && sw >= t && sh >= t)
                {
                    _bodyKey = "b|" + _paint.BodyKey() + "|" + ks;
                    _bodyTex = KitTextures.Take(_bodyKey, t, t, px => KitRaster.Body(px, true, t, t, _paint, k));
                    _bodySliced = true;
                    _bodyB = b;
                }
                else
                {
                    int tw = Mathf.Min(MaxTex, pw), th = Mathf.Min(MaxTex, ph);
                    float kk = k * Mathf.Min(1f, Mathf.Min((float)tw / pw, (float)th / ph));
                    _bodyKey = "B|" + _paint.BodyKey() + "|" + ks + "|" + tw + "x" + th;
                    _bodyTex = KitTextures.Take(_bodyKey, tw, th, px => KitRaster.Body(px, true, tw, th, _paint, kk));
                    _bodySliced = false;
                    _bodyB = 0;
                }
            }
            KitTextures.Give(oldBody);

            string oldShadow = _shadowKey;
            _shadowKey = null;
            _shadowTex = null;
            if (_paint.HasShadow)
            {
                int e = _reachPx = Mathf.CeilToInt(_paint.ShadowReach * k) + 1;
                float ek = e;
                int b = Mathf.CeilToInt(2f * ek + _paint.Radius * k) + 2;
                int t = 2 * b + 1;
                if (sw + 2 * e >= t + 2 && sh + 2 * e >= t + 2)
                {
                    int inner = t - 2 * e;
                    _shadowKey = "s|" + _paint.ShadowKey() + "|" + ks;
                    _shadowTex = KitTextures.Take(_shadowKey, t, t, px => KitRaster.Shadow(px, true, t, t, _paint, k, ek, ek, inner, inner));
                    _shadowSliced = true;
                    _shadowB = b;
                }
                else
                {
                    int tw = pw + 2 * e, th = ph + 2 * e;
                    if (tw <= MaxTex && th <= MaxTex)
                    {
                        _shadowKey = "S|" + _paint.ShadowKey() + "|" + ks + "|" + tw + "x" + th;
                        _shadowTex = KitTextures.Take(_shadowKey, tw, th, px => KitRaster.Shadow(px, true, tw, th, _paint, k, ek, ek, pw, ph));
                    }
                    _shadowSliced = false;
                    _shadowB = 0;
                }
            }
            KitTextures.Give(oldShadow);
        }

        void Layout()
        {
            bool row = _flex == 1;
            Vector2i inner = InnerSize;
            float innerMain = row ? inner.x : inner.y, innerCross = row ? inner.y : inner.x;
            _kids.Clear();
            _main.Clear();
            _cross.Clear();
            _grow.Clear();
            List<XUiController> children = Controller?.Children;
            if (children == null) return;
            float total = 0f, growSum = 0f, maxCross = 0f;
            foreach (XUiController c in children)
            {
                XUiView v = c?.ViewComponent;
                if (v == null || !v.IsVisible) continue;
                Vector2 sz = Measure(v, c);
                float g = 0f;
                if (c.CustomAttributes.TryGetValue("grow", out object go) && go != null) g = Mathf.Max(0f, Num(go.ToString()));

                if (g > 0f && v is XUiV_MuiBox kb && kb._flex != 0 && kb._hasContent &&
                    c.CustomAttributes.TryGetValue("basis", out object bo) && bo != null && bo.ToString() == "content")
                {
                    if (row) sz.x = kb._contentW;
                    else sz.y = kb._contentH;
                }
                float m = row ? sz.x : sz.y, x = row ? sz.y : sz.x;
                _kids.Add(v);
                _main.Add(m);
                _cross.Add(x);
                _grow.Add(g);
                total += m;
                growSum += g;
                maxCross = Mathf.Max(maxCross, x);
            }
            int n = _kids.Count;
            int padX = size.x - inner.x, padY = size.y - inner.y;
            float gaps = n > 1 ? _gap * (n - 1) : 0f;
            _contentW = (row ? total + gaps : maxCross) + padX;
            _contentH = (row ? maxCross : total + gaps) + padY;
            _hasContent = true;
            if (n == 0) return;
            float free = innerMain - total - gaps;
            if (growSum > 0f && free > 0f && !(row ? _fitW : _fitH))
            {
                for (int i = 0; i < n; i++) _main[i] += free * _grow[i] / growSum;
                free = 0f;
            }
            float pos = 0f, between = 0f;
            if (free > 0f)
            {
                if (_justify == 1) pos = free / 2f;
                else if (_justify == 2) pos = free;
                else if (_justify == 3 && n > 1) between = free / (n - 1);
            }
            float crossSpan = (row ? _fitH : _fitW) ? maxCross : innerCross;
            for (int i = 0; i < n; i++)
            {
                XUiView v = _kids[i];
                float m = _main[i], cr = _align == 3 ? crossSpan : _cross[i];
                float at = _align == 1 ? (crossSpan - cr) / 2f : _align == 2 ? crossSpan - cr : 0f;
                int mi = Mathf.RoundToInt(pos), ai = Mathf.RoundToInt(at);
                var p = row ? new Vector2i(mi, -ai) : new Vector2i(ai, -mi);
                if (v.Position != p) v.Position = p;
                if (_grow[i] > 0f || _align == 3)
                {
                    int ms = Mathf.RoundToInt(m), cs = Mathf.RoundToInt(cr);
                    var s = row ? new Vector2i(ms, _align == 3 ? cs : v.Size.y) : new Vector2i(_align == 3 ? cs : v.Size.x, ms);
                    if (v.Size != s) v.Size = s;
                }
                pos += m + _gap + between;
            }
            if (_fitW || _fitH)
            {
                var s = new Vector2i(_fitW ? Mathf.RoundToInt(_contentW) : size.x, _fitH ? Mathf.RoundToInt(_contentH) : size.y);
                if (s != size) Size = s;
            }
        }

        static Vector2 Measure(XUiView v, XUiController c)
        {
            if (v is XUiV_Label lbl && c.CustomAttributes.TryGetValue("fit", out object f) && f != null && f.ToString() == "true")
            {
                Vector2 printed = lbl.PrintedSize;
                return new Vector2(Mathf.Ceil(printed.x) + 1f, v.Size.y);
            }
            return new Vector2(v.Size.x, v.Size.y);
        }
    }
}
