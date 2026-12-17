using System;
using System.Globalization;
using System.Threading.Tasks;

namespace MothUI.Kit
{
    public struct Rgba
    {
        public float R, G, B, A;
        public Rgba(float r, float g, float b, float a) { R = r; G = g; B = b; A = a; }
        public static readonly Rgba Clear = new Rgba(0f, 0f, 0f, 0f);
        public override string ToString() =>
            ((int)(R * 255f + 0.5f)).ToString("X2") + ((int)(G * 255f + 0.5f)).ToString("X2") + ((int)(B * 255f + 0.5f)).ToString("X2") +
            ((int)(A * 255f + 0.5f)).ToString("X2");
    }

    public sealed class BoxPaint
    {
        public float Radius, Stroke;
        public Rgba Fill, FillTo, StrokeColor = Rgba.Clear, ShadowColor = Rgba.Clear;
        public float GradientDeg = float.NaN;
        public float ShadowX, ShadowY, Blur, Spread;
        public bool TopLight;

        public struct Tab
        {
            public int Side;
            public float At, Length, Depth;
        }
        public Tab[] Tabs = new Tab[0];
        public const float TabRadius = 10f, TabFillet = 10f;

        public bool HasGradient => !float.IsNaN(GradientDeg);
        public bool HasTab => Tabs.Length > 0;

        public float TabReach(int side)
        {
            float reach = 0f;
            foreach (Tab t in Tabs)
                if (t.Side == side) reach = Math.Max(reach, t.Depth);
            return reach;
        }
        public bool HasBody => Fill.A > 0f || (HasGradient && FillTo.A > 0f) || (Stroke > 0f && StrokeColor.A > 0f);
        public bool HasShadow => ShadowColor.A > 0f && (Blur > 0f || Spread > 0f || ShadowX != 0f || ShadowY != 0f);

        public float ShadowReach => Spread + 1.5f * Blur + Math.Max(Math.Abs(ShadowX), Math.Abs(ShadowY));

        public string BodyKey()
        {
            string key = F(Radius) + "|" + F(Stroke) + "|" + Fill + "|" + FillTo + "|" + StrokeColor + "|" + F(GradientDeg) + (TopLight ? "|t" : "");
            foreach (Tab t in Tabs) key += "|tab" + t.Side + "," + F(t.At) + "," + F(t.Length) + "," + F(t.Depth);
            return key;
        }
        public string ShadowKey() => F(Radius) + "|" + F(ShadowX) + "|" + F(ShadowY) + "|" + F(Blur) + "|" + F(Spread) + "|" + ShadowColor;

        static string F(float v) => float.IsNaN(v) ? "-" : v.ToString("0.###", CultureInfo.InvariantCulture);
    }

    public static class KitRaster
    {
        const int ParallelPixels = 1 << 16;

        static void Bands(int w, int h, Action<int, int> rows)
        {
            int n = (long)w * h >= ParallelPixels ? Math.Min(Environment.ProcessorCount, h / 8) : 1;
            if (n <= 1)
            {
                rows(0, h);
                return;
            }
            Parallel.For(0, n, b => rows(b * h / n, (b + 1) * h / n));
        }

        public static float RoundRect(float x, float y, float cx, float cy, float hw, float hh, float r)
        {
            r = Math.Max(0f, Math.Min(r, Math.Min(hw, hh)));
            float qx = Math.Abs(x - cx) - hw + r, qy = Math.Abs(y - cy) - hh + r;
            float ox = Math.Max(qx, 0f), oy = Math.Max(qy, 0f);
            return (float)Math.Sqrt(ox * ox + oy * oy) + Math.Min(Math.Max(qx, qy), 0f) - r;
        }

        public static void Body(uint[] px, bool bottomUp, int w, int h, BoxPaint p, float k) => Body(px, bottomUp, w, h, p, k, 0f, 0f, w, h);

        public static void Body(uint[] px, bool bottomUp, int w, int h, BoxPaint p, float k, float bx, float by, float bw, float bh) =>
            Bands(w, h, (j0, j1) => BodyRows(px, bottomUp, w, h, p, k, bx, by, bw, bh, j0, j1));

        static void BodyRows(uint[] px, bool bottomUp, int w, int h, BoxPaint p, float k, float bx, float by, float bw, float bh, int j0, int j1)
        {
            float r = p.Radius * k, s = p.Stroke * k, cx = bx + bw / 2f, cy = by + bh / 2f;
            bool grad = p.HasGradient;
            float dx = 0f, dy = 0f, len = 1f;
            if (grad)
            {
                double a = p.GradientDeg * Math.PI / 180.0;
                dx = (float)Math.Sin(a);
                dy = (float)-Math.Cos(a);
                len = Math.Max(1f, Math.Abs(bw * dx) + Math.Abs(bh * dy));
            }
            Rgba edge = s > 0f && p.StrokeColor.A > 0f ? p.StrokeColor : p.Fill;

            float ms = s + k + 2f, mc = Math.Max(r, s + k) + 2f;

            Rgba clear = new Rgba(edge.R, edge.G, edge.B, 0f);
            uint clearPx = Pack(clear), fillPx = Pack(p.Fill.A > 0f ? p.Fill : clear);
            float tr = BoxPaint.TabRadius * k, f = BoxPaint.TabFillet * k;
            for (int j = j0; j < j1; j++)
            {
                int at = (bottomUp ? h - 1 - j : j) * w;
                float y = j + 0.5f, lo = float.MaxValue, hi = float.MinValue;
                foreach (BoxPaint.Tab t in p.Tabs)
                {
                    float top = by + t.At * k, bottom = top + t.Length * k;
                    if (y < top - f - 2f || y > bottom + f + 2f) continue;
                    float side = t.Side == 1 ? bx : bx + bw, o = t.Side == 1 ? -1f : 1f;
                    float inX = side - o * (tr + f), outX = side + o * t.Depth * k;
                    lo = Math.Min(lo, Math.Min(Math.Min(inX, outX), side - f) - 2f);
                    hi = Math.Max(hi, Math.Max(Math.Max(inX, outX), side + f) + 2f);
                }
                bool rowOut = y < by - 2f || y > by + bh + 2f;
                for (int i = 0; i < w; i++)
                {
                    float x = i + 0.5f;
                    if ((rowOut || x < bx - 2f || x > bx + bw + 2f) && (x < lo || x > hi))
                    {
                        px[at + i] = clearPx;
                        continue;
                    }

                    bool deep = x > bx + ms && x < bx + bw - ms && y > by + ms && y < by + bh - ms &&
                                !((x < bx + mc || x > bx + bw - mc) && (y < by + mc || y > by + bh - mc));
                    if (deep && !grad)
                    {
                        px[at + i] = fillPx;
                        continue;
                    }
                    Rgba fill = p.Fill;
                    if (grad)
                    {
                        float t = Clamp01(0.5f + ((x - cx) * dx + (y - cy) * dy) / len);
                        fill = Lerp(p.Fill, p.FillTo, t);
                    }
                    if (deep)
                    {
                        px[at + i] = Pack(fill.A > 0f ? fill : new Rgba(edge.R, edge.G, edge.B, 0f));
                        continue;
                    }
                    float d = Shape(x, y, bx, by, bw, bh, r, p, k);
                    float outer = Clamp01(0.5f - d);
                    Rgba c = new Rgba(fill.R, fill.G, fill.B, fill.A * outer);
                    if (s > 0f && p.StrokeColor.A > 0f)
                    {
                        float inner = Clamp01(0.5f - (d + s));
                        float cover = outer - inner;
                        if (cover > 0f) c = Over(new Rgba(p.StrokeColor.R, p.StrokeColor.G, p.StrokeColor.B, p.StrokeColor.A * cover), c);

                        if (p.TopLight && inner > 0f)
                        {
                            float band = Clamp01(Math.Min(y - by + 0.5f, s + k) - Math.Max(y - by - 0.5f, s));
                            if (band > 0f)
                                c = Over(new Rgba(p.StrokeColor.R, p.StrokeColor.G, p.StrokeColor.B, p.StrokeColor.A * 0.8f * inner * band), c);
                        }
                    }
                    if (c.A <= 0f) c = new Rgba(edge.R, edge.G, edge.B, 0f);
                    px[at + i] = Pack(c);
                }
            }
        }

        static float Shape(float x, float y, float bx, float by, float bw, float bh, float r, BoxPaint p, float k)
        {
            float d = RoundRect(x, y, bx + bw / 2f, by + bh / 2f, bw / 2f, bh / 2f, r);
            float tr = BoxPaint.TabRadius * k, f = BoxPaint.TabFillet * k;
            foreach (BoxPaint.Tab t in p.Tabs)
            {
                float top = by + t.At * k, bottom = top + t.Length * k;
                if (y < top - f - 2f || y > bottom + f + 2f) continue;
                float side = t.Side == 1 ? bx : bx + bw, o = t.Side == 1 ? -1f : 1f;
                float inX = side - o * (tr + f), outX = side + o * t.Depth * k;
                d = Math.Min(d, RoundRect(x, y, (inX + outX) / 2f, (top + bottom) / 2f, Math.Abs(outX - inX) / 2f, (bottom - top) / 2f, tr));
                d = Math.Min(d, Fillet(x, y, side, top, -1f, o, f));
                d = Math.Min(d, Fillet(x, y, side, bottom, 1f, o, f));
            }
            return d;
        }

        static float Fillet(float x, float y, float sx, float sy, float along, float o, float f)
        {
            float square = RoundRect(x, y, sx, sy, f, f, 0f);
            float ox = x - (sx + o * f), oy = y - (sy + along * f);
            return Math.Max(square, f - (float)Math.Sqrt(ox * ox + oy * oy));
        }

        public static void Shadow(uint[] px, bool bottomUp, int w, int h, BoxPaint p, float k, float bx, float by, float bw, float bh) =>
            Bands(w, h, (j0, j1) => ShadowRows(px, bottomUp, w, h, p, k, bx, by, bw, bh, j0, j1));

        static void ShadowRows(uint[] px, bool bottomUp, int w, int h, BoxPaint p, float k, float bx, float by, float bw, float bh, int j0, int j1)
        {
            float r = p.Radius * k, spread = p.Spread * k, sigma = p.Blur * k / 2f;
            float cx = bx + bw / 2f, cy = by + bh / 2f;
            float sx = cx + p.ShadowX * k, sy = cy + p.ShadowY * k;
            float shw = Math.Max(0f, bw / 2f + spread), shh = Math.Max(0f, bh / 2f + spread);
            float sr = r > 0f ? Math.Max(0f, r + spread) : 0f;
            float inv = sigma > 0.01f ? 1f / (sigma * 1.41421356f) : 0f;
            Rgba sc = p.ShadowColor;
            for (int j = j0; j < j1; j++)
            {
                int at = (bottomUp ? h - 1 - j : j) * w;
                for (int i = 0; i < w; i++)
                {
                    float x = i + 0.5f, y = j + 0.5f;
                    float d = RoundRect(x, y, sx, sy, shw, shh, sr);
                    float a = inv > 0f ? 0.5f * Erfc(d * inv) : Clamp01(0.5f - d);
                    float cut = Clamp01(0.5f - RoundRect(x, y, cx, cy, bw / 2f, bh / 2f, r));
                    px[at + i] = Pack(new Rgba(sc.R, sc.G, sc.B, sc.A * a * (1f - cut)));
                }
            }
        }

        static float Erfc(float x)
        {
            float z = Math.Abs(x);
            double t = 1.0 / (1.0 + 0.3275911 * z);
            double y = t * (0.254829592 + t * (-0.284496736 + t * (1.421413741 + t * (-1.453152027 + t * 1.061405429)))) * Math.Exp(-z * z);
            return (float)(x >= 0f ? y : 2.0 - y);
        }

        static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;

        static Rgba Lerp(Rgba a, Rgba b, float t) =>
            new Rgba(a.R + (b.R - a.R) * t, a.G + (b.G - a.G) * t, a.B + (b.B - a.B) * t, a.A + (b.A - a.A) * t);

        static Rgba Over(Rgba s, Rgba d)
        {
            float a = s.A + d.A * (1f - s.A);
            if (a <= 0.00001f) return new Rgba(s.R, s.G, s.B, 0f);
            float f = d.A * (1f - s.A);
            return new Rgba((s.R * s.A + d.R * f) / a, (s.G * s.A + d.G * f) / a, (s.B * s.A + d.B * f) / a, a);
        }

        static uint Pack(Rgba c) => B(c.R) | (uint)B(c.G) << 8 | (uint)B(c.B) << 16 | (uint)B(c.A) << 24;

        static byte B(float v) => (byte)(v <= 0f ? 0 : v >= 1f ? 255 : (int)(v * 255f + 0.5f));
    }
}
