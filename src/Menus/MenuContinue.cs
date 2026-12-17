using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Platform;
using UnityEngine;

namespace MothUI
{
    [HarmonyPatch(typeof(XUiC_MainMenu), nameof(XUiC_MainMenu.Open))]
    public static class SkipNews
    {
        public static void Prefix()
        {
            if (Config.SkipNews) XUiC_MainMenu.shownNewsScreenOnce = true;
        }
    }

    public class XUiC_MenuContinue : XUiController
    {
        SaveInfoProvider.SaveEntryInfo _save;
        string _when = "", _level = "", _version = "", _mods = "", _mods2 = "", _modsColor = "95,191,107,255", _day = "", _sub = "";
        bool _pressContinue;
        XUiV_Window _news;
        static string _dayKey, _dayText = "";

        public override bool ParseAttribute(string _name, string _value)
        {
            if (_name == "press")
            {
                _pressContinue = _value == "continue";
                return true;
            }
            return base.ParseAttribute(_name, _value);
        }

        public override void Init()
        {
            base.Init();
            if (_pressContinue) OnPress += (_s, _b) => ContinueLast();
            if (GetChildById("btnContinue") is XUiController go) go.OnPress += (_s, _b) => ContinueLast();
            if (GetChildById("btnNewGame") is XUiController fresh) fresh.OnPress += (_s, _b) => OpenPlay("newGame");
            if (GetChildById("btnOtherWorlds") is XUiController other) other.OnPress += (_s, _b) => OpenPlay("continueGame");
            if (GetChildById("btnModList") is XUiController list) list.OnPress += (_s, _b) => GearsLink.Open(xui, XUiC_MainMenu.ID, "");
        }

        public override void OnOpen()
        {
            base.OnOpen();
            Read();
            IsDirty = true;
            Fit();
        }

        const float DesktopWidth = 2290f, ChipSize = 0.5f, CardSize = 0.6f;
        Vector2i? _authored;

        void Fit()
        {
            if (!(ViewComponent is XUiV_Window w) || w.UiTransform == null) return;
            if (_authored == null) _authored = w.Position;
            float s = Mathf.Clamp(xui.GetXUiScreenSize().x / DesktopWidth, 0.6f, 1f) * (w.ID == "MothUIContinue" ? CardSize : ChipSize);
            Vector2i at = _authored.Value, size = w.Size;
            bool bottom = (w.Anchor ?? "").IndexOf("Bottom", StringComparison.OrdinalIgnoreCase) >= 0;
            var pos = new Vector2i(Mathf.RoundToInt(at.x + size.x * (1f - s)), bottom ? Mathf.RoundToInt(at.y - size.y * (1f - s)) : at.y);
            if (w.Position != pos) w.Position = pos;
            w.UiTransform.localPosition = new Vector3(pos.x, pos.y, w.UiTransform.localPosition.z);
            if (Mathf.Abs(w.UiTransform.localScale.x - s) < 0.001f) return;
            w.UiTransform.localScale = new Vector3(s, s, 1f);
            if (w.ID == "MothUIModChip")
            {
                if (_news == null) _news = xui.GetWindow("mainMenuNews");
                if (_news != null) _news.Position = new Vector2i(_news.Position.x, Mathf.RoundToInt(at.y - size.y * s) - 23);
            }
        }

        public override void Update(float _dt)
        {
            base.Update(_dt);
            Fit();
            News();
            if (!IsDirty) return;
            IsDirty = false;
            RefreshBindings();
        }

        void News()
        {
            if (_news == null) _news = xui.GetWindow("mainMenuNews");
            if (_news != null && _news.IsVisible != Config.MenuNews) _news.IsVisible = Config.MenuNews;
        }

        void Read()
        {
            try
            {
                _save = SaveInfoProvider.Instance.SaveEntryInfos.OrderByDescending(s => s.LastSaved).FirstOrDefault();
            }
            catch (Exception e)
            {
                Log.Warning("[MothUI] Continue card: " + e.Message);
                _save = null;
            }
            if (_save != null)
            {
                DateTime t = _save.LastSaved.ToLocalTime();
                DateTime today = DateTime.Now.Date;
                _when = t.Date == today ? string.Format(Localization.Get("mothuiMenuSavedToday"), t.ToString("HH:mm"))
                      : t.Date == today.AddDays(-1) ? Localization.Get("mothuiMenuSavedYesterday")
                      : string.Format(Localization.Get("mothuiMenuSavedOn"), t.ToString("d MMM yyyy"));
                int level = _save.PlayerEntryInfos.Count > 0 ? _save.PlayerEntryInfos.Max(p => p.PlayerLevel) : 0;
                _level = level > 0 ? level.ToString() : "-";
                _version = _save.Version?.LongStringNoBuild ?? "-";
                _day = Day(_save);
                string world = _save.WorldEntry?.Name ?? "";
                _sub = _day.Length > 0 ? world + "  ·  " + string.Format(Localization.Get("mothuiMenuDayTime"), _day.Split(' ')[0], _day.Split(' ').Last()) : world;
            }
            int mods = ModManager.GetLoadedMods().Count;
            int missed = ModCompat.MissedMods;
            _mods = missed == 0 ? string.Format(Localization.Get("mothuiMenuModsOk"), mods)
                                : string.Format(Localization.Get("mothuiMenuModsMissedShort"), mods, missed);
            string mine = ModManager.GetMod(MothGears.ModName)?.Version?.ToString() ?? "";
            _mods2 = missed == 0 ? string.Format(Localization.Get("mothuiMenuModsLine2Ok"), mine)
                                 : string.Format(Localization.Get("mothuiMenuModsLine2"), mine, missed);
            _modsColor = missed == 0 ? "95,191,107,255" : "224,176,74,255";
        }

        static string Day(SaveInfoProvider.SaveEntryInfo save)
        {
            string key = save.SaveDir + "|" + save.LastSaved.Ticks;
            if (key == _dayKey) return _dayText;
            _dayKey = key;
            _dayText = "";
            try
            {
                string header = System.IO.Path.Combine(save.SaveDir, "main.ttw");
                if (!SdFile.Exists(header)) return _dayText;
                var state = new WorldState();
                if (!state.SaveLoad(header, true, false, false)) return _dayText;
                ulong t = state.worldTime;
                _dayText = GameUtils.WorldTimeToDays(t) + " " + GameUtils.WorldTimeToHours(t).ToString("00") + ":" + GameUtils.WorldTimeToMinutes(t).ToString("00");
            }
            catch (Exception e)
            {
                Log.Warning("[MothUI] Continue card: the save's day: " + e.Message);
            }
            return _dayText;
        }

        bool OpenPlay(string page)
        {
            if (!GameManager.HasAcceptedLatestEula())
            {
                XUiC_EulaWindow.Open(xui);
                return false;
            }
            xui.GetChildByType<XUiC_PlayGameMenu>()?.SetWindow(page);
            xui.playerUI.windowManager.Open(XUiC_PlayGameMenu.ID, _bModal: true);
            return true;
        }

        void ContinueLast()
        {
            SaveInfoProvider.SaveEntryInfo save = _save;
            var before = new HashSet<XUiV_Window>(xui.windows.Where(w => w != null && w.IsOpen));
            if (!OpenPlay("continueGame") || save?.WorldEntry == null) return;
            List<XUiV_Window> pages = xui.windows.Where(w => w != null && w.IsOpen && !before.Contains(w)).ToList();
            foreach (XUiV_Window w in pages) w.ForceVisible(0f);
            before.UnionWith(pages);
            ThreadManager.StartCoroutine(StartWhenReady(xui, save.WorldEntry.Name, save.Name, save.StorageType, pages, before));
        }

        static IEnumerator StartWhenReady(XUi ui, string world, string name, UserDataStorageType storage, List<XUiV_Window> pages, HashSet<XUiV_Window> known)
        {
            try
            {
                float until = Time.unscaledTime + 3f;
                XUiC_ContinueGame page = null;
                while (Time.unscaledTime < until)
                {
                    page = ui.FindWindowGroupByName(XUiC_ContinueGame.ID)?.GetChildByType<XUiC_ContinueGame>();
                    if (page != null && page.IsOpen && page.savesList != null && page.savesList.EntryCount > 0) break;
                    page = null;
                    yield return null;
                }
                if (page == null) yield break;
                yield return null;
                if (!page.savesList.TrySelectEntry(world, name, storage)) yield break;
                yield return null;
                if (!page.IsOpen || page.BtnStart == null || !page.BtnStart.ViewComponent.Enabled) yield break;
                page.BtnStart_OnPressed(page, -1);

                until = Time.unscaledTime + 1f;
                while (page.IsOpen && Time.unscaledTime < until && !ui.windows.Any(w => w != null && w.IsOpen && !known.Contains(w)))
                    yield return null;
            }
            finally
            {
                foreach (XUiV_Window w in pages)
                    if (w != null && w.IsOpen) w.ForceVisible(1f);
            }
        }

        public override bool GetBindingValueInternal(ref string value, string bindingName)
        {
            switch (bindingName)
            {
                case "mui_hassave": value = (_save != null).ToString(); return true;
                case "mui_nosave": value = (_save == null).ToString(); return true;
                case "mui_cworld": value = _save?.WorldEntry?.Name ?? ""; return true;
                case "mui_csave": value = _save?.Name ?? ""; return true;
                case "mui_cwhen": value = _when; return true;
                case "mui_clevel": value = _level; return true;
                case "mui_cmode": value = _version; return true;
                case "mui_cmods": value = _mods; return true;
                case "mui_cmods2": value = _mods2; return true;
                case "mui_cmodscolor": value = _modsColor; return true;
                case "mui_cday": value = _day.Length > 0 ? _day.Replace(" ", "  ·  ") : "-"; return true;
                case "mui_csub": value = _sub; return true;
                case "mui_hasgears": value = (ModManager.GetMod("Gears") != null).ToString(); return true;
            }
            return base.GetBindingValueInternal(ref value, bindingName);
        }
    }

    [HarmonyPatch(typeof(XUiC_MainMenuButtons), nameof(XUiC_MainMenuButtons.Init))]
    public static class MenuNewGame
    {
        static void Postfix(XUiC_MainMenuButtons __instance)
        {
            if (__instance.TryGetChildByIdAndType<XUiC_Button>("btnMothNew", out XUiC_Button b))
                b.OnPress += (_s, _m) => __instance.TryGoToPlayGameWindow(XUiC_NewGame.ID);
        }
    }
}
