using System;
using System.Collections.Generic;
using UnityEngine;

namespace MothUI
{
    internal static class Groups
    {
        public const int Slots = 6;
        const float PadX = 14f, PadY = 6f, Gap = 16f, ColumnGap = 6f;
        static readonly string[] OwnGlass = { "mui_glass", "mui_rim", "mui_shade" };

        static readonly Dictionary<XUiV_Window, KeyValuePair<Vector3, float>> _placed = new Dictionary<XUiV_Window, KeyValuePair<Vector3, float>>();
        static readonly Dictionary<XUiV_Window, List<XUiView>> _hidden = new Dictionary<XUiV_Window, List<XUiView>>();
        static readonly HashSet<XUiV_Window> _seen = new HashSet<XUiV_Window>();
        static readonly List<XUiV_Window> _gone = new List<XUiV_Window>();
        static readonly List<KeyValuePair<XUiV_Window, Rect>> _items = new List<KeyValuePair<XUiV_Window, Rect>>();
        static readonly List<UIWidget> _widgets = new List<UIWidget>();

        public static int GroupOf(HudPiece p)
        {
            if (p == null || (p.Host == null && !p.CanCombine)) return 0;
            int s = HudLayout.Get(p.Id).Style;
            return (s & 0xFF) == 1 ? (s >> 8) & 0xFF : 0;
        }

        static int OrderOf(HudPiece p) => (HudLayout.Get(p.Id).Style >> 16) & 0x7FFF;

        public static bool Grouped(HudPiece p) => GroupOf(p) > 0;

        public static HudPiece Slot(int g) => HudPieces.Of("group" + g);

        public static int SlotOf(HudPiece group) =>
            group != null && group.IsGroup && int.TryParse(group.Id.Substring(5), out int g) ? g : 0;

        public static bool Column(HudPiece group) => (HudLayout.Get(group.Id).Style & 1) == 1;

        public static int Count(int g)
        {
            int n = 0;
            foreach (HudPiece p in HudPieces.All)
                if (GroupOf(p) == g) n++;
            return n;
        }

        public static List<HudPiece> Members(int g)
        {
            var list = new List<HudPiece>();
            if (g <= 0) return list;
            foreach (HudPiece p in HudPieces.All)
                if (GroupOf(p) == g) list.Add(p);
            list.Sort((a, b) => OrderOf(a).CompareTo(OrderOf(b)));
            return list;
        }

        static List<HudPiece> MembersNow(int g)
        {
            if (_membersEdits != HudLayout.Edits || _membersAll != HudPieces.All)
            {
                Array.Clear(_members, 0, _members.Length);
                _membersEdits = HudLayout.Edits;
                _membersAll = HudPieces.All;
            }
            return _members[g] ?? (_members[g] = Members(g));
        }

        static readonly List<HudPiece>[] _members = new List<HudPiece>[Slots + 1];
        static int _membersEdits = -1;
        static HudPiece[] _membersAll;
        static readonly string[] SlotWindows = { null, "MothUIGroup1", "MothUIGroup2", "MothUIGroup3", "MothUIGroup4", "MothUIGroup5", "MothUIGroup6" };

        public static string Name(HudPiece group)
        {
            var names = new List<string>();
            foreach (HudPiece m in Members(SlotOf(group))) names.Add(m.DisplayName);
            return names.Count > 0 ? string.Join(" + ", names.ToArray()) : group.DisplayName;
        }

        public static bool Combine(HudPiece dragged, HudPiece target, int at, XUi xui)
        {
            if (dragged == null || target == null || dragged == target) return false;
            List<HudPiece> moving = dragged.IsGroup ? Members(SlotOf(dragged)) : new List<HudPiece> { dragged };
            int g;
            List<HudPiece> list;
            if (target.IsGroup)
            {
                g = SlotOf(target);
                list = Members(g);
            }
            else
            {
                g = FreeSlot(dragged);
                if (g == 0) return false;
                list = new List<HudPiece> { target };
                PlaceAt(g, target, xui);
            }
            foreach (HudPiece m in moving) list.Remove(m);
            list.InsertRange(Mathf.Clamp(at, 0, list.Count), moving);
            for (int i = 0; i < list.Count; i++)
            {
                HudLayout.Entry e = HudLayout.Get(list[i].Id);
                e.Style = 1 | (g << 8) | (i << 16);
                HudLayout.Set(list[i].Id, e);
            }
            return true;
        }

        static int FreeSlot(HudPiece dragged)
        {
            int own = SlotOf(dragged);
            for (int g = 1; g <= Slots; g++)
                if (g != own && Count(g) == 0) return g;
            return own;
        }

        static void PlaceAt(int g, HudPiece target, XUi xui)
        {
            HudPiece slot = Slot(g);
            XUiV_Window gw = xui?.GetWindow(slot.Windows[0]), tw = xui?.GetWindow(target.Windows[0]);
            var entry = new HudLayout.Entry { Scale = 1f, Style = 0 };
            if (gw?.UiTransform != null && tw?.UiTransform != null && Content(tw.UiTransform, out Rect c))
            {
                float s = Mathf.Clamp(tw.UiTransform.localScale.x, HudLayout.MinScale, HudLayout.MaxScale);
                Vector3 world = tw.UiTransform.TransformPoint(new Vector3(c.xMin, c.yMax, 0f));
                Vector3 local = gw.UiTransform.parent.InverseTransformPoint(world) - new Vector3(PadX, -PadY, 0f) * s;
                entry.X = Mathf.Round(local.x - gw.PaddedPosition.x);
                entry.Y = Mathf.Round(local.y - gw.PaddedPosition.y);
                entry.Scale = s;
            }
            HudLayout.Set(slot.Id, entry);
        }

        public static void Release(HudPiece m, XUi xui)
        {
            HudLayout.Entry e = HudLayout.Get(m.Id);
            var own = new HudLayout.Entry { Scale = e.Scale, Hidden = e.Hidden, Style = 1 };
            XUiV_Window w = xui?.GetWindow(m.Windows[0]);
            if (w?.UiTransform != null)
            {
                Vector3 lp = w.UiTransform.localPosition;
                own.X = Mathf.Round(lp.x - w.PaddedPosition.x);
                own.Y = Mathf.Round(lp.y - w.PaddedPosition.y);
                own.Scale = Mathf.Clamp(w.UiTransform.localScale.x, HudLayout.MinScale, HudLayout.MaxScale);
            }
            HudLayout.Set(m.Id, own);
        }

        public static void Apply(XUi xui)
        {
            _seen.Clear();
            for (int g = 1; g <= Slots; g++)
            {
                List<HudPiece> members = MembersNow(g);
                bool one = members.Count == 1;
                if (one) Release(members[0], xui);
                XUiV_Window gw = xui.GetWindow(SlotWindows[g]);
                if (gw?.UiTransform == null) continue;
                if (one || members.Count < 2 || !gw.IsOpen) Pill(gw, 0, 0, false, false);
                else Layout(gw, members, Column(Slot(g)));
            }

            _gone.Clear();
            foreach (XUiV_Window w in _hidden.Keys)
                if (!_seen.Contains(w)) _gone.Add(w);
            foreach (XUiV_Window w in _gone)
            {
                foreach (XUiView v in _hidden[w])
                    if (v.UiTransform != null) v.IsVisible = true;
                _hidden.Remove(w);
                _placed.Remove(w);
            }
        }

        static void Layout(XUiV_Window gw, List<HudPiece> members, bool column)
        {
            Transform gt = gw.UiTransform;
            float s = gt.localScale.x;
            _items.Clear();
            float maxW = 0f, maxH = 0f;
            foreach (HudPiece m in members)
            {
                XUiV_Window w = gw.xui.GetWindow(m.Windows[0]);
                if (w?.UiTransform == null || !w.IsOpen) continue;
                _seen.Add(w);
                HideGlass(w);
                if (!Content(w.UiTransform, out Rect c)) continue;
                _items.Add(new KeyValuePair<XUiV_Window, Rect>(w, c));
                maxW = Mathf.Max(maxW, c.width);
                maxH = Mathf.Max(maxH, c.height);
            }
            if (_items.Count == 0)
            {
                Pill(gw, 0, 0, false, column);
                return;
            }
            float x = PadX, y = -PadY;
            foreach (KeyValuePair<XUiV_Window, Rect> it in _items)
            {
                Rect c = it.Value;

                var at = column ? new Vector3(PadX, y, 0f) : new Vector3(x, -PadY - (maxH - c.height) / 2f, 0f);
                Place(it.Key, gt.TransformPoint(at), c, s);
                if (column) y -= c.height + ColumnGap;
                else x += c.width + Gap;
            }
            float width = column ? maxW + PadX * 2f : x - Gap + PadX;
            float height = column ? -y - ColumnGap + PadY : maxH + PadY * 2f;
            Pill(gw, Mathf.CeilToInt(width), Mathf.CeilToInt(height), true, column);
        }

        static void Place(XUiV_Window w, Vector3 world, Rect c, float s)
        {
            Transform t = w.UiTransform;
            Vector3 local = t.parent.InverseTransformPoint(world) - new Vector3(c.xMin, c.yMax, 0f) * s;
            _placed[w] = new KeyValuePair<Vector3, float>(new Vector3(Mathf.Round(local.x), Mathf.Round(local.y), t.localPosition.z), s);
            Put(w);
        }

        static void Put(XUiV_Window w)
        {
            KeyValuePair<Vector3, float> v = _placed[w];
            Transform t = w.UiTransform;
            if ((t.localPosition - v.Key).sqrMagnitude > 0.01f) t.localPosition = v.Key;
            if (Mathf.Abs(t.localScale.x - v.Value) > 0.0001f || Mathf.Abs(t.localScale.y - v.Value) > 0.0001f)
                t.localScale = new Vector3(v.Value, v.Value, 1f);
        }

        public static bool PlaceAgain(XUiV_Window w, HudPiece p)
        {
            if (!Grouped(p)) return false;
            if (w.UiTransform != null && _placed.ContainsKey(w)) Put(w);
            return true;
        }

        static void HideGlass(XUiV_Window w)
        {
            if (!_hidden.TryGetValue(w, out List<XUiView> list))
            {
                list = new List<XUiView>();
                Collect(w.Controller, list);
                _hidden[w] = list;
            }
            foreach (XUiView v in list)
                if (v.IsVisible) v.IsVisible = false;
        }

        static void Collect(XUiController c, List<XUiView> into)
        {
            if (c == null) return;
            if (c.ViewComponent != null && System.Array.IndexOf(OwnGlass, c.ViewComponent.ID) >= 0) into.Add(c.ViewComponent);
            foreach (XUiController k in c.Children) Collect(k, into);
        }

        static void Pill(XUiV_Window gw, int w, int h, bool show, bool column)
        {
            XUiController c = gw.Controller;
            if (c == null) return;
            Size(c.GetChildById("rowpill"), show && !column, w, h);
            Size(c.GetChildById("colpanel"), show && column, w, h);
        }

        static void Size(XUiController box, bool show, int w, int h)
        {
            XUiView v = box?.ViewComponent;
            if (v == null) return;
            if (v.IsVisible != show) v.IsVisible = show;
            if (!show) return;
            Resize(box, new Vector2i(w, h));
        }

        static void Resize(XUiController c, Vector2i size)
        {
            XUiView v = c.ViewComponent;
            if (v != null)
            {
                Vector2i want = v.ID == "mui_shade" ? new Vector2i(size.x + 36, size.y + 36) : size;
                if (v.Size != want) v.Size = want;
            }
            foreach (XUiController k in c.Children) Resize(k, size);
        }

        public static bool Content(Transform root, out Rect r)
        {
            r = default(Rect);
            float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
            _widgets.Clear();
            root.GetComponentsInChildren(false, _widgets);
            foreach (UIWidget wd in _widgets)
            {
                if (!wd.enabled || wd.color.a < 0.02f || wd.width < 3 || wd.height < 3) continue;
                if (!(wd is UIBasicSprite) && !(wd is UILabel)) continue;
                string n = wd.name;
                if (n.Contains("shade") || n.Contains("glow")) continue;
                if (wd is UILabel label && string.IsNullOrEmpty(label.text)) continue;
                Vector3[] corners = wd is UILabel text ? XUiC_HudEditor.PrintedCorners(text) : wd.worldCorners;
                for (int k = 0; k < 4; k++)
                {
                    Vector3 q = root.InverseTransformPoint(corners[k]);
                    x0 = Mathf.Min(x0, q.x);
                    y0 = Mathf.Min(y0, q.y);
                    x1 = Mathf.Max(x1, q.x);
                    y1 = Mathf.Max(y1, q.y);
                }
            }
            if (x0 >= x1 || y0 >= y1) return false;
            r = Rect.MinMaxRect(x0, y0, x1, y1);
            return true;
        }

        public static bool FadeOf(XUiV_Window w, out float alpha)
        {
            alpha = 1f;
            if (w.ID == null || w.ID.Length != 12 || !w.ID.StartsWith("MothUIGroup", System.StringComparison.Ordinal)) return false;
            int g = w.ID[11] - '0';
            if (g < 1 || g > Slots) return false;
            float best = 0f;
            bool any = false;
            foreach (HudPiece m in MembersNow(g))
            {
                XUiV_Window mw = w.xui.GetWindow(m.Windows[0]);
                if (mw == null) continue;
                any = true;
                best = Mathf.Max(best, HudFade.WindowAlpha.TryGetValue(mw, out float a) ? a : 1f);
            }
            if (!any) return false;
            alpha = best;
            return true;
        }
    }
}
