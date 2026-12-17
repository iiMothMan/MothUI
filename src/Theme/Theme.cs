using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace MothUI
{
    public static class Theme
    {
        public static readonly Color GlassRgb = new Color32(9, 11, 13, 255);
        const float GlassBase = 0.62f;
        static readonly Color White88 = new Color(0.925f, 0.937f, 0.945f, 0.88f);

        static readonly string[] Windows =
        {
            "windowToolbelt", "HUDLeftStatBars", "HUDRightStatBars", "windowCompass", "windowLocation", "windowQuestTracker",
            "windowRecipeTracker", "windowTargetBar", "interactionPrompt", "MothUIBuffs", "MothUITopStats",
            "MothUIHealth", "MothUIStamina", "MothUIFood", "MothUIWater", "MothUIXp", "MothUIHeldItem", "MothUIHudEditorBar",

            "windowPagingHeader", "MothUIPageTitle", "MothUIPageLevel", "MothUIPageFooter", "MothUIPageInfo", "MothUIPageKeys",
            "windowBackpack", "itemInfoPanel", "emptyInfoPanel", "CharacterFrameWindow", "ActiveBuffsWindow", "buffInfoPanel",
            "MothUIJournalTabs", "windowCraftingList", "craftingInfoPanel", "windowCraftingQueue",
            "windowQuestList", "windowQuestSharedList", "windowQuestDescription", "windowQuestObjectives", "windowQuestRewards",
            "windowChallengeList", "windowChallengeEntryDescription", "mapArea", "mapTracking", "mapInvites",
            "mapTrackingPopup", "mapAreaSetWaypoint", "mapAreaChooseWaypoint", "mapAreaEnterWaypointName",
            "windowNonPagingHeader", "toolTip", "windowLooting", "windowBagStorage", "ingameMenu", "windowRadial", "players",
            "windowSkillList", "windowSkillAttributeInfo", "windowSkillSkillInfo", "windowSkillPerkInfo", "windowSkillBookInfo",
            "windowSkillCraftingInfo",

            "MothUIInfo", "MothUIDash", "windowTrader", "windowResponses", "windowQuestOffer",

            "MothUIGCList", "MothUIGCCard", "MothUIGCQueue",

            "MothUIGroup1", "MothUIGroup2", "MothUIGroup3", "MothUIGroup4", "MothUIGroup5", "MothUIGroup6",
        };
        static readonly HashSet<string> WindowSet = new HashSet<string>(Windows);

        sealed class Tinted
        {
            public XUiV_Sprite Sprite;
            public float Alpha;
            public string Role;
        }

        static readonly HashSet<string> Faint = new HashSet<string>
            { "mui_line", "mui_rim", "mui_track", "mui_divider", "mui_slotedge", "mui_durtrack", "mui_xltrack" };
        const float HighGlass = 0.93f;

        static readonly List<XUiV_LabelBase> _words = new List<XUiV_LabelBase>();
        static readonly HashSet<XUiV_LabelBase> _wordSet = new HashSet<XUiV_LabelBase>();
        static readonly List<Tinted> _tinted = new List<Tinted>();

        static readonly Dictionary<XUiV_Sprite, float> _authored = new Dictionary<XUiV_Sprite, float>();
        static readonly List<XUiC_ItemStack> _belt = new List<XUiC_ItemStack>();
        static readonly List<XUiV_Label> _accentLabels = new List<XUiV_Label>();
        static XUi _xui;
        static bool _more;
        static int _version = -1;
        static float _next;

        public static void Init()
        {
            ModEvents.GameUpdate.RegisterHandler(OnGameUpdate);
            ModEvents.WorldShuttingDown.RegisterHandler((ref ModEvents.SWorldShuttingDownData _) => Forget());
        }

        static void Forget()
        {
            _words.Clear();
            _tinted.Clear();
            _authored.Clear();
            _belt.Clear();
            _xui = null;
        }

        static void OnGameUpdate(ref ModEvents.SGameUpdateData data)
        {
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 0.25f;
            try
            {
                LocalPlayerUI ui = LocalPlayerUI.GetUIForPrimaryPlayer();
                if (ui?.xui == null || !ui.xui.IsReady) return;
                bool rebuilt = ui.xui != _xui || _more || Stale();
                _more = false;
                if (rebuilt) Collect(ui.xui);
                if (rebuilt || _version != Config.Version) Apply();
            }
            catch (System.Exception e)
            {
                Log.Warning("[MothUI] Theme: " + e.Message);
                _tinted.Clear();
                _belt.Clear();
            }
        }

        static bool Stale()
        {
            if (_tinted.Count == 0) return true;
            foreach (Tinted t in _tinted)
                if (t.Sprite.UiTransform == null) return true;
            foreach (XUiC_ItemStack s in _belt)
                if (s.ViewComponent?.UiTransform == null) return true;
            return false;
        }

        internal static void AddWindows(IEnumerable<string> names)
        {
            foreach (string n in names) WindowSet.Add(n);
            _more = true;
        }

        static void Collect(XUi xui)
        {
            ModWidgets.Ensure(xui);
            Restore();
            _words.Clear();
            _wordSet.Clear();
            _tinted.Clear();
            _belt.Clear();
            _accentLabels.Clear();
            var dead = new List<XUiV_Sprite>();
            foreach (XUiV_Sprite s in _authored.Keys)
                if (s.UiTransform == null) dead.Add(s);
            foreach (XUiV_Sprite s in dead) _authored.Remove(s);
            if (xui != _xui) _authored.Clear();
            _xui = xui;

            foreach (XUiV_Window w in xui.windows)
                if (w.ID != null && WindowSet.Contains(w.ID)) Walk(w.Controller);
            xui.GetChildByType<XUiC_Toolbelt>()?.GetChildrenByType(_belt);
        }

        static void Walk(XUiController c)
        {
            if (c == null) return;
            if (c.ViewComponent is XUiV_Sprite s && s.ID != null && s.ID.StartsWith("mui_"))
            {
                string role = s.ID;
                if (role == "mui_glass" || role == "mui_accent" || role == "mui_hp" || role == "mui_st" || role == "mui_food" ||
                    role == "mui_water" || role == "mui_xp" || Faint.Contains(role))
                {
                    if (!_authored.TryGetValue(s, out float alpha)) _authored[s] = alpha = s.Color.a;
                    _tinted.Add(new Tinted { Sprite = s, Alpha = alpha, Role = role });
                }
            }
            else if (c.ViewComponent is XUiV_Label l)
            {
                if (l.ID == "mui_accent" || l.ID == "lblWindowName") _accentLabels.Add(l);
                if (l.UiTransform != null && _wordSet.Add(l)) _words.Add(l);
            }
            if (c.Children == null) return;
            foreach (XUiController child in c.Children) Walk(child);
        }

        static void Apply()
        {
            _version = Config.Version;
            bool high = Config.HighContrast;
            float glass = (high ? Mathf.Max(Config.Glass, HighGlass) : Config.Glass) / GlassBase;
            foreach (Tinted t in _tinted)
            {
                float a;
                Color c;
                if (Faint.Contains(t.Role))
                {
                    c = t.Sprite.Color;
                    a = high ? Mathf.Min(0.6f, t.Alpha * 3f + 0.06f) : t.Alpha;
                }
                else
                {
                    c = Want(t.Role);
                    a = t.Role == "mui_glass" ? Mathf.Clamp01(t.Alpha * glass) : t.Alpha * c.a;
                }
                var color = new Color(c.r, c.g, c.b, a);
                if (t.Sprite.Color != color) t.Sprite.Color = color;
            }
            Color32 accent = Config.Accent;
            foreach (XUiC_ItemStack s in _belt) s.holdingColor = accent;
            foreach (XUiV_Label l in _accentLabels)
                if (l.UiTransform != null && l.Color != Config.Accent) l.Color = Config.Accent;
            if (high) Contrast();
            else Restore();
        }

        static void Contrast() => Redraw();

        static void Restore() => Redraw();

        static void Redraw()
        {
            foreach (XUiV_LabelBase l in _words)
                if (l.UiTransform != null) l.SetDirty();
        }

        internal static void Lift(XUiV_LabelBase view)
        {
            UILabel label = view.label;
            if (label == null || !_wordSet.Contains(view)) return;
            Color c = label.color;
            float grey = Mathf.Max(c.r, Mathf.Max(c.g, c.b)) - Mathf.Min(c.r, Mathf.Min(c.g, c.b));
            if (grey < 0.08f && c.r < 0.9f) c = Color.Lerp(c, new Color(1f, 1f, 1f, c.a), 0.65f);
            if (label.color != c) label.color = c;
            label.effectStyle = UILabel.Effect.Outline;
            label.effectColor = new Color(0f, 0f, 0f, 0.9f);
        }

        public static Color Want(string role)
        {
            switch (role)
            {
                case "mui_glass": return GlassRgb;
                case "mui_accent": return Config.Accent;
                case "mui_hp": return Bar(0, "E5484D", true);
                case "mui_st": return Bar(1, "5FBF6B", false);
                case "mui_food": return Bar(2, "E0B04A", false);
                case "mui_water": return Bar(3, "4C9BE8", false);
                case "mui_xp": return Bar(4, "9B7BEA", true);
            }
            return Color.white;
        }

        static Color Bar(int i, string classic, bool accent)
        {
            switch (Config.Bars)
            {
                case 0: return Access.Bar(i) ?? Config.Hex(classic);
                case 1: return accent ? Config.Accent : White88;
                case 3: return Config.BarColours[i];
                default: return White88;
            }
        }
    }

    [HarmonyPatch(typeof(XUiV_LabelBase), "updateData")]
    static class ThemeContrastHold
    {
        static void Postfix(XUiV_LabelBase __instance)
        {
            if (Config.HighContrast) Theme.Lift(__instance);
        }
    }
}
