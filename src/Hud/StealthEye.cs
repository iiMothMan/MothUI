using HarmonyLib;
using UnityEngine;

namespace MothUI
{
    public class XUiC_StealthEye : XUiController
    {
        const float Visible = 0.30f, Bright = 0.75f, NoticedFor = 3f, LoudNoise = 60f;
        static readonly Color Grey = new Color32(205, 209, 213, 230), Amber = new Color32(242, 179, 61, 255), Red = new Color32(229, 72, 77, 255);

        XUiView _root;
        XUiV_Sprite _eye, _arc;
        XUiV_Label _word;
        float _v = -1f, _noise, _noticedUntil;
        int _frame = -1;
        string _state;

        public override void Init()
        {
            base.Init();
            _root = GetChildById("mui_seroot")?.ViewComponent;
            _eye = GetChildById("mui_seeye")?.ViewComponent as XUiV_Sprite;
            _arc = GetChildById("mui_searc")?.ViewComponent as XUiV_Sprite;
            _word = GetChildById("mui_seword")?.ViewComponent as XUiV_Label;
        }

        public override void Update(float _dt)
        {
            base.Update(_dt);
            if (_root == null) return;
            EntityPlayerLocal player = xui.playerUI?.entityPlayer;
            if (player == null || player.IsDead() || !xui.playerUI.windowManager.IsHUDEnabled())
            {
                if (_root.IsVisible) _root.IsVisible = false;
                return;
            }
            float now = Time.unscaledTime;
            PlayerStealth stealth = player.Stealth;
            if (stealth.alertEnemy) _noticedUntil = now + NoticedFor;
            bool noticed = now < _noticedUntil;
            bool show = HudLayout.Editing || player.IsCrouching || noticed;
            if (_root.IsVisible != show) _root.IsVisible = show;
            if (!show) return;

            float v = stealth.ValuePercentUI;
            _v = _v < 0f ? v : Mathf.MoveTowards(_v, v, Mathf.Max(0.02f, Mathf.Abs(v - _v)) * 4f * _dt);
            _noise = Mathf.MoveTowards(_noise, Mathf.Clamp01(stealth.noiseVolume / LoudNoise), 3f * _dt);

            int frame = noticed ? 5 : _v < Visible ? (_v < Visible * 0.5f ? 0 : 1) : 2 + Mathf.Min(3, (int)((_v - Visible) / (1f - Visible) * 4f));
            if (_eye != null)
            {
                if (frame != _frame)
                {
                    _frame = frame;
                    _eye.SpriteName = "mui_seye" + frame;
                }
                Color c = noticed ? Red : _v < Visible ? Grey : Color.Lerp(Grey, Amber, Mathf.InverseLerp(Visible, Bright, _v));
                if (noticed && !Config.ReduceMotion) c.a = 0.7f + 0.3f * Mathf.Sin(now * 9f);
                if (_eye.Color != c) _eye.Color = c;
            }
            if (_arc != null)
            {
                if (Mathf.Abs(_arc.Fill - _noise) > 0.003f) _arc.Fill = _noise;
                Color a = noticed ? Red : Color.Lerp(Grey, Amber, _noise);
                if (_arc.Color != a) _arc.Color = a;
            }
            string state = noticed ? "mothuiStealthNoticed" : _v < Visible ? "mothuiStealthHidden" : "mothuiStealthVisible";
            if (_word != null && state != _state)
            {
                _state = state;
                _word.Text = Localization.Get(state);
                _word.Color = noticed ? Red : _v < Visible ? Grey : Amber;
            }
        }
    }

    [HarmonyPatch(typeof(XUiC_HUDStatBar), nameof(XUiC_HUDStatBar.Update))]
    public static class HideStealthBar
    {
        public static void Postfix(XUiC_HUDStatBar __instance)
        {
            if (__instance.statType == HUDStatTypes.Stealth && __instance.ViewComponent != null && __instance.ViewComponent.IsVisible)
                __instance.ViewComponent.IsVisible = false;
        }
    }
}
