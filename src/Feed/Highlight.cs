using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace MothUI
{
    internal static class Highlight
    {
        const string Close = "[-]";
        static readonly Regex Tags = new Regex(@"\[[^\[\]]*\]");
        static readonly Regex Number = new Regex(@"(?<![\w.,])[-+]?\d+(?:[.,]\d+)*%?(?!\w)");
        static readonly Regex Placeholder = new Regex(@"\\\{\d+(?::[^}]*)?}");
        static readonly Dictionary<string, Regex> templates = new Dictionary<string, Regex>();

        static string Open => "[" + Config.HighlightColor + "]";

        public static string Wrap(string value) =>
            !Config.Highlight || string.IsNullOrEmpty(value) ? value : Open + value + Close;

        public static object[] Args(string[] args)
        {
            var wrapped = new object[args.Length];
            for (int i = 0; i < args.Length; i++) wrapped[i] = Wrap(args[i]);
            return wrapped;
        }

        public static string Numbers(string text)
        {
            if (!Config.Highlight || string.IsNullOrEmpty(text)) return text;
            var sb = new StringBuilder(text.Length + 16);
            int last = 0;
            foreach (Match tag in Tags.Matches(text))
            {
                AppendNumbers(sb, text.Substring(last, tag.Index - last));
                sb.Append(tag.Value);
                last = tag.Index + tag.Length;
            }
            AppendNumbers(sb, text.Substring(last));
            return sb.ToString();
        }

        static void AppendNumbers(StringBuilder sb, string part)
        {
            if (part.Length == 0) return;
            sb.Append(Number.Replace(part, m => Open + m.Value + Close));
        }

        public static string FromTemplate(string text, params string[] keys)
        {
            if (!Config.Highlight || string.IsNullOrEmpty(text)) return text;
            foreach (string key in keys)
            {
                Regex rx = TemplateRegex(key);
                if (rx == null) continue;
                Match m = rx.Match(text);
                if (!m.Success) continue;
                var sb = new StringBuilder(text.Length + 32);
                int last = 0;
                for (int g = 1; g < m.Groups.Count; g++)
                {
                    Group group = m.Groups[g];
                    if (group.Length == 0 || group.Index < last) continue;
                    sb.Append(text, last, group.Index - last);
                    sb.Append(Wrap(group.Value));
                    last = group.Index + group.Length;
                }
                sb.Append(text, last, text.Length - last);
                return sb.ToString();
            }
            return Numbers(text);
        }

        static Regex TemplateRegex(string key)
        {
            if (templates.TryGetValue(key, out Regex cached)) return cached;
            string template = Localization.Get(key);
            Regex rx = null;
            if (!string.IsNullOrEmpty(template) && template != key && template.Contains("{"))
            {
                string pattern = Placeholder.Replace(Regex.Escape(template), "(.+?)");
                rx = new Regex(@"^(?:\[[^\[\]]*\])*" + pattern + "$", RegexOptions.Singleline);
            }
            templates[key] = rx;
            return rx;
        }
    }
}
