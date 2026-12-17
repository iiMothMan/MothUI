using System;
using System.Collections.Generic;
using UnityEngine;

namespace MothUI
{
    internal static class ModWidgets
    {
        public const string Prefix = "mod:";
        const string Mark = "mothui_widget";
        static XUi _xui;

        public static void Ensure(XUi xui)
        {
            if (xui == null || xui == _xui) return;
            _xui = xui;
            try
            {
                var found = new Dictionary<string, List<XUiV_Window>>();
                var order = new List<string>();
                foreach (XUiV_Window w in xui.windows)
                {
                    XUiController c = w?.Controller;
                    if (w?.ID == null || c == null || !c.CustomAttributes.ContainsKey(Mark)) continue;
                    string id = Prefix + (Attr(c, "mothui_id") ?? w.ID);
                    if (!found.TryGetValue(id, out List<XUiV_Window> list))
                    {
                        found[id] = list = new List<XUiV_Window>();
                        order.Add(id);
                    }
                    if (!list.Exists(x => x.ID == w.ID)) list.Add(w);
                }
                foreach (string id in order) Register(id, found[id]);
            }
            catch (Exception e)
            {
                Log.Warning("[MothUI] other mods' HUD widgets: " + e.Message);
            }
        }

        static void Register(string id, List<XUiV_Window> windows)
        {
            XUiController c = windows[0].Controller;
            HudPiece known = HudPieces.Of(id);
            if (known != null)
            {
                if (!known.FromMod || known.Windows[0] != windows[0].ID)
                    Log.Warning("[MothUI] two HUD widgets use the id " + id.Substring(Prefix.Length) + " (" + windows[0].ID + ", " +
                                known.Windows[0] + "): give one a mothui_id of its own");
                return;
            }

            float x0 = float.MaxValue, top = float.MinValue, x1 = float.MinValue, y0 = float.MaxValue;
            var names = new string[windows.Count];
            for (int i = 0; i < windows.Count; i++)
            {
                XUiV_Window w = windows[i];
                names[i] = w.ID;
                if (i > 0 && !string.Equals(w.Anchor, windows[0].Anchor, StringComparison.OrdinalIgnoreCase))
                    Log.Warning("[MothUI] HUD widget " + id.Substring(Prefix.Length) + ": " + w.ID + " has another anchor than " + windows[0].ID +
                                " - one widget's windows move together, so give them one anchor");
                Vector2i at = w.PaddedPosition, size = w.Size;
                x0 = Mathf.Min(x0, at.x);
                top = Mathf.Max(top, at.y);
                x1 = Mathf.Max(x1, at.x + size.x);
                y0 = Mathf.Min(y0, at.y - size.y);
            }
            var p = new HudPiece(id, x0, top, Mathf.Max(8f, x1 - x0), Mathf.Max(8f, top - y0), () => true, names)
            {
                Name = Attr(c, Mark) ?? windows[0].ID,
                Fade = Attr(c, "mothui_fade"),
                CanCombine = StringParsers.TryParseBool(Attr(c, "mothui_combine") ?? "false", out bool combine) && combine,
                FromMod = true,
            };
            if (p.Fade != null && !HudFade.Knows(p.Fade))
                Log.Warning("[MothUI] HUD widget " + id.Substring(Prefix.Length) + ": mothui_fade=\"" + p.Fade + "\" is not a MothUI widget (" +
                            HudFade.FadeNames + "); it won't fade");
            HudPieces.Add(p);
            HudLayout.Added(p);
            Theme.AddWindows(names);
            HudFade.Refresh();
            Log.Out("[MothUI] HUD widget from another mod: " + p.DisplayName + " (" + id.Substring(Prefix.Length) + ": " + string.Join(", ", names) + ")");
        }

        static string Attr(XUiController c, string name) =>
            c.CustomAttributes.TryGetValue(name, out object v) && v is string s && s.Trim().Length > 0 ? s.Trim() : null;
    }
}
