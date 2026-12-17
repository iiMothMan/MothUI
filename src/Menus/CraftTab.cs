using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace MothUI
{
    public class XUiC_CraftTab : XUiController
    {
        internal static readonly Color Lit = new Color(1f, 1f, 1f, 0.1f), Unlit = new Color(1f, 1f, 1f, 0f);
        const string Shape = "right,128,200,34";
        XUiView _tab;
        XUiV_Sprite _lit;
        XUiV_Label _title;
        Kit.XUiV_MuiBox _panel;

        bool Find()
        {
            if (_tab != null) return true;
            XUiController bag = xui.GetWindow("windowBackpack")?.Controller;
            XUiController tab = bag?.GetChildById("mui_crafttab");
            if (tab == null) return false;
            _tab = tab.ViewComponent;
            _lit = tab.GetChildById("lit")?.ViewComponent as XUiV_Sprite;
            _title = tab.GetChildById("title")?.ViewComponent as XUiV_Label;
            _panel = bag.GetChildById("mui_tabpanel")?.ViewComponent as Kit.XUiV_MuiBox;
            tab.OnPress += (_s, _b) => { if (IsOpen && !Hit(_tab, Mouse(xui))) GearCrafting.SetOpen(xui, !GearCrafting.Open); };
            return true;
        }

        public override void OnOpen()
        {
            base.OnOpen();
            Show(true);
        }

        public override void OnClose()
        {
            base.OnClose();
            Show(false);
        }

        void Show(bool on)
        {
            if (!Find()) return;
            if (_tab.IsVisible != on) _tab.IsVisible = on;
            if (_panel != null && _panel.TabAttr != (on ? Shape : "")) _panel.TabAttr = on ? Shape : "";
        }

        public override void Update(float _dt)
        {
            base.Update(_dt);
            GearCraftSlide.Tick();
            if (_tab == null) Show(true);
            bool over = Hit(_tab, Mouse(xui));
            if (over && Input.GetMouseButtonUp(0))
            {
                Audio.Manager.PlayInsidePlayerHead("craft_click_craft");
                GearCrafting.SetOpen(xui, !GearCrafting.Open);
            }
            bool lit = over || GearCrafting.Open;
            if (_lit != null && _lit.Color != (lit ? Lit : Unlit)) _lit.Color = lit ? Lit : Unlit;
            Color text = lit ? (Color)new Color32(241, 243, 245, 255) : new Color32(163, 169, 175, 255);
            if (_title != null && _title.Color != text) _title.Color = text;
        }

        internal static Vector3 Mouse(XUi xui)
        {
            Vector2 screen = xui.playerUI.CursorController.GetScreenPosition();
            return xui.playerUI.camera.ScreenToWorldPoint(new Vector3(screen.x, screen.y, 0f));
        }

        static readonly System.Collections.Generic.List<UIWidget> _widgets = new System.Collections.Generic.List<UIWidget>();

        internal static bool Hit(XUiView v, Vector3 mouse)
        {
            if (v?.UiTransform == null || !v.UiTransform.gameObject.activeInHierarchy) return false;
            _widgets.Clear();
            v.UiTransform.GetComponentsInChildren(false, _widgets);
            float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
            foreach (UIWidget w in _widgets)
            {
                if (!w.enabled || w.width < 2 || w.height < 2) continue;
                Vector3[] c = w.worldCorners;
                for (int k = 0; k < 4; k++)
                {
                    x0 = Mathf.Min(x0, c[k].x); y0 = Mathf.Min(y0, c[k].y);
                    x1 = Mathf.Max(x1, c[k].x); y1 = Mathf.Max(y1, c[k].y);
                }
            }
            return x0 < x1 && mouse.x >= x0 && mouse.x <= x1 && mouse.y >= y0 && mouse.y <= y1;
        }
    }

    internal static class GearCraftSlide
    {
        const float Duration = 0.24f, Slide = 70f, Away = -10000f;

        sealed class Move
        {
            public XUiV_Window W;
            public Vector3 From, To, End;
            public bool In, Out;
        }

        static readonly List<Move> _moves = new List<Move>();
        static float _t = -1f;

        static readonly string[] Shared = { "windowBackpack", "itemInfoPanel", "emptyInfoPanel" };

        public static void Run(XUi xui, bool open)
        {
            XUiWindowGroup wg = xui?.FindWindowGroupByName(GearCrafting.Group)?.WindowGroup;
            if (wg == null)
            {
                GearCrafting.Open = open;
                return;
            }
            Finish();
            var windows = new List<XUiV_Window>();
            foreach (XUiV_Window w in wg.Windows)
                if (w?.UiTransform != null) windows.Add(w);
            foreach (string name in Shared)
            {
                XUiV_Window w = xui.GetWindow(name);
                if (w?.UiTransform != null && !windows.Contains(w)) windows.Add(w);
            }
            var from = new Dictionary<XUiV_Window, Vector3>();
            foreach (XUiV_Window w in windows) from[w] = w.UiTransform.localPosition;
            GearCrafting.Open = open;
            xui.calculateWindowGroupLayout(wg);
            foreach (XUiV_Window w in windows)
            {
                Vector3 a = from[w], b = w.UiTransform.localPosition;
                bool hiddenBefore = a.x < Away, hiddenAfter = b.x < Away;
                if (hiddenBefore && hiddenAfter || (a - b).sqrMagnitude < 0.25f) continue;
                var m = new Move { W = w, End = b };
                if (hiddenBefore)
                {
                    m.In = true;
                    m.From = b + new Vector3(Slide, 0f, 0f);
                    m.To = b;
                }
                else if (hiddenAfter)
                {
                    m.Out = true;
                    m.From = a;
                    m.To = a + new Vector3(Slide, 0f, 0f);
                }
                else
                {
                    m.From = a;
                    m.To = b;
                }
                _moves.Add(m);
                Place(m, 0f);
            }
            _t = _moves.Count > 0 ? 0f : -1f;
        }

        public static void Tick()
        {
            if (_t < 0f) return;
            _t += Time.unscaledDeltaTime;
            float p = Mathf.Clamp01(_t / Duration);
            float e = 1f - (1f - p) * (1f - p) * (1f - p);
            foreach (Move m in _moves) Place(m, e);
            if (p >= 1f) Finish();
        }

        public static void Finish()
        {
            foreach (Move m in _moves)
            {
                if (m.W?.UiTransform == null) continue;
                Set(m.W, m.End);
                if (m.In || m.Out) m.W.ForceVisible(1f);
            }
            _moves.Clear();
            _t = -1f;
        }

        static void Place(Move m, float e)
        {
            if (m.W?.UiTransform == null) return;
            Set(m.W, Vector3.Lerp(m.From, m.To, e));
            if (m.In) m.W.ForceVisible(e);
            else if (m.Out) m.W.ForceVisible(1f - e);
        }

        static void Set(XUiV_Window w, Vector3 at)
        {
            var p = new Vector2i(Mathf.RoundToInt(at.x), Mathf.RoundToInt(at.y));
            if (w.Position != p) w.Position = p;
            w.UiTransform.localPosition = new Vector3(at.x, at.y, w.UiTransform.localPosition.z);
        }
    }

    [HarmonyPatch(typeof(XUiC_CraftingWindowGroup), nameof(XUiC_CraftingWindowGroup.OnOpen))]
    public static class GearCraftingStartClosed
    {
        static void Prefix(XUiC_CraftingWindowGroup __instance)
        {
            if (!GearCrafting.IsPage(__instance)) return;
            GearCraftSlide.Finish();
            GearCrafting.Open = false;
        }

        static void Postfix(XUiC_CraftingWindowGroup __instance)
        {
            if (GearCrafting.IsPage(__instance) && __instance.WindowGroup != null) __instance.xui.calculateWindowGroupLayout(__instance.WindowGroup);
        }
    }

    [HarmonyPatch(typeof(XUiC_RecipeEntry), "SelectedChanged")]
    public static class RecipePicked
    {
        static void Postfix(XUiC_RecipeEntry __instance, bool isSelected)
        {
            Color accent = Config.Accent;
            if (__instance.GetChildById("mui_selglow")?.ViewComponent is XUiV_Sprite glow)
            {
                glow.Color = new Color(accent.r, accent.g, accent.b, 0.65f);
                if (glow.IsVisible != isSelected) glow.IsVisible = isSelected;
            }
            if (__instance.GetChildById("mui_selrim")?.ViewComponent is XUiV_Sprite rim)
            {
                rim.Color = accent;
                if (rim.IsVisible != isSelected) rim.IsVisible = isSelected;
            }
        }
    }
}
