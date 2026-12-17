using System.Collections.Generic;
using UnityEngine;

namespace MothUI
{
    public static class Banners
    {
        const int QueueLimit = 8;

        internal struct Pending
        {
            public string Kicker, Title, Sub, Icon, Sound;
            public Color Color;
            public int Size;
            public float Seconds;
        }

        internal static readonly List<Pending> Queue = new List<Pending>();

        public static void Show(string kicker, string title, string sub, Color color, string icon = null, int size = 0,
                                float seconds = 0f, string sound = null)
        {
            if (string.IsNullOrEmpty(title)) return;
            if (Queue.Count >= QueueLimit) Queue.RemoveAt(0);
            Queue.Add(new Pending { Kicker = kicker, Title = title, Sub = sub, Color = color, Icon = icon, Size = size,
                                    Seconds = seconds, Sound = sound });
        }

        internal static bool SetIcon(XUiV_Sprite view, string icon)
        {
            if (view == null || string.IsNullOrEmpty(icon)) return false;
            bool item = icon.StartsWith("item:");
            view.UIAtlas = item ? "ItemIconAtlas" : "UIAtlas";
            view.SpriteName = item ? icon.Substring(5) : icon;
            return item;
        }
    }

    public class XUiC_Banner : XUiController
    {
        const int Embers = 26, RingSize = 322, Rise = 18, SweepWidth = 1000, SweepHeight = 4, EmberRise = 215;
        const float Pop = 0.275f, PopEnd = 0.5f, FadeOut = 0.45f;

        XUiV_Sprite _burst1, _burst2, _glow, _disc, _ring, _icon, _sweep;
        XUiV_Label _kicker, _title, _sub;
        XUiView _body;
        readonly XUiV_Sprite[] _embers = new XUiV_Sprite[Embers];
        readonly Vector2[] _emberAt = new Vector2[Embers];
        readonly float[] _emberDelay = new float[Embers];
        Vector2i _kickerAt, _titleAt, _subAt;
        int _emberCount;
        bool _showing, _itemIcon;
        float _t, _length;
        Color _color;

        public override void Init()
        {
            base.Init();
            _burst1 = Sprite("burst1");
            _burst2 = Sprite("burst2");
            _glow = Sprite("glow");
            _disc = Sprite("disc");
            _ring = Sprite("ring");
            _icon = Sprite("icon");
            _sweep = Sprite("sweep");
            _kicker = GetChildById("kicker")?.ViewComponent as XUiV_Label;
            _title = GetChildById("title")?.ViewComponent as XUiV_Label;
            _sub = GetChildById("sub")?.ViewComponent as XUiV_Label;
            _body = GetChildById("body")?.ViewComponent;
            for (int i = 0; i < Embers; i++) _embers[i] = Sprite("e" + i);
            if (_kicker != null) _kickerAt = _kicker.Position;
            if (_title != null) _titleAt = _title.Position;
            if (_sub != null) _subAt = _sub.Position;
            ViewComponent.IsVisible = false;
        }

        XUiV_Sprite Sprite(string id) => GetChildById(id)?.ViewComponent as XUiV_Sprite;

        public override void Update(float _dt)
        {
            base.Update(_dt);
            EntityPlayerLocal player = xui?.playerUI?.entityPlayer;
            if (player == null) return;
            bool away = player.IsDead() || HudLayout.MenuOpen || HudLayout.Paused || !xui.playerUI.windowManager.IsHUDEnabled();
            if (player.IsDead()) Banners.Queue.Clear();
            if (!_showing)
            {
                if (away || Banners.Queue.Count == 0) return;
                Begin(Banners.Queue[0]);
                Banners.Queue.RemoveAt(0);
            }
            else if (away)
            {
                End();
                return;
            }
            _t += _dt;
            if (_t >= _length) End();
            else Animate();
        }

        void Begin(Banners.Pending b)
        {
            _showing = true;
            _t = 0f;
            _color = b.Color;
            _length = b.Seconds > 0f ? b.Seconds : b.Size == 1 ? 5.2f : 3.6f;
            if (_kicker != null) _kicker.Text = b.Kicker ?? "";
            if (_title != null) _title.Text = b.Title;
            if (_sub != null) _sub.Text = b.Sub ?? "";
            _itemIcon = Banners.SetIcon(_icon, b.Icon);
            if (_icon != null) _icon.IsVisible = !string.IsNullOrEmpty(b.Icon);

            _emberCount = b.Size == 1 ? Embers : 14;
            float spread = b.Size == 1 ? 1110f : 750f;
            for (int i = 0; i < Embers; i++)
            {
                _emberAt[i] = new Vector2((Random.value - 0.5f) * spread, -147f - Random.value * 214f);
                _emberDelay[i] = Random.value * 0.9f;
            }
            Sounds.Play(b.Sound);
            ViewComponent.IsVisible = true;
            Animate();
        }

        void End()
        {
            _showing = false;
            ViewComponent.IsVisible = false;
        }

        static float EaseOut(float x)
        {
            x = Mathf.Clamp01(x);
            return 1f - (1f - x) * (1f - x);
        }

        void Animate()
        {
            bool still = Config.ReduceMotion;
            float a = Mathf.Clamp01(_t / Pop) * Mathf.Clamp01((_length - _t) / FadeOut);
            float s = still ? 1f : _t < Pop ? Mathf.Lerp(0.82f, 1.04f, EaseOut(_t / Pop))
                                           : Mathf.Lerp(1.04f, 1f, Mathf.Clamp01((_t - Pop) / (PopEnd - Pop)));
            if (_body?.UiTransform != null) _body.UiTransform.localScale = new Vector3(s, s, 1f);

            Burst(_burst1, _t, 1f, 0.9f, still);
            Burst(_burst2, _t - 0.25f, 1.4f, 0.7f, still);
            Tint(_glow, _color, 0.45f * a);
            Tint(_disc, new Color(11 / 255f, 12 / 255f, 14 / 255f), 0.85f * a);
            Tint(_ring, _color, a);
            Tint(_icon, _itemIcon ? Color.white : _color, a);

            float r1 = still ? 1f : EaseOut((_t - 0.25f) / 0.35f), r2 = still ? 1f : EaseOut((_t - 0.45f) / 0.35f);
            Words(_kicker, _kickerAt, _color, a * r1, r1);
            Words(_title, _titleAt, new Color(241 / 255f, 243 / 255f, 245 / 255f), a * r1, r1);
            Words(_sub, _subAt, new Color(201 / 255f, 205 / 255f, 209 / 255f), a * r2, r2);

            if (_sweep != null)
            {
                int w = Mathf.RoundToInt(SweepWidth * (still ? 1f : EaseOut((_t - 0.15f) / 0.7f)));
                var size = new Vector2i(Mathf.Max(1, w), SweepHeight);
                if (_sweep.Size != size) _sweep.Size = size;
                Tint(_sweep, _color, w > 0 ? a : 0f);
            }

            for (int i = 0; i < Embers; i++)
            {
                XUiV_Sprite e = _embers[i];
                if (e == null) continue;
                float te = (_t - _emberDelay[i]) / 2.4f;
                if (still || i >= _emberCount || te < 0f || te > 1f)
                {
                    Tint(e, _color, 0f);
                    continue;
                }
                float ea = te < 0.2f ? te / 0.2f : 1f - (te - 0.2f) / 0.8f;
                var at = new Vector2i(Mathf.RoundToInt(_emberAt[i].x), Mathf.RoundToInt(_emberAt[i].y + EmberRise * EaseOut(te)));
                if (e.Position != at) e.Position = at;
                Tint(e, _color, ea * Mathf.Clamp01((_length - _t) / FadeOut));
            }
        }

        void Burst(XUiV_Sprite ring, float t, float seconds, float alpha, bool still)
        {
            if (ring == null) return;
            if (still || t < 0f || t > seconds)
            {
                Tint(ring, _color, 0f);
                return;
            }
            float k = EaseOut(t / seconds);
            int d = Mathf.RoundToInt(RingSize * (0.4f + 2.2f * k));
            var size = new Vector2i(d, d);
            if (ring.Size != size) ring.Size = size;
            Tint(ring, _color, alpha * (1f - k));
        }

        static void Tint(XUiV_Sprite sprite, Color c, float alpha)
        {
            if (sprite == null) return;
            var want = new Color(c.r, c.g, c.b, Mathf.Clamp01(alpha));
            if (sprite.Color != want) sprite.Color = want;
        }

        static void Words(XUiV_Label label, Vector2i at, Color c, float alpha, float risen)
        {
            if (label == null) return;
            var pos = new Vector2i(at.x, at.y - Mathf.RoundToInt(Rise * (1f - risen)));
            if (label.Position != pos) label.Position = pos;
            var want = new Color(c.r, c.g, c.b, Mathf.Clamp01(alpha));
            if (label.Color != want) label.Color = want;
        }
    }
}
