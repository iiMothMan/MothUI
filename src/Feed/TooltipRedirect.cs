using System;
using Audio;
using HarmonyLib;

namespace MothUI
{
    [HarmonyPatch(typeof(XUiC_PopupToolTip), nameof(XUiC_PopupToolTip.QueueTooltipInternal))]
    public static class TooltipRedirect
    {
        public const string DeniedSound = "ui_denied";

        static bool Prefix(string _text, string[] _args, string _alertSound, ToolTipEvent _eventHandler, bool _pinTooltip)
        {
            if (BuffTooltipOnce.Quiet) return false;
            if (!Config.GameMessages || string.IsNullOrEmpty(_text) || !XUiC_MessageFeed.Ready) return true;

            string text = Localization.Get(_text);
            if (_args != null && _args.Length != 0)
            {
                try { text = string.Format(text, Highlight.Args(_args)); }
                catch (FormatException) { }
            }
            else
            {
                text = Highlight.Numbers(text);
            }
            if (string.IsNullOrEmpty(text)) return true;

            if (!string.IsNullOrEmpty(_alertSound)) Manager.PlayInsidePlayerHead(_alertSound);
            _eventHandler?.HandleEvent();
            MessageKind kind = _alertSound == DeniedSound ? MessageKind.Warning : MessageKind.Info;
            if (_pinTooltip) Messages.Pin(_text, text, kind);
            else Messages.Show(text, kind);
            return false;
        }
    }

    [HarmonyPatch(typeof(XUiC_PopupToolTip), nameof(XUiC_PopupToolTip.RemovePinnedTooltipInternal))]
    public static class UnpinRedirect
    {
        static void Prefix(string _key) => Messages.Unpin(_key);
    }
}
