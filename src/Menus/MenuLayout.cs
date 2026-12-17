using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace MothUI
{
    [HarmonyPatch(typeof(XUi), nameof(XUi.calculateWindowGroupLayout))]
    public static class MenuLayout
    {
        const float Edge = 30f;
        const float Bottom = 108f;

        sealed class Screen
        {
            public float Scale = 1f;
            public readonly Dictionary<string, Vector2i> Places = new Dictionary<string, Vector2i>();
            public readonly HashSet<string> RightEdge = new HashSet<string>();
            public readonly List<Column> Columns = new List<Column>();

            public readonly HashSet<string> Hidden = new HashSet<string>();

            public bool Centre;

            public readonly HashSet<string> Grown = new HashSet<string>();
            public Screen Grow(params string[] windows) { foreach (string w in windows) Grown.Add(w); return this; }
            public Screen At(string window, int x, int y) { Places[window] = new Vector2i(x, y); return this; }
            public Screen Hide(params string[] windows) { foreach (string w in windows) Hidden.Add(w); return this; }
            public Screen AtRight(string window, int right, int y) { RightEdge.Add(window); return At(window, right, y); }
            public Screen Stack(int x, int y, int gap, params string[] windows) { Columns.Add(new Column { X = x, Y = y, Gap = gap, Windows = windows }); return this; }
        }

        sealed class Column
        {
            public int X, Y, Gap;
            public string[] Windows;
        }

        static Screen Info(Screen s, int x, int y) => s.At("itemInfoPanel", x, y).At("emptyInfoPanel", x, y).Hide("buffInfoPanel");

        static Screen Workstation(params string[] column) => Info(new Screen { Scale = 0.86f }
            .At("windowCraftingList", -846, 367)
            .At("windowCraftingQueue", -846, -179)
            .At("craftingInfoPanel", -346, 367)
            .Stack(4, 367, 12, column.Length > 0 ? column : new[] { "windowToolsForge", "windowToolsCampfire", "windowFuel", "windowForgeInput",
                                                                    "windowThreeForgeInput", "windowOutput", "windowThreeForgeOutput" })
            .At("windowBackpack", 252, 367), -346, 367);

        static readonly HashSet<string> Placed = new HashSet<string>
        {
            "windowCraftingList", "windowCraftingQueue", "craftingInfoPanel", "windowBackpack", "itemInfoPanel", "emptyInfoPanel",
            "buffInfoPanel", "windowNonPagingHeader", "windowPagingHeader",
        };
        static readonly Dictionary<string, Screen> Modded = new Dictionary<string, Screen>();

        static Screen ModdedWorkstation(XUiWindowGroup wg)
        {
            if (Modded.TryGetValue(wg.Id, out Screen s)) return s;
            var column = new List<string>();
            foreach (XUiV_Window w in wg.Windows)
                if (!Placed.Contains(w.ID)) column.Add(w.ID);
            return Modded[wg.Id] = Workstation(column.ToArray());
        }

        static Screen Container(string window) => new Screen { Centre = true }
            .AtRight(window, -20, 316)
            .At("windowBackpack", 20, 316)
            .Hide("itemInfoPanel", "emptyInfoPanel", "buffInfoPanel");

        static readonly Dictionary<string, Screen> Screens = new Dictionary<string, Screen>
        {
            ["character"] = Info(new Screen { Scale = 0.888f }
                .At("windowBackpack", -750, 356)
                .At("CharacterFrameWindow", -68, 356)
                .Hide("ActiveBuffsWindow"), 390, 356).Grow("itemInfoPanel", "emptyInfoPanel"),

            ["crafting"] = Info(new Screen()
                .At("windowCraftingList", -728, 316)
                .At("windowCraftingQueue", -728, -230)
                .At("craftingInfoPanel", -228, 316)
                .At("windowBackpack", 122, 316), -228, 316),

            ["quests"] = new Screen()
                .At("MothUIJournalTabs", -170, 318)
                .At("windowQuestList", -590, 268)
                .At("windowQuestSharedList", -590, -124)
                .At("windowQuestDescription", -110, 268)
                .At("windowQuestObjectives", -110, 30)
                .At("windowQuestRewards", -110, -168),

            ["challenges"] = new Screen()
                .At("MothUIJournalTabs", -170, 318)
                .At("windowChallengeList", -620, 268)
                .At("windowChallengeEntryDescription", 60, 268),

            ["map"] = new Screen { Scale = 0.887f }
                .At("mapTracking", -665, 356)
                .At("mapInvites", -665, -96)
                .At("mapArea", -315, 356),

            ["skills"] = new Screen { Scale = 0.888f }
                .At("windowSkillList", -728, 316)
                .At("windowSkillAttributeInfo", 8, 316)
                .At("windowSkillSkillInfo", 8, 316)
                .At("windowSkillPerkInfo", 8, 316)
                .At("windowSkillBookInfo", 8, 316)
                .At("windowSkillCraftingInfo", 8, 316),

            ["players"] = new Screen()
                .At("players", -728, 316),

            ["creative"] = Info(new Screen { Scale = 0.78f }
                .At("windowCreative2", -815, 405)
                .At("windowBackpack", 216, 405), -154, 405),

            ["trader"] = Info(new Screen { Scale = 0.88f }
                .At("windowTrader", -822, 359)
                .At("serviceInfoPanel", -145, 359)
                .At("windowBackpack", 225, 359), -145, 359),
            ["looting"] = Container("windowLooting"),
            ["bagStorage"] = Container("windowBagStorage"),
            ["workstation_campfire"] = Workstation(),
            ["workstation_forge"] = Workstation(),
            ["workstation_forge_nosmelting"] = Workstation(),
            ["workstation_cementMixer"] = Workstation(),
            ["workstation_workbench"] = Workstation(),
            ["workstation_chemistryStation"] = Workstation(),
        };

        static readonly Dictionary<string, Screen> HoverScreens = new Dictionary<string, Screen>
        {
            ["character"] = new Screen { Scale = 0.888f, Centre = true }
                .At("windowBackpack", -750, 356)
                .At("CharacterFrameWindow", -68, 356)
                .Hide("itemInfoPanel", "emptyInfoPanel", "buffInfoPanel", "ActiveBuffsWindow"),
            ["creative"] = new Screen { Scale = 0.78f, Centre = true }
                .At("windowCreative2", -815, 405)
                .At("windowBackpack", -146, 405)
                .Hide("itemInfoPanel", "emptyInfoPanel", "buffInfoPanel"),
        };

        static readonly Screen GearCraft = new Screen { Scale = 0.888f }
            .At("CharacterFrameWindow", -796, 356)
            .At("windowBackpack", -372, 356)
            .At("MothUIGCTab", 226, 228)
            .At("MothUIGCList", 276, 356)
            .At("MothUIGCCard", 276, -28)
            .At("itemInfoPanel", 276, -28)
            .At("emptyInfoPanel", 276, -28)
            .At("MothUIGCQueue", 276, -290)
            .Hide("buffInfoPanel", "ActiveBuffsWindow");

        static readonly Screen GearOnly = new Screen { Scale = 0.888f, Centre = true }
            .At("CharacterFrameWindow", -796, 356)
            .At("windowBackpack", -372, 356)
            .At("MothUIGCTab", 226, 228)
            .Hide("MothUIGCList", "MothUIGCCard", "MothUIGCQueue", "itemInfoPanel", "emptyInfoPanel",
                  "buffInfoPanel", "ActiveBuffsWindow");

        static readonly Screen GearOnlyInfo = new Screen { Scale = 0.888f, Centre = true }
            .At("CharacterFrameWindow", -796, 356)
            .At("windowBackpack", -372, 356)
            .At("MothUIGCTab", 226, 228)
            .At("itemInfoPanel", 276, 356)
            .At("emptyInfoPanel", 276, 356)
            .Hide("MothUIGCList", "MothUIGCCard", "MothUIGCQueue", "buffInfoPanel", "ActiveBuffsWindow");

        public static void Postfix(XUi __instance, XUiWindowGroup _wg)
        {
            PadCard.Hook();
            if (_wg == null || _wg.Id == "backpack" || __instance.stackPanelRoot == null) return;
            try
            {
                Screen screen = _wg.Id == GearCrafting.Group && GearCrafting.Active
                    ? GearCrafting.Open ? GearCraft : Config.CardMode == 0 ? GearOnly : GearOnlyInfo
                    : null;
                if (screen == null && Config.CardMode == 0) HoverScreens.TryGetValue(_wg.Id, out screen);
                if (screen == null && !Screens.TryGetValue(_wg.Id, out screen) && _wg.Id.StartsWith("workstation_", System.StringComparison.Ordinal))
                    screen = ModdedWorkstation(_wg);
                if (screen != null) Place(__instance, _wg, screen);
                else if (_wg.HasStackPanelWindows() && __instance.playerUI.windowManager.IsWindowOpen("backpack")) Fit(__instance);
            }
            catch (System.Exception e)
            {
                Log.Warning("[MothUI] menu layout (" + _wg.Id + "): " + e.Message);
            }
        }

        const float DesignWidth = 1456f, ContentHeight = 632f, Frame = 96f + 96f + 24f, Side = 40f;
        static readonly Vector2i Away = new Vector2i(-20000, 0);

        static void Place(XUi xui, XUiWindowGroup wg, Screen place)
        {
            Vector2i screen = xui.GetXUiScreenSize();
            float fit = Mathf.Min((screen.x - 2f * Side) / DesignWidth, (screen.y - Frame) / ContentHeight);
            xui.stackPanelRoot.localPosition = Vector3.zero;
            foreach (XUi.StackPanel panel in xui.StackPanels.list) panel.Transform.localPosition = Vector3.zero;
            float reach = 0f;
            float top = float.MinValue, bottom = float.MaxValue;
            var placed = new List<KeyValuePair<XUiV_Window, Vector2i>>();
            int left = int.MaxValue, right = int.MinValue;
            foreach (KeyValuePair<string, Vector2i> kv in place.Places)
            {
                XUiV_Window w = Find(xui, wg, kv.Key);
                if (w == null || place.Hidden.Contains(kv.Key)) continue;
                Vector2i at = place.RightEdge.Contains(kv.Key) ? new Vector2i(kv.Value.x - w.Size.x, kv.Value.y) : kv.Value;
                placed.Add(new KeyValuePair<XUiV_Window, Vector2i>(w, at));
                left = Mathf.Min(left, at.x);
                right = Mathf.Max(right, at.x + Mathf.RoundToInt(w.Size.x * Grown(place, w)));
            }
            int shift = place.Centre && placed.Count > 0 ? -(left + right) / 2 : 0;
            foreach (KeyValuePair<XUiV_Window, Vector2i> kv in placed)
            {
                var at = new Vector2i(kv.Value.x + shift, kv.Value.y);
                float grown = Grown(place, kv.Key);
                Put(kv.Key, at, grown);
                reach = Mathf.Max(reach, Mathf.Max(-at.x, at.x + kv.Key.Size.x * grown));
                top = Mathf.Max(top, at.y);
                bottom = Mathf.Min(bottom, at.y - kv.Key.Size.y);
            }
            foreach (string name in place.Hidden)
            {
                XUiV_Window w = Find(xui, wg, name);
                if (w != null) Put(w, Away);
            }

            float scale = fit * place.Scale;
            if (reach > 0f) scale = Mathf.Min(scale, (screen.x / 2f - Edge) / reach);

            float tall = top - bottom, room = screen.y - Frame;
            if (placed.Count > 0 && tall * scale > room * 1.03f)
            {
                scale = room / tall;
                xui.stackPanelRoot.localPosition = new Vector3(0f, -(top + bottom) / 2f * scale, 0f);
            }
            xui.stackPanelRoot.localScale = Vector3.one * scale;
            foreach (Column column in place.Columns)
            {
                int y = column.Y;
                foreach (string name in column.Windows)
                {
                    XUiV_Window w = Find(xui, wg, name);
                    if (w == null) continue;
                    Put(w, new Vector2i(column.X, y));
                    y -= w.Size.y + column.Gap;
                }
            }
        }

        static XUiV_Window Find(XUi xui, XUiWindowGroup wg, string name)
        {
            foreach (XUiV_Window w in wg.Windows)
                if (w.ID == name) return w.UiTransform != null ? w : null;
            XUiV_Window shared = xui.GetWindow(name);
            return shared?.UiTransform != null && shared.Controller?.WindowGroup?.Id == "backpack" ? shared : null;
        }

        static float Grown(Screen place, XUiV_Window w) => place.Grown.Contains(w.ID) ? Config.TextScale : 1f;

        static void Put(XUiV_Window w, Vector2i at, float scale = 1f)
        {
            if (w.Position != at) w.Position = at;
            w.UiTransform.localPosition = new Vector3(at.x, at.y, w.UiTransform.localPosition.z);
            if (Mathf.Abs(w.UiTransform.localScale.x - scale) > 0.001f) w.UiTransform.localScale = new Vector3(scale, scale, 1f);
        }

        static void Fit(XUi xui)
        {
            int tallest = 0;
            foreach (XUi.StackPanel panel in xui.StackPanels.list) tallest = Mathf.Max(tallest, panel.Size.y);
            if (tallest <= 0) return;
            float screen = xui.GetXUiScreenSize().y;
            Vector3 root = xui.stackPanelRoot.localPosition;
            float scale = xui.stackPanelRoot.localScale.x;
            float top = Mathf.Min(root.y, screen / 2f - Edge);
            float room = top + screen / 2f - Bottom;
            if (tallest * scale <= room && root.y <= top) return;
            float fit = Mathf.Min(scale, room / tallest);
            float width = 0f;
            foreach (XUi.StackPanel panel in xui.StackPanels.list) width = Mathf.Max(width, panel.Transform.localPosition.x + panel.Size.x);
            xui.stackPanelRoot.localScale = Vector3.one * fit;
            xui.stackPanelRoot.localPosition = new Vector3(-fit * width / 2f, top, 0f);
        }
    }

    public class XUiC_PageTitle : XUiController
    {
        string _id, _title = "";

        public override void Update(float _dt)
        {
            base.Update(_dt);
            XUiC_WindowSelector selector = xui.FindWindowGroupByName("windowpaging")?.GetChildByType<XUiC_WindowSelector>();
            string id = selector?.SelectedButton?.ViewComponent?.ID ?? "";

            if (selector != null && selector.buttonsByName.TryGetValue("Quests", out XUiC_ButtonSelectable journal))
            {
                bool lit = id == "Quests" || id == "Challenges";
                if (journal.IsSelected != lit) journal.IsSelected = lit;
            }
            if (id != _id)
            {
                _id = id;
                string key = GearCrafting.Active && id == "Crafting" ? "mothuiPageGearCrafting" : "mothuiPage" + id;
                _title = Localization.Exists(key) ? Localization.Get(key) : id;
                IsDirty = true;
            }
            if (IsDirty)
            {
                IsDirty = false;
                RefreshBindings();
            }
        }

        public override bool GetBindingValueInternal(ref string value, string bindingName)
        {
            if (bindingName == "mui_pagetitle")
            {
                value = _title;
                return true;
            }
            return base.GetBindingValueInternal(ref value, bindingName);
        }
    }

    public class XUiC_PageInfo : XUiController
    {
        int _day = -1, _minute = -1, _stage = -1;
        float _next;

        public override void Update(float _dt)
        {
            base.Update(_dt);
            if (Time.unscaledTime >= _next)
            {
                _next = Time.unscaledTime + 0.5f;
                World world = GameManager.Instance?.World;
                if (world != null)
                {
                    int day = GameUtils.WorldTimeToDays(world.worldTime);
                    int minute = GameUtils.WorldTimeToHours(world.worldTime) * 60 + GameUtils.WorldTimeToMinutes(world.worldTime);
                    int stage = xui.playerUI?.entityPlayer?.gameStage ?? 0;
                    if (day != _day || minute != _minute || stage != _stage)
                    {
                        _day = day;
                        _minute = minute;
                        _stage = stage;
                        IsDirty = true;
                    }
                }
            }
            if (IsDirty)
            {
                IsDirty = false;
                RefreshBindings();
            }
        }

        public override bool GetBindingValueInternal(ref string value, string bindingName)
        {
            switch (bindingName)
            {
                case "mui_day": value = _day < 0 ? "" : _day.ToString(); return true;
                case "mui_time": value = _minute < 0 ? "" : (_minute / 60).ToString("00") + ":" + (_minute % 60).ToString("00"); return true;
                case "mui_gamestage": value = _stage > 0 ? string.Format(Localization.Get("mothuiGameStage"), _stage) : ""; return true;
            }
            return base.GetBindingValueInternal(ref value, bindingName);
        }
    }

    public class XUiC_JournalTabs : XUiController
    {
        const string On = "255,255,255,255", Off = "163,169,175,255";
        bool _quests = true;

        public override void Init()
        {
            base.Init();
            Hook("tabQuests", "quests");
            Hook("tabChallenges", "challenges");
        }

        void Hook(string id, string page)
        {
            XUiController tab = GetChildById(id);
            if (tab == null) return;
            tab.OnPress += (_sender, _button) =>
            {
                bool quests = page == "quests";
                if (quests == _quests) return;
                EntityPlayerLocal player = xui.playerUI?.entityPlayer;
                if (player != null) XUiC_WindowSelector.OpenSelectorAndWindow(player, page);
            };
        }

        public override void OnOpen()
        {
            base.OnOpen();
            IsDirty = true;
        }

        public override void Update(float _dt)
        {
            base.Update(_dt);
            bool quests = !xui.playerUI.windowManager.IsWindowOpen("challenges");
            if (quests != _quests)
            {
                _quests = quests;
                IsDirty = true;
            }
            if (IsDirty)
            {
                IsDirty = false;
                RefreshBindings();
            }
        }

        public override bool GetBindingValueInternal(ref string value, string bindingName)
        {
            switch (bindingName)
            {
                case "mui_questsactive": value = _quests.ToString(); return true;
                case "mui_challengesactive": value = (!_quests).ToString(); return true;
                case "mui_questscolor": value = _quests ? On : Off; return true;
                case "mui_challengescolor": value = _quests ? Off : On; return true;
            }
            return base.GetBindingValueInternal(ref value, bindingName);
        }
    }
}
