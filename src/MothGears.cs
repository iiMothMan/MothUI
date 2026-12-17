using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Xml.Linq;
using GearsAPI.Settings;
using GearsAPI.Settings.Global;
using GearsAPI.Settings.World;
using HarmonyLib;

namespace MothUI
{
    public class MothGears : IGearsModApi
    {
        static string _modName = "iiMothMan_MothUI";
        public static string ModName => _modName;
        static IModWorldSettings _world;
        static IGearsMod _mod;
        static readonly Dictionary<string, IGlobalModSetting> _global = new Dictionary<string, IGlobalModSetting>(StringComparer.OrdinalIgnoreCase);

        public void InitMod(IGearsMod modInstance)
        {
            _mod = modInstance;
            if (!string.IsNullOrEmpty(modInstance?.Mod?.Name)) _modName = modInstance.Mod.Name;
        }

        public static bool SetGlobal(string name, string value)
        {
            if (!Config.Set(name, value)) return false;
            try
            {
                if (!_global.TryGetValue(name, out IGlobalModSetting setting)) return true;
                PropertyInfo prop = setting.GetType().GetProperty("SettingValue");
                if (prop == null || !prop.CanWrite) throw new MissingMemberException("SettingValue");
                object v = prop.PropertyType == typeof(string) ? value : Convert.ChangeType(value, prop.PropertyType, CultureInfo.InvariantCulture);

                PropertyInfo picked = setting.GetType().GetProperty("SelectedValue");
                if (picked != null && picked.CanWrite) picked.SetValue(setting, v);
                prop.SetValue(setting, v);
                const BindingFlags any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
                setting.GetType().GetMethod("ApplyCurrentChange", any, null, Type.EmptyTypes, null)?.Invoke(setting, null);
                MethodInfo save = _mod?.GetType().GetMethod("SaveSettings", any, null, Type.EmptyTypes, null);
                if (save == null) throw new MissingMethodException("SaveSettings");
                save.Invoke(_mod, null);
            }
            catch (Exception e)
            {
                Log.Warning("[MothUI] " + name + " is set for now, but Gears could not keep it (" + e.Message + ")");
            }
            return true;
        }

        public void OnGlobalSettingsLoaded(IModGlobalSettings modSettings)
        {
            foreach (IGlobalModSetting setting in modSettings.GetAllGlobalSettings())
            {
                if (setting is IGlobalModSettingsCategory) continue;
                _global[setting.Name] = setting;
                if (Take(setting.Name, setting)) setting.OnSettingApplied += OnApplied;
                else Log.Warning("[MothUI] Gears setting '" + setting.Name + "' has no MothUI setting behind it.");
            }
            SettingsCarry.Apply();
            QuickOptions.Load();
            Log.Out("[MothUI] Gears settings: " + Config.Describe());
            Fonts.Apply();
        }

        public void OnWorldSettingsLoaded(IModWorldSettings worldSettings)
        {
            _world = worldSettings;
            Config.ToolbeltSlots = 10;
            if (ServerSentWithoutUs())
            {
                WorldSettings.Apply("this server's Gears has no MothUI settings - the game's own");
                return;
            }
            foreach (IWorldModSetting setting in worldSettings.GetAllWorldSettings())
            {
                if (setting is IWorldModSettingsCategory) continue;
                Take(setting.Name, setting);
            }
            WorldSettings.Apply("Gears world settings");
        }

        public static void ResetWorld()
        {
            if (_world == null) return;
            try
            {
                foreach (IWorldModSetting setting in _world.GetAllWorldSettings())
                {
                    if (setting is IWorldModSettingsCategory) continue;
                    setting.ResetToDefault();
                    setting.ApplyCurrentChange();
                }
            }
            catch (Exception e)
            {
                Log.Warning("[MothUI] Could not reset the Gears world settings: " + e.Message);
            }
        }

        static bool ServerSentWithoutUs()
        {
            ConnectionManager cm = SingletonMonoBehaviour<ConnectionManager>.Instance;
            if (cm == null || cm.IsServer) return false;
            try
            {
                Type data = AccessTools.TypeByName("Gears.Source.SettingsManager.Data.WorldSettingsStaticData");
                object instance = data?.GetField("Instance", BindingFlags.Public | BindingFlags.Static)?.GetValue(null);
                XmlFile xml = instance?.GetType().GetProperty("WorldSettingsXml")?.GetValue(instance) as XmlFile;
                XElement root = xml?.XmlDoc?.Root;
                if (root == null) return false;
                return !root.Elements("Mod").Any(m => string.Equals((string)m.Attribute("name"), _modName, StringComparison.OrdinalIgnoreCase));
            }
            catch
            {
                return false;
            }
        }

        static void OnApplied(IGlobalModSetting setting)
        {
            int bar = Array.FindIndex(Config.BarColourNames, n => string.Equals(n, setting.Name, StringComparison.OrdinalIgnoreCase));
            UnityEngine.Color was = bar >= 0 ? Config.BarColours[bar] : default;
            if (!Take(setting.Name, setting)) return;

            if (bar >= 0 && Config.Bars != 3 && Config.BarColours[bar] != was) SetGlobal("Bars", "Custom");
            if (string.Equals(setting.Name, "Font", StringComparison.OrdinalIgnoreCase)) Fonts.Apply();
            else if (string.Equals(setting.Name, "SharpText", StringComparison.OrdinalIgnoreCase)) SharpText.RefreshAll();
            else if (string.Equals(setting.Name, "TextOutline", StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(setting.Name, "HighContrast", StringComparison.OrdinalIgnoreCase)) SharpText.Reapply();
        }

        static bool Take(string name, object setting)
        {
            object value = setting.GetType().GetProperty("SettingValue")?.GetValue(setting);
            if (value == null) return false;
            string text = value is UnityEngine.Color c ? Rgb(c)
                        : value is IFormattable f ? f.ToString(null, CultureInfo.InvariantCulture) : value.ToString();
            return Config.Set(name, text);
        }

        static string Rgb(UnityEngine.Color c)
        {
            UnityEngine.Color32 b = c;
            return b.r + "," + b.g + "," + b.b;
        }
    }
}

namespace MothUI
{
    using System.Collections;
    using UnityEngine;

    internal static class GearsLink
    {
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        static string _select = "";

        public static bool Open(XUi xui, string returnTo, string selectMod = null)
        {
            _select = selectMod ?? MothGears.ModName;
            Type window = AccessTools.TypeByName("Gears.UI.XUiC_ModsWindow");
            MethodInfo open = window?.GetMethod("OpenModsWindow", BindingFlags.Static | BindingFlags.Public);
            if (open == null) return false;
            try
            {
                open.Invoke(null, new object[] { xui, returnTo });
            }
            catch (Exception e)
            {
                Log.Warning("[MothUI] Gears' mods page did not open: " + (e.InnerException ?? e).Message);
                return false;
            }

            ThreadManager.StartCoroutine(SelectSoon());
            return true;
        }

        static System.Collections.IEnumerator SelectSoon()
        {
            yield return null;
            yield return null;
            Select();
        }

        static void Select()
        {
            try
            {
                Type window = AccessTools.TypeByName("Gears.UI.XUiC_ModsWindow");
                object instance = window?.GetField("instance", Any)?.GetValue(null);
                object list = instance?.GetType().GetField("modList", Any)?.GetValue(instance);
                if (!(list?.GetType().GetField("filteredEntries", Any)?.GetValue(list) is IList entries)) return;
                for (int i = 0; i < entries.Count; i++)
                {
                    object mod = entries[i]?.GetType().GetMethod("GetMod", Any)?.Invoke(entries[i], null);
                    object info = mod?.GetType().GetProperty("Mod", Any)?.GetValue(mod);
                    string name = info?.GetType().GetProperty("Name", Any)?.GetValue(info) as string;
                    if (!string.Equals(name, _select, StringComparison.OrdinalIgnoreCase)) continue;
                    list.GetType().GetProperty("SelectedEntryIndex", Any)?.SetValue(list, i);
                    return;
                }
            }
            catch (Exception e)
            {
                Log.Warning("[MothUI] could not pick MothUI on Gears' mods page: " + e.Message);
            }
        }

        public static void Rebuild()
        {
            Type window = AccessTools.TypeByName("Gears.UI.XUiC_ModsWindow");
            if (!(window?.GetField("instance", Any)?.GetValue(null) is XUiController page)) return;
            XUi opening = window.GetField("openingXui", Any)?.GetValue(page) as XUi;
            string back = window.GetField("windowToOpen", Any)?.GetValue(page) as string;
            string id = window.GetField("ID", Any)?.GetValue(null) as string;
            string picked = Picked(page);
            LocalPlayerUI ui = page.xui?.playerUI;
            if (ui == null || string.IsNullOrEmpty(id)) return;
            ThreadManager.StartCoroutine(RebuildCo(ui, id, opening ?? page.xui, back, picked));
        }

        static System.Collections.IEnumerator RebuildCo(LocalPlayerUI ui, string id, XUi opening, string back, string picked)
        {
            yield return null;
            try
            {
                ui.windowManager.Close(id);
                if (!XUi.ReloadWindow(ui, id)) Log.Warning("[MothUI] the Mods page could not be rebuilt");
            }
            catch (Exception e)
            {
                Log.Warning("[MothUI] the Mods page could not be rebuilt: " + e.Message);
            }
            yield return null;

            try
            {
                if (!string.IsNullOrEmpty(back) && opening?.playerUI?.windowManager is GUIWindowManager wm && wm.IsWindowOpen(back))
                    wm.Close(back);
            }
            catch (Exception e)
            {
                Log.Warning("[MothUI] the Mods page: could not close " + back + " (" + e.Message + ")");
            }
            if (!Open(opening, back, picked)) Log.Warning("[MothUI] the Mods page did not open again");
        }

        static string Picked(XUiController page)
        {
            try
            {
                object list = page.GetType().GetField("modList", Any)?.GetValue(page);
                object entry = list?.GetType().GetProperty("SelectedEntryData", Any)?.GetValue(list);
                object mod = entry?.GetType().GetMethod("GetMod", Any)?.Invoke(entry, null);
                object info = mod?.GetType().GetProperty("Mod", Any)?.GetValue(mod);
                return info?.GetType().GetProperty("Name", Any)?.GetValue(info) as string;
            }
            catch (Exception)
            {
                return null;
            }
        }
    }
}
