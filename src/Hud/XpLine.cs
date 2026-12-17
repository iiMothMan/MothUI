using HarmonyLib;
using UnityEngine;

namespace MothUI
{
    public class XUiC_XpLine : XUiController
    {
        const float FillSpeed = 1.6f, Settle = 1.4f;

        XUiV_Sprite _track, _fill, _glow, _spark, _core;
        XUiV_Label _level;
        XUiView _root;
        float _shown = -1f, _pulse;
        int _into = -1, _lvl = -1;

        public override void Init()
        {
            base.Init();
            _root = GetChildById("mui_xlroot")?.ViewComponent;
            _track = S("mui_xltrack");
            _fill = S("mui_xlfill");
            _glow = S("mui_xlglow");
            _spark = S("mui_xlspark");
            _core = S("mui_xlcore");
            _level = GetChildById("mui_xllevel")?.ViewComponent as XUiV_Label;
        }

        XUiV_Sprite S(string id) => GetChildById(id)?.ViewComponent as XUiV_Sprite;

        public override void Update(float _dt)
        {
            base.Update(_dt);
            EntityPlayerLocal player = xui?.playerUI?.entityPlayer;
            Progression p = player?.Progression;
            bool show = p != null && !player.IsDead() && !xui.playerUI.windowManager.IsFullHUDDisabled() && HudLayout.Get("xp").Style == 1;
            if (_root != null && _root.IsVisible != show) _root.IsVisible = show;
            if (!show || _fill == null) return;

            int need = p.GetExpForNextLevel();
            int into = Mathf.Max(0, need - p.ExpToNextLevel);
            bool max = p.Level >= Progression.MaxLevel;
            float target = max || need <= 0 ? 1f : Mathf.Clamp01(into / (float)need);
            if (_shown < 0f) _shown = target;
            if (!Config.ReduceMotion && ((into > _into && _into >= 0 && p.Level == _lvl) || (_lvl >= 0 && p.Level > _lvl))) _pulse = 1f;
            if (p.Level > _lvl && _lvl >= 0) _shown = 0f;
            _into = into;
            _lvl = p.Level;
            _shown = Mathf.MoveTowards(_shown, target, Mathf.Max(0.003f, Mathf.Abs(target - _shown)) * FillSpeed * _dt);
            _pulse = Mathf.MoveTowards(_pulse, 0f, _dt / Settle);

            float scale = ViewComponent.UiTransform != null ? Mathf.Max(0.1f, ViewComponent.UiTransform.localScale.x) : 1f;
            int width = Mathf.CeilToInt(xui.GetXUiScreenSize().x / scale);
            int filled = Mathf.Max(0, Mathf.RoundToInt(width * _shown));
            Color c = Theme.Want("mui_xp");
            float flare = Mathf.SmoothStep(0f, 1f, _pulse);

            Set(_track, 0, width, new Color(1f, 1f, 1f, 0.10f));
            Set(_fill, 0, Mathf.Max(1, filled), new Color(c.r, c.g, c.b, 1f));
            Set(_glow, 0, Mathf.Max(1, filled), new Color(c.r, c.g, c.b, 0.28f + 0.5f * flare));
            if (_spark != null)
            {
                _spark.Position = new Vector2i(filled, _spark.Position.y);
                _spark.Color = new Color(Mathf.Lerp(c.r, 1f, 0.5f), Mathf.Lerp(c.g, 1f, 0.5f), Mathf.Lerp(c.b, 1f, 0.5f), 0.45f + 0.55f * flare);
                int sz = Mathf.RoundToInt(22f + 18f * flare);
                var size = new Vector2i(sz, sz);
                if (_spark.Size != size) _spark.Size = size;
            }
            if (_core != null)
            {
                _core.Position = new Vector2i(filled, _core.Position.y);
                _core.Color = new Color(1f, 1f, 1f, 0.75f + 0.25f * flare);
            }
            if (_level != null)
            {
                string text = max ? Localization.Get("mothuiMaxLevel") : string.Format(Localization.Get("mothuiLevel"), p.Level);
                if (_level.Text != text) _level.Text = text;
            }
        }

        static void Set(XUiV_Sprite s, int x, int width, Color color)
        {
            if (s == null) return;
            var size = new Vector2i(width, s.Size.y);
            if (s.Size != size) s.Size = size;
            if (s.Position.x != x) s.Position = new Vector2i(x, s.Position.y);
            if (s.Color != color) s.Color = color;
        }
    }

    [HarmonyPatch(typeof(XUiC_CollectedItemList), nameof(XUiC_CollectedItemList.AddIconNotification))]
    public static class HideXpPopup
    {
        public static bool Prefix(string iconNotifier) => Config.XpPopup || iconNotifier != "ui_game_symbol_xp";
    }
}
