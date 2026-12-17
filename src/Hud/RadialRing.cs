using System;
using HarmonyLib;
using UnityEngine;

namespace MothUI
{
    public class XUiC_RadialRing : XUiController
    {
        const int Px = 512;
        const float Band = 44f, Gap = 10f, Halo = 22f, Arc = 4.5f;
        static float[] _rad, _ang;

        XUiV_Texture _ring;
        XUiV_Label _label;
        Texture2D _tex;
        readonly Color32[] _pixels = new Color32[Px * Px];
        int _n = -1, _sel = -2;
        Color _accent = Color.clear;

        public static float Radius(int n) => n <= 1 ? 0f : 130f + n * 8f;

        public override void Init()
        {
            base.Init();
            _ring = GetChildById("mui_ring")?.ViewComponent as XUiV_Texture;
            _label = GetChildById("selection")?.ViewComponent as XUiV_Label;
            if (_rad == null)
            {
                _rad = new float[Px * Px];
                _ang = new float[Px * Px];
                float c = Px / 2f;
                for (int j = 0; j < Px; j++)
                    for (int i = 0; i < Px; i++)
                    {
                        float x = i + 0.5f - c, y = j + 0.5f - c;
                        _rad[j * Px + i] = Mathf.Sqrt(x * x + y * y) / c;
                        float a = Mathf.Atan2(x, y);
                        _ang[j * Px + i] = a < 0f ? a + 2f * Mathf.PI : a;
                    }
            }
        }

        public override void Cleanup()
        {
            base.Cleanup();
            if (_tex != null) UnityEngine.Object.Destroy(_tex);
            _tex = null;
        }

        public override void Update(float _dt)
        {
            base.Update(_dt);
            if (!(WindowGroup?.Controller is XUiC_Radial radial) || _ring == null) return;
            int n = radial.currentEnabledEntriesCount();
            int sel = radial.selectedIndex >= 0 && radial.selectedIndex < n ? radial.selectedIndex : -1;
            Color accent = Config.Accent;
            try
            {
                if (n != _n || accent != _accent)
                {
                    _n = n;
                    _accent = accent;
                    Layers(n, accent);
                    _sel = -2;
                }
                if (sel != _sel)
                {
                    _sel = sel;
                    for (int p = 0; p < _pixels.Length; p++) _pixels[p] = _seg[p] == sel && sel >= 0 ? _lit[p] : _base[p];
                    _tex.SetPixels32(_pixels);
                    _tex.Apply(false);
                }
            }
            catch (Exception e)
            {
                Log.Warning("[MothUI] radial ring: " + e.Message);
            }
        }

        readonly Color32[] _base = new Color32[Px * Px], _lit = new Color32[Px * Px];
        readonly int[] _seg = new int[Px * Px];

        void Layers(int n, Color accent)
        {
            float r = Radius(n);
            float ro = n <= 1 ? 0f : r + Band, ri = n <= 1 ? 0f : r - Band;
            float rc = n <= 1 ? 92f : ri - Gap;
            float outer = Mathf.Max(ro, rc) + Halo;
            float k = Px / (2f * outer);
            if (_tex == null)
            {
                _tex = new Texture2D(Px, Px, TextureFormat.RGBA32, false) { name = "MothUI.RadialRing", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
                _ring.Texture = _tex;
            }
            int size = Mathf.RoundToInt(2f * outer);
            _ring.Size = new Vector2i(size, size);
            if (_label != null) _label.Size = new Vector2i(Mathf.Max(80, Mathf.RoundToInt(2f * rc - 28f)), 56);

            var ringCol = new Color(0.07f, 0.075f, 0.085f, 0.90f);
            var hoverCol = new Color(0.20f, 0.21f, 0.23f, 0.93f);
            var discCol = new Color(0.16f, 0.17f, 0.19f, 0.94f);
            var arcCol = new Color(accent.r, accent.g, accent.b, 1f);
            float seg = n > 0 ? 2f * Mathf.PI / n : 2f * Mathf.PI;
            float edge = n <= 1 ? rc : ro;
            for (int p = 0; p < _pixels.Length; p++)
            {
                float ru = _rad[p] * outer;
                Color under = Color.clear;
                if (ru > edge)
                {
                    float h = Mathf.Clamp01(1f - (ru - edge) / Halo);
                    under = new Color(0f, 0f, 0f, 0.38f * h * h);
                }
                Color plain = under, lit = under;
                _seg[p] = -1;
                if (n > 1)
                {
                    float cov = Mathf.Clamp01(Mathf.Min(ro - ru, ru - ri) * k + 0.5f);
                    if (cov > 0f)
                    {
                        float a = _ang[p] + seg / 2f;
                        if (a >= 2f * Mathf.PI) a -= 2f * Mathf.PI;
                        int s = Mathf.Min(n - 1, (int)(a / seg));
                        float f = a / seg - s;
                        _seg[p] = s;
                        float line = Mathf.Clamp01(1.1f - Mathf.Min(f, 1f - f) * seg * ru * k) * 0.10f;
                        Color c0 = Color.Lerp(ringCol, new Color(1f, 1f, 1f, ringCol.a), line);
                        Color c1 = Color.Lerp(hoverCol, new Color(1f, 1f, 1f, hoverCol.a), line);
                        c1 = Color.Lerp(c1, arcCol, Mathf.Clamp01((ru - (ro - Arc)) * k + 0.5f));
                        plain = Blend(under, new Color(c0.r, c0.g, c0.b, c0.a * cov));
                        lit = Blend(under, new Color(c1.r, c1.g, c1.b, c1.a * cov));
                    }
                }
                float disc = Mathf.Clamp01((rc - ru) * k + 0.5f);
                if (disc > 0f)
                {
                    var d = new Color(discCol.r, discCol.g, discCol.b, discCol.a * disc);
                    plain = Blend(plain, d);
                    lit = Blend(lit, d);
                }
                _base[p] = plain;
                _lit[p] = lit;
            }
        }

        static Color Blend(Color b, Color c)
        {
            float a = c.a + b.a * (1f - c.a);
            if (a <= 0.0001f) return Color.clear;
            return new Color((c.r * c.a + b.r * b.a * (1f - c.a)) / a, (c.g * c.a + b.g * b.a * (1f - c.a)) / a, (c.b * c.a + b.b * b.a * (1f - c.a)) / a, a);
        }
    }

    [HarmonyPatch(typeof(XUiC_Radial), nameof(XUiC_Radial.updateRadialButtonPositions))]
    public static class RadialRingPlaces
    {
        public static void Postfix(XUiC_Radial __instance)
        {
            int n = __instance.currentEnabledEntriesCount();
            float r = XUiC_RadialRing.Radius(n);
            for (int i = 0; i < __instance.menuItem.Length; i++)
            {
                Transform t = __instance.menuItem[i]?.ViewComponent?.UiTransform;
                if (t == null) continue;
                float a = 2f * Mathf.PI * i / Mathf.Max(1, n);
                t.localPosition = new Vector3(r * Mathf.Sin(a), r * Mathf.Cos(a), 0f);
            }
        }
    }
}

namespace MothUI
{
    using System.Collections.Generic;

    [HarmonyLib.HarmonyPatch(typeof(XUiC_Radial), nameof(XUiC_Radial.CreateRadialEntry),
        new[] { typeof(int), typeof(string), typeof(UnityEngine.Color), typeof(string), typeof(string), typeof(string), typeof(bool) })]
    public static class RadialIcons
    {
        const string Game = "ui_game_symbol_";
        static readonly Dictionary<string, string> _ours = new Dictionary<string, string>();

        public static void Prefix(XUiC_Radial __instance, ref string _icon, string _atlas)
        {
            if (_atlas != "UIAtlas" || string.IsNullOrEmpty(_icon) || !_icon.StartsWith(Game, System.StringComparison.Ordinal)) return;
            if (!_ours.TryGetValue(_icon, out string mine))
            {
                string name = "mui_r_" + _icon.Substring(Game.Length);
                INGUIAtlas atlas = __instance.xui?.GetAtlasByName("UIAtlas", name);
                mine = atlas != null && atlas.GetSprite(name) != null ? name : null;
                _ours[_icon] = mine;
            }
            if (mine != null) _icon = mine;
        }
    }
}
