using System;

namespace MothUI
{
    internal static class CrosshairPixels
    {
        public static int Size(float radius, float halfThick, float outline) =>
            2 * (int)Math.Ceiling(radius + halfThick + outline + 1.5f);

        public static byte[] Ring(int size, float radius, float halfThick, float outline, float outlineAlpha)
        {
            var px = new byte[size * size * 4];

            if (outline <= 0f) for (int i = 0; i < px.Length; i += 4) px[i] = px[i + 1] = px[i + 2] = 255;
            float c = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                float dy = y + 0.5f - c;
                for (int x = 0; x < size; x++)
                {
                    float dx = x + 0.5f - c;
                    float d = Math.Abs((float)Math.Sqrt(dx * dx + dy * dy) - radius);
                    float fill = Clamp01(halfThick + 0.5f - d);
                    float edge = outline > 0f ? Clamp01(halfThick + outline + 0.5f - d) * outlineAlpha : 0f;

                    float a = fill + edge * (1f - fill);
                    if (a <= 0f) continue;
                    byte w = (byte)Math.Round(255f * fill / a);
                    int i = (y * size + x) * 4;
                    px[i] = px[i + 1] = px[i + 2] = w;
                    px[i + 3] = (byte)Math.Round(255f * a);
                }
            }
            return px;
        }

        static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
    }
}
