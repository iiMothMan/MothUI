using System.Collections.Generic;
using System.Text.RegularExpressions;
using HarmonyLib;

namespace MothUI
{
    [HarmonyPatch(typeof(XUiC_InteractionPrompt), nameof(XUiC_InteractionPrompt.SetText))]
    public static class PromptColors
    {
        const string Key = "FFC24D", Fresh = "8FD16A", Empty = "8C9298";

        static readonly Regex Action = new Regex(@"\[action:[^\]]*\]", RegexOptions.Compiled);
        static readonly Regex WrittenKey = new Regex(@"\( [^()\[\]]{1,16} \)", RegexOptions.Compiled);
        static readonly Dictionary<string, Regex> Formats = new Dictionary<string, Regex>();

        static void Prefix(ref string _text)
        {
            if (!Config.PromptColors || string.IsNullOrEmpty(_text)) return;
            string text = _text;
            if (Matches("lootTooltipEmpty", text)) text = "[" + Empty + "]" + text + "[-]";
            else
            {
                string tail = Tail("lootTooltipNew") ?? Tail("lootEntity");
                if (!string.IsNullOrEmpty(tail) && (Matches("lootTooltipNew", text) || Matches("lootEntity", text)) && text.EndsWith(tail))
                {
                    string mark = tail.TrimStart();
                    text = text.Substring(0, text.Length - mark.Length) + "[" + Fresh + "]" + mark + "[-]";
                }
            }
            text = Action.IsMatch(text)
                ? Action.Replace(text, m => "[" + Key + "]" + m.Value + "[-]")
                : WrittenKey.Replace(text, m => "[" + Key + "]" + m.Value + "[-]");
            _text = text;
        }

        static bool Matches(string key, string text)
        {
            string format = Localization.Get(key);
            if (string.IsNullOrEmpty(format) || format == key) return false;
            if (!Formats.TryGetValue(format, out Regex r))
                Formats[format] = r = new Regex("^" + Regex.Replace(Regex.Escape(format), @"\\\{\d+}", ".*?") + "$", RegexOptions.Singleline);
            return r.IsMatch(text);
        }

        static string Tail(string key)
        {
            string format = Localization.Get(key);
            int at = format?.LastIndexOf("{1}") ?? -1;
            return at < 0 ? null : format.Substring(at + 3);
        }
    }
}
