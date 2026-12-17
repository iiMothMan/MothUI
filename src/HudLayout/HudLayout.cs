using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using HarmonyLib;
using Newtonsoft.Json;
using UnityEngine;

namespace MothUI
{
    internal static class HudLayout
    {
        public const float MinScale = 0.6f, MaxScale = 1.6f;
        public const string XpLineWindow = "MothUIXpLine";
        public const float GhostAlpha = 0.3f;

        public struct Entry
        {
            public float X, Y, Scale;
            public bool Hidden;

            public int Style;
            public static readonly Entry Default = new Entry { Scale = 1f };
            public bool IsDefault => X == 0f && Y == 0f && Mathf.Approximately(Scale, 1f) && !Hidden && Style == 0;
        }

        [Serializable]
        public class FileEntry
        {
            public string id;
            public float x, y, scale = 1f;
            public bool hidden;
            public int style;

            [JsonProperty(NullValueHandling = NullValueHandling.Ignore)] public float? bx, by;
            [JsonProperty(NullValueHandling = NullValueHandling.Ignore)] public string anchor;

            [JsonProperty(NullValueHandling = NullValueHandling.Ignore)] public string value;
        }

        [Serializable]
        public class FileData
        {
            public int version = 2;
            public string preset = "Default";
            public bool changed;
            public string mothui = "";
            public bool options;
            public List<FileEntry> pieces = new List<FileEntry>();
        }

        public struct Base
        {
            public float X, Y;
            public string Anchor;
        }

        static readonly Dictionary<string, Entry> _entries = new Dictionary<string, Entry>();
        static readonly Dictionary<string, Base> _base = new Dictionary<string, Base>();
        static readonly Dictionary<string, Base> _pending = new Dictionary<string, Base>();
        static readonly Dictionary<string, HudPiece> _byWindow = new Dictionary<string, HudPiece>();
        static readonly List<XUiV_Window> _windows = new List<XUiV_Window>();
        static XUi _xui;
        static int _hidden;

        public static string Preset = "Default";
        public static bool Changed;

        public static int Edits;

        public static string ModVersion = "";

        static readonly string[] BuiltIn = { "Default", "Compact", "Minimal", "Custom" };
        public static bool IsBuiltIn(string name) => Array.IndexOf(BuiltIn, name) >= 0;

        public static void MarkChanged()
        {
            if (IsBuiltIn(Preset)) Preset = "Custom";
            else Changed = true;
        }

        public static bool Editing;

        public static bool Peek;

        public static bool MenuOpen;

        public static bool BeltInMenu;

        const float Footer = 96f, FooterSide = 57f + 300f + 16f, BeltCell = 72f, BeltGap = 6f, BeltHeight = 66f;

        public static bool Paused;

        static string FilePath => Path.Combine(Path.Combine(GameIO.GetUserGameDataDir(), "MothUI"), "layout.json");

        public static void Init()
        {
            foreach (HudPiece p in HudPieces.All)
                foreach (string w in p.Windows)
                    _byWindow[w] = p;
            Load();
            ModEvents.GameUpdate.RegisterHandler(OnGameUpdate);
            ModEvents.WorldShuttingDown.RegisterHandler((ref ModEvents.SWorldShuttingDownData _) => { _xui = null; _windows.Clear(); });
        }

        public static void Added(HudPiece p)
        {
            foreach (string w in p.Windows) _byWindow[w] = p;
            _xui = null;
        }

        public static Entry Get(string id) => _entries.TryGetValue(id, out Entry e) ? e : Entry.Default;

        public static bool Separate(HudPiece p) => p.Host != null && (Get(p.Id).Style & 0xFF) == 1;

        public static bool Attached(HudPiece p) => p.Host != null && (Get(p.Id).Style & 0xFF) != 1;

        public static bool OwnPiece(HudPiece p) => (p.Host == null || Separate(p)) && !Groups.Grouped(p);

        public static List<string> WindowsOf(HudPiece p)
        {
            if (_windowsOfEdits != Edits || _windowsOfAll != HudPieces.All)
            {
                _windowsOf.Clear();
                _windowsOfEdits = Edits;
                _windowsOfAll = HudPieces.All;
            }
            if (!_windowsOf.TryGetValue(p.Id, out List<string> list)) _windowsOf[p.Id] = list = Gather(p);
            return list;
        }

        static readonly Dictionary<string, List<string>> _windowsOf = new Dictionary<string, List<string>>();
        static int _windowsOfEdits = -1;
        static HudPiece[] _windowsOfAll;

        static List<string> Gather(HudPiece p)
        {
            var list = new List<string>(p.Windows);
            if (p.IsGroup)
            {
                foreach (HudPiece m in Groups.Members(Groups.SlotOf(p))) list.AddRange(m.Windows);
                return list;
            }
            if (p.Host == null)
                foreach (HudPiece q in HudPieces.All)
                    if (q.Host == p.Id && q.Follows && !Separate(q)) list.AddRange(q.Windows);
            return list;
        }

        public static void Detach(HudPiece q, XUi xui)
        {
            HudPiece host = DrawnHost(q);
            XUiV_Window w = xui?.GetWindow(q.Windows[0]);
            if (host == null || w == null) return;
            Entry he = Get(host.Id), qe = Get(q.Id);
            Vector2 pivot = Pivot(host, xui);
            var at = new Vector2(w.PaddedPosition.x, w.PaddedPosition.y);
            Vector2 off = (pivot - at) * (1f - he.Scale) + new Vector2(he.X, he.Y);
            Set(q.Id, new Entry { X = Mathf.Round(off.x), Y = Mathf.Round(off.y), Scale = he.Scale, Hidden = qe.Hidden, Style = 1 });
        }

        public static HudPiece DrawnHost(HudPiece q)
        {
            HudPiece host = HudPieces.Of(q.Host);
            while (host != null && host.Follows && Attached(host)) host = HudPieces.Of(host.Host);
            return host;
        }

        public static void Attach(HudPiece q) => Set(q.Id, new Entry { Scale = 1f, Hidden = Get(q.Id).Hidden });

        public static void Set(string id, Entry e)
        {
            Entry old = Get(id);
            Edits++;
            if (e.IsDefault) _entries.Remove(id);
            else _entries[id] = e;
            if (WidgetOptions.Is(id))
            {
                WidgetOptions.ApplyOne(id);
                return;
            }
            Recount();
            if ((old.Hidden && !e.Hidden) || old.Style != e.Style) ShowAgain(id);
            ApplyAll();
        }

        public static Dictionary<string, Entry> Snapshot() => new Dictionary<string, Entry>(_entries);

        public static void Restore(Dictionary<string, Entry> snapshot, string preset, Dictionary<string, Base> bases = null)
        {
            var before = Snapshot();
            Edits++;
            _entries.Clear();
            foreach (string id in new List<string>(_pending.Keys))
                if (!snapshot.ContainsKey(id)) _pending.Remove(id);
            foreach (KeyValuePair<string, Entry> kv in snapshot)
            {
                Entry e = kv.Value;
                if (bases != null && !PlacedLive.Contains(kv.Key) && bases.TryGetValue(kv.Key, out Base was))
                {
                    if (!_base.TryGetValue(kv.Key, out Base now)) _pending[kv.Key] = was;
                    else if (HudPieces.Of(kv.Key) is HudPiece p) Rebase(p, ref e, was, now, _xui);
                }
                _entries[kv.Key] = e;
            }
            Preset = preset;
            Changed = false;
            Recount();

            var ids = new HashSet<string>(before.Keys);
            ids.UnionWith(_entries.Keys);
            foreach (string id in ids)
            {
                Entry was = before.TryGetValue(id, out Entry b) ? b : Entry.Default, now = Get(id);
                if (((was.Hidden && !now.Hidden) || was.Style != now.Style) && !WidgetOptions.Is(id)) ShowAgain(id);
            }
            WidgetOptions.ApplyAll();
            ApplyAll();
        }

        static void Recount()
        {
            _hidden = 0;
            foreach (Entry e in _entries.Values)
                if (e.Hidden) _hidden++;
        }

        static void ShowAgain(string id)
        {
            HudPiece p = HudPieces.Of(id);
            if (_xui == null || p == null) return;
            foreach (string name in WindowsOf(p))
            {
                XUiV_Window w = _xui.GetWindow(name);
                if (w != null && w.IsOpen) w.targetAlpha = 1f;
            }
        }

        public static bool HiddenAlpha(XUiV_Window w, out float alpha)
        {
            alpha = 1f;
            if (w.ID == null || !_byWindow.TryGetValue(w.ID, out HudPiece p)) return false;
            if (Attached(p))
            {
                if (!p.Follows || Get(p.Id).Hidden)
                {
                    alpha = !p.Follows ? 0f : Editing && !Peek ? GhostAlpha : 0f;
                    return true;
                }
                p = HudPieces.Of(p.Host) ?? p;
            }
            if (Groups.Grouped(p)) p = Groups.Slot(Groups.GroupOf(p)) ?? p;
            if (p.Id == "xp" && (w.ID == XpLineWindow) != (Get("xp").Style == 1))
            {
                alpha = 0f;
                return true;
            }
            if (_hidden == 0 && !MenuOpen && !Paused) return false;
            if (Paused || (MenuOpen && (p.Id != "toolbelt" || !BeltInMenu)))
            {
                alpha = 0f;
                return true;
            }
            if (!Get(p.Id).Hidden) return false;
            alpha = Editing && !Peek ? GhostAlpha : 0f;
            return true;
        }

        static void OnGameUpdate(ref ModEvents.SGameUpdateData data)
        {
            try
            {
                LocalPlayerUI ui = LocalPlayerUI.GetUIForPrimaryPlayer();
                if (ui?.xui == null || !ui.xui.IsReady) return;
                if (ui.xui != _xui || Stale()) Resolve(ui.xui);
                bool bag = ui.windowManager.IsWindowOpen("backpack");
                bool menu = ui.windowManager.IsWindowOpen("windowpaging") || bag;
                bool belt = bag;
                bool paused = !Editing && (XUi.InGameMenuOpen || ui.windowManager.IsWindowOpen("ingameMenu") ||
                                           (GameManager.Instance != null && GameManager.Instance.IsPaused()));
                if (menu != MenuOpen || paused != Paused || belt != BeltInMenu)
                {
                    bool back = (MenuOpen || Paused) && !menu && !paused;
                    bool beltBack = belt && !BeltInMenu && menu && !paused;
                    MenuOpen = menu;
                    Paused = paused;
                    BeltInMenu = belt;
                    foreach (XUiV_Window w in _windows)
                    {
                        if (w.IsOpen && (back || (beltBack && w.ID == "windowToolbelt"))) w.targetAlpha = 1f;
                        ApplyWindow(w);
                    }
                }
                foreach (XUiV_Window w in _windows) ApplyWindow(w);
                Groups.Apply(ui.xui);
                HostLabels();
            }
            catch (Exception e)
            {
                Log.Warning("[MothUI] HUD layout: " + e.Message);
                _xui = null;
            }
        }

        static readonly List<KeyValuePair<XUiView, HudPiece>> _labels = new List<KeyValuePair<XUiView, HudPiece>>();

        static void HostLabels()
        {
            foreach (KeyValuePair<XUiView, HudPiece> kv in _labels)
            {
                bool show = Attached(kv.Value) && !Get(kv.Value.Id).Hidden;
                if (kv.Key.IsVisible != show) kv.Key.IsVisible = show;
            }

            if (_time?.UiTransform != null && _temp != null)
            {
                bool temp = _temp.IsVisible && !(_temp is XUiV_Label l && string.IsNullOrEmpty(l.Text));
                Place(_time, temp ? TimeOverTemp : TimeAlone);
                Place(_temp, TempUnderTime);
                Place(_day, DayNumber);
            }
        }

        const float TimeAlone = -9.5f, TimeOverTemp = -2.5f, TempUnderTime = -26.5f, DayNumber = -8.5f;
        static XUiView _time, _temp, _day;

        static void Place(XUiView v, float y)
        {
            if (v?.UiTransform == null) return;
            int whole = Mathf.CeilToInt(y);
            if (v.Position.y != whole) v.Position = new Vector2i(v.Position.x, whole);
            Vector3 p = v.UiTransform.localPosition;
            if (p.y != y) v.UiTransform.localPosition = new Vector3(p.x, y, p.z);
        }

        static void Resolve(XUi xui)
        {
            ModWidgets.Ensure(xui);
            _xui = xui;
            Measure(xui);
            _labels.Clear();
            foreach (HudPiece q in HudPieces.All)
            {
                if (q.Host == null || q.HostLabels.Length == 0) continue;
                XUiController host = xui.GetWindow(HudPieces.Of(q.Host).Windows[0])?.Controller;
                foreach (string id in q.HostLabels)
                    if (host?.GetChildById(id)?.ViewComponent is XUiView v) _labels.Add(new KeyValuePair<XUiView, HudPiece>(v, q));
            }
            XUiController compass = xui.GetWindow("windowCompass")?.Controller;
            _time = compass?.GetChildById("mui_time")?.ViewComponent;
            _temp = compass?.GetChildById("mui_temp")?.ViewComponent;
            _day = compass?.GetChildById("mui_day")?.ViewComponent;
            _windows.Clear();
            foreach (string name in _byWindow.Keys)
            {
                XUiV_Window w = xui.GetWindow(name);
                if (w != null) _windows.Add(w);
            }
        }

        static bool Stale()
        {
            foreach (XUiV_Window w in _windows)
                if (w.UiTransform == null) return true;
            return false;
        }

        static readonly HashSet<string> PlacedLive = new HashSet<string> { "toolbelt", "messages" };

        static void Measure(XUi xui)
        {
            int moved = 0;
            foreach (HudPiece p in HudPieces.All)
            {
                if (PlacedLive.Contains(p.Id))
                {
                    _pending.Remove(p.Id);
                    continue;
                }
                XUiV_Window w = xui.GetWindow(p.Windows[0]);
                if (w == null) continue;
                var now = new Base { X = w.PaddedPosition.x, Y = w.PaddedPosition.y, Anchor = w.Anchor };
                _base[p.Id] = now;
                if (!_pending.TryGetValue(p.Id, out Base was)) continue;
                _pending.Remove(p.Id);
                if (_entries.TryGetValue(p.Id, out Entry e) && Rebase(p, ref e, was, now, xui))
                {
                    _entries[p.Id] = e;
                    moved++;
                }
            }
            if (moved == 0) return;
            Log.Out("[MothUI] " + moved + " HUD widget(s) moved by default in this version: your places kept");
            Save();
        }

        static bool Rebase(HudPiece p, ref Entry e, Base was, Base now, XUi xui)
        {
            if (WidgetOptions.Is(p.Id) || (e.X == 0f && e.Y == 0f)) return false;
            if (p.Host != null && (e.Style & 0xFF) != 1) return false;
            if ((p.Host != null || p.CanCombine) && (e.Style & 0xFF) == 1 && ((e.Style >> 8) & 0xFF) != 0) return false;
            var from = new Vector2(was.X, was.Y);
            if (xui != null && AnchorCode(was.Anchor) != 0 && AnchorCode(was.Anchor) != AnchorCode(now.Anchor))
                from += AnchorPoint(was.Anchor, xui) - AnchorPoint(now.Anchor, xui);
            Vector2 d = from - new Vector2(now.X, now.Y);
            if (Mathf.Abs(d.x) < 0.5f && Mathf.Abs(d.y) < 0.5f) return false;
            e.X = Mathf.Round(e.X + d.x);
            e.Y = Mathf.Round(e.Y + d.y);
            return true;
        }

        static int AnchorCode(string anchor)
        {
            if (string.IsNullOrEmpty(anchor)) return 0;
            string a = anchor.ToLowerInvariant();
            int h = a.Contains("left") ? 0 : a.Contains("right") ? 2 : 1, v = a.Contains("top") ? 0 : a.Contains("bottom") ? 2 : 1;
            return 1 + h + 3 * v;
        }

        static string AnchorName(int code)
        {
            if (code < 1 || code > 9) return null;
            string[] h = { "Left", "Center", "Right" }, v = { "Top", "Center", "Bottom" };
            return h[(code - 1) % 3] + v[(code - 1) / 3];
        }

        static Vector2 AnchorPoint(string anchor, XUi xui)
        {
            int code = AnchorCode(anchor);
            if (code == 0) return Vector2.zero;
            Vector2i s = xui.GetXUiScreenSize();
            return new Vector2(((code - 1) % 3 - 1) * s.x / 2f, (1 - (code - 1) / 3) * s.y / 2f);
        }

        static bool BaseOf(string id, out Base b) => _base.TryGetValue(id, out b) || _pending.TryGetValue(id, out b);

        static void ApplyAll()
        {
            foreach (XUiV_Window w in _windows) ApplyWindow(w);
        }

        public static Vector2 Pivot(HudPiece p, XUi xui)
        {
            float x = float.MaxValue, y = float.MinValue;
            foreach (string name in p.IsGroup ? new List<string>(p.Windows) : WindowsOf(p))
            {
                XUiV_Window w = xui.GetWindow(name);
                if (w == null) continue;
                Vector2i at = w.PaddedPosition;
                x = Mathf.Min(x, at.x);
                y = Mathf.Max(y, at.y);
            }
            return x == float.MaxValue ? Vector2.zero : new Vector2(x, y);
        }

        public static void ApplyWindow(XUiV_Window w)
        {
            if (w?.UiTransform == null || w.ID == null || !_byWindow.TryGetValue(w.ID, out HudPiece p)) return;
            if (Groups.PlaceAgain(w, p)) return;
            if (Attached(p))
            {
                if (!p.Follows) return;
                p = HudPieces.Of(p.Host) ?? p;
            }
            if (MenuOpen && !Editing && w.ID == "windowToolbelt")
            {
                InFooter(w);
                return;
            }
            Entry e = Get(p.Id);
            if (p.Id == "stealth" && e.Style == 0) e.X = e.Y = 0f;
            float baseScale = w.ID == "windowToolbelt" ? ToolbeltFit.Scale : 1f;
            Vector2 at = new Vector2(w.PaddedPosition.x, w.PaddedPosition.y);
            Vector2 pivot = p.IsGroup || WindowsOf(p).Count == 1 ? at : Pivot(p, w.xui);
            Vector2 pos = pivot + (at - pivot) * e.Scale + new Vector2(e.X, e.Y);
            Transform t = w.UiTransform;
            var lp = new Vector3(Mathf.Round(pos.x), Mathf.Round(pos.y), t.localPosition.z);
            if ((t.localPosition - lp).sqrMagnitude > 0.01f) t.localPosition = lp;
            float s = baseScale * e.Scale;
            if (Mathf.Abs(t.localScale.x - s) > 0.0001f || Mathf.Abs(t.localScale.y - s) > 0.0001f) t.localScale = new Vector3(s, s, 1f);
        }

        static void InFooter(XUiV_Window w)
        {
            ToolbeltConfig belt = ToolbeltConfig.CurrentConfig;
            float width = belt.SlotsPerBar * BeltCell - BeltGap;
            float height = BeltHeight + BeltCell * (Mathf.Max(1, belt.BarsPerPage) - 1);
            Vector2i screen = w.xui.GetXUiScreenSize();
            float s = Mathf.Clamp(Mathf.Min((screen.x - 2f * FooterSide) / width, (Footer - 12f) / height), 0.4f, 1f);

            var lp = new Vector3(Mathf.Round(-width * s / 2f), Mathf.Round(Footer / 2f - height * s / 2f + BeltHeight * s), w.UiTransform.localPosition.z);
            Transform t = w.UiTransform;
            if ((t.localPosition - lp).sqrMagnitude > 0.01f) t.localPosition = lp;
            if (Mathf.Abs(t.localScale.x - s) > 0.0001f) t.localScale = new Vector3(s, s, 1f);
        }

        public static void Load()
        {
            Edits++;
            _entries.Clear();
            _pending.Clear();
            Preset = "Default";
            Changed = false;
            string path = FilePath;
            bool migrate = false;
            try
            {
                if (File.Exists(path))
                {
                    FileData data;
                    try
                    {
                        data = JsonConvert.DeserializeObject<FileData>(File.ReadAllText(path));
                        if (data?.pieces == null) throw new InvalidDataException("no layout in it");
                    }
                    catch (Exception e)
                    {
                        KeepCopy(path, "layout (unreadable " + DateTime.Now.ToString("yyyy-MM-dd HH-mm") + ").json");
                        Log.Warning("[MothUI] layout.json could not be read (a copy is kept in MothUI\\backups): " + e.Message);
                        if (!File.Exists(path + ".bak")) throw;
                        data = JsonConvert.DeserializeObject<FileData>(File.ReadAllText(path + ".bak"));
                        Log.Out("[MothUI] using layout.json.bak, your HUD layout from before the last save");
                    }
                    if (data != null && data.mothui != ModVersion) KeepCopy(path, "layout (MothUI " + (string.IsNullOrEmpty(data.mothui) ? "older" : data.mothui) + ").json");
                    if (data?.pieces != null)
                    {
                        Preset = string.IsNullOrEmpty(data.preset) ? "Custom" : data.preset;
                        Changed = data.changed;
                        Read(data, _entries, _pending);
                    }
                    if (data == null || !data.options) migrate = true;
                }
                else migrate = true;
                if (migrate) WidgetOptions.Migrate(_entries);
            }
            catch (Exception e)
            {
                Log.Warning("[MothUI] no HUD layout could be read, using the default one: " + e.Message);
                _entries.Clear();
                _pending.Clear();
            }
            Recount();
            WidgetOptions.ApplyAll();
            if (migrate) Save();
        }

        static void Read(FileData data, Dictionary<string, Entry> into, Dictionary<string, Base> bases)
        {
            foreach (FileEntry f in data.pieces)
            {
                if (f == null || string.IsNullOrEmpty(f.id)) continue;
                var e = new Entry { X = f.x, Y = f.y, Scale = Mathf.Clamp(f.scale, MinScale, MaxScale), Hidden = f.hidden, Style = f.style };
                WidgetOption o = WidgetOptions.Of(f.id);
                if (o != null && f.value != null && WidgetOptions.Find(o, f.value) is int i && i >= 0) e.Style = i;
                if (e.IsDefault) continue;
                into[f.id] = e;
                if (f.bx.HasValue && f.by.HasValue) bases[f.id] = new Base { X = f.bx.Value, Y = f.by.Value, Anchor = f.anchor };
            }
        }

        static void WriteSafely(string path, string text)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string tmp = path + ".tmp";
            File.WriteAllText(tmp, text);
            if (!File.Exists(path))
            {
                File.Move(tmp, path);
                return;
            }
            try
            {
                File.Replace(tmp, path, path + ".bak");
            }
            catch (Exception)
            {
                File.Copy(path, path + ".bak", true);
                File.Copy(tmp, path, true);
                File.Delete(tmp);
            }
        }

        static void KeepCopy(string path, string name)
        {
            try
            {
                string copy = Path.Combine(Path.Combine(Path.GetDirectoryName(path), "backups"), name);
                if (!File.Exists(path) || File.Exists(copy)) return;
                Directory.CreateDirectory(Path.GetDirectoryName(copy));
                File.Copy(path, copy);
                Log.Out("[MothUI] kept a copy of your HUD layout: " + copy);
            }
            catch (Exception e)
            {
                Log.Warning("[MothUI] could not keep a copy of " + path + ": " + e.Message);
            }
        }

        public static void Save()
        {
            try
            {
                var data = new FileData { preset = Preset, changed = Changed, mothui = ModVersion, options = true };
                Fill(data);
                WriteSafely(FilePath, JsonConvert.SerializeObject(data, Formatting.Indented));
            }
            catch (Exception e)
            {
                Log.Warning("[MothUI] layout.json could not be written: " + e.Message);
            }
        }

        static void Fill(FileData data)
        {
            foreach (HudPiece p in HudPieces.All)
                if (_entries.TryGetValue(p.Id, out Entry e)) data.pieces.Add(ToFile(p.Id, e));
            foreach (WidgetOption o in WidgetOptions.All)
                if (_entries.TryGetValue(o.Id, out Entry e))
                    data.pieces.Add(new FileEntry { id = o.Id, scale = 1f, style = e.Style, value = o.Values[Mathf.Clamp(e.Style, 0, o.Values.Length - 1)] });
            foreach (KeyValuePair<string, Entry> kv in _entries)
                if (HudPieces.IndexOf(kv.Key) < 0 && WidgetOptions.Of(kv.Key) == null) data.pieces.Add(ToFile(kv.Key, kv.Value));
        }

        static FileEntry ToFile(string id, Entry e)
        {
            var f = new FileEntry { id = id, x = Mathf.Round(e.X), y = Mathf.Round(e.Y), scale = (float)Math.Round(e.Scale, 2), hidden = e.Hidden, style = e.Style };
            if (BaseOf(id, out Base b))
            {
                f.bx = b.X;
                f.by = b.Y;
                f.anchor = b.Anchor;
            }
            return f;
        }

        public static string PresetDir => Path.Combine(Path.Combine(GameIO.GetUserGameDataDir(), "MothUI"), "presets");

        public static List<string> SavedPresets()
        {
            var names = new List<string>();
            try
            {
                if (Directory.Exists(PresetDir))
                    foreach (string f in Directory.GetFiles(PresetDir, "*.json"))
                        names.Add(Path.GetFileNameWithoutExtension(f));
            }
            catch (Exception e)
            {
                Log.Warning("[MothUI] the presets folder could not be read: " + e.Message);
            }
            names.Sort(StringComparer.OrdinalIgnoreCase);
            return names;
        }

        public static string SafeName(string name)
        {
            var sb = new StringBuilder();
            foreach (char c in (name ?? "").Trim())
                if (char.IsLetterOrDigit(c) || c == ' ' || c == '-' || c == '_') sb.Append(c);
            string s = sb.ToString().Trim();
            return s.Length > 32 ? s.Substring(0, 32).Trim() : s;
        }

        static string PresetPath(string name)
        {
            name = name ?? "";
            if (name.Length > 0 && name.IndexOfAny(Path.GetInvalidFileNameChars()) < 0)
            {
                string own = Path.Combine(PresetDir, name + ".json");
                if (File.Exists(own)) return own;
            }
            return Path.Combine(PresetDir, SafeName(name) + ".json");
        }

        public static bool SavePreset(string name)
        {
            string path = PresetPath(name);
            name = Path.GetFileNameWithoutExtension(path);
            if (name.Length == 0) return false;
            try
            {
                var data = new FileData { preset = name, mothui = ModVersion, options = true };
                Fill(data);
                WriteSafely(path, JsonConvert.SerializeObject(data, Formatting.Indented));
                Preset = name;
                Changed = false;
                Save();
                return true;
            }
            catch (Exception e)
            {
                Log.Warning("[MothUI] the preset " + name + " could not be saved: " + e.Message);
                return false;
            }
        }

        public static bool ReadPreset(string name, out Dictionary<string, Entry> layout, out Dictionary<string, Base> bases)
        {
            layout = new Dictionary<string, Entry>();
            bases = new Dictionary<string, Base>();
            try
            {
                string path = PresetPath(name);
                if (!File.Exists(path)) return false;
                FileData data = JsonConvert.DeserializeObject<FileData>(File.ReadAllText(path));
                if (data?.pieces == null) return false;
                Read(data, layout, bases);
                return true;
            }
            catch (Exception e)
            {
                Log.Warning("[MothUI] the preset " + name + " could not be read: " + e.Message);
                return false;
            }
        }

        public static bool DeletePreset(string name)
        {
            try
            {
                string path = PresetPath(name);
                if (!File.Exists(path)) return false;
                File.Delete(path);
                return true;
            }
            catch (Exception e)
            {
                Log.Warning("[MothUI] the preset " + name + " could not be deleted: " + e.Message);
                return false;
            }
        }

        const int BaseParts = 1000000, HashParts = 1000000000, HashBases = 1550000000, HashMask = 0x1FFFFFFF;

        static int Hash(string id)
        {
            uint h = 2166136261;
            foreach (char c in id) h = (h ^ c) * 16777619;
            return (int)(h & HashMask);
        }

        static string Part(int index, Entry e) =>
            index + "." + Mathf.RoundToInt(e.X) + "." + Mathf.RoundToInt(e.Y) + "." + Mathf.RoundToInt(e.Scale * 100f) + "." + (e.Hidden ? 1 : 0) +
            (e.Style != 0 ? "." + e.Style : "");

        static string BasePart(int index, Base b) =>
            index + "." + Mathf.RoundToInt(b.X) + "." + Mathf.RoundToInt(b.Y) + "." + AnchorCode(b.Anchor) + ".0";

        public static string Encode()
        {
            var parts = new List<string>();
            for (int i = 0; i < HudPieces.BuiltInCount; i++)
            {
                string id = HudPieces.All[i].Id;
                if (!_entries.TryGetValue(id, out Entry e)) continue;
                parts.Add(Part(i, e));
                if (BaseOf(id, out Base b)) parts.Add(BasePart(BaseParts + i, b));
            }

            for (int i = 0; i < WidgetOptions.All.Length; i++)
                if (_entries.TryGetValue(WidgetOptions.All[i].Id, out Entry e)) parts.Add("o" + i + "." + e.Style);

            foreach (KeyValuePair<string, Entry> kv in _entries)
            {
                int index = HudPieces.IndexOf(kv.Key);
                if ((index >= 0 && index < HudPieces.BuiltInCount) || WidgetOptions.Of(kv.Key) != null) continue;
                int h = Hash(kv.Key);
                parts.Add(Part(HashParts + h, kv.Value));
                if (BaseOf(kv.Key, out Base b)) parts.Add(BasePart(HashBases + h, b));
            }
            string b64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(string.Join("_", parts.ToArray())));
            return "MUI1-" + b64.TrimEnd('=').Replace('+', '-').Replace('/', '.');
        }

        public static bool Decode(string code, out Dictionary<string, Entry> layout, out Dictionary<string, Base> bases)
        {
            layout = new Dictionary<string, Entry>();
            bases = new Dictionary<string, Base>();
            if (string.IsNullOrEmpty(code)) return false;
            code = code.Trim();
            if (!code.StartsWith("MUI1-", StringComparison.Ordinal)) return false;
            try
            {
                string b64 = code.Substring(5).Replace('-', '+').Replace('.', '/');
                b64 = b64.PadRight(b64.Length + (4 - b64.Length % 4) % 4, '=');
                string text = Encoding.UTF8.GetString(Convert.FromBase64String(b64));
                if (text.Length == 0) return true;
                var byHash = new Dictionary<int, string>();
                foreach (HudPiece p in HudPieces.All) byHash[Hash(p.Id)] = p.Id;
                foreach (WidgetOption o in WidgetOptions.All) byHash[Hash(o.Id)] = o.Id;
                foreach (string part in text.Split('_'))
                {
                    string[] f = part.Split('.');
                    if (f.Length == 2 && f[0].StartsWith("o", StringComparison.Ordinal))
                    {
                        int oi = int.Parse(f[0].Substring(1)), ov = int.Parse(f[1]);
                        if (oi >= 0 && oi < WidgetOptions.All.Length && ov > 0) layout[WidgetOptions.All[oi].Id] = new Entry { Scale = 1f, Style = ov };
                        continue;
                    }
                    if (f.Length != 5 && f.Length != 6) return false;
                    int i = int.Parse(f[0]);
                    string id = null;
                    bool place = false;
                    if (i >= 0 && i < HudPieces.BuiltInCount) id = HudPieces.All[i].Id;
                    else if (i >= BaseParts && i < BaseParts + HudPieces.BuiltInCount)
                    {
                        id = HudPieces.All[i - BaseParts].Id;
                        place = true;
                    }
                    else if (i >= HashParts && i < HashBases) byHash.TryGetValue(i - HashParts, out id);
                    else if (i >= HashBases)
                    {
                        byHash.TryGetValue(i - HashBases, out id);
                        place = true;
                    }
                    if (id == null) continue;
                    if (place)
                    {
                        bases[id] = new Base { X = int.Parse(f[1]), Y = int.Parse(f[2]), Anchor = AnchorName(int.Parse(f[3])) };
                        continue;
                    }
                    var e = new Entry
                    {
                        X = int.Parse(f[1]), Y = int.Parse(f[2]),
                        Scale = Mathf.Clamp(int.Parse(f[3]) / 100f, MinScale, MaxScale), Hidden = f[4] == "1",
                        Style = f.Length == 6 ? int.Parse(f[5]) : 0,
                    };
                    if (!e.IsDefault) layout[id] = e;
                }
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }
    }

    [HarmonyPatch(typeof(XUiV_Window), nameof(XUiV_Window.updateData))]
    public static class HudLayoutAfterUpdateData
    {
        public static void Postfix(XUiV_Window __instance) => HudLayout.ApplyWindow(__instance);
    }

    [HarmonyPatch(typeof(XUiV_Window), nameof(XUiV_Window.setRootNode))]
    public static class HudLayoutAfterSetRootNode
    {
        public static void Postfix(XUiV_Window __instance) => HudLayout.ApplyWindow(__instance);
    }

    [HarmonyPatch(typeof(XUiView), nameof(XUiView.TryUpdatePosition))]
    public static class HudLayoutAfterTryUpdatePosition
    {
        public static void Postfix(XUiView __instance)
        {
            if (__instance is XUiV_Window w) HudLayout.ApplyWindow(w);
        }
    }

    [HarmonyPatch(typeof(XUiV_Window), nameof(XUiV_Window.OnOpen))]
    public static class HudLayoutOpenHidden
    {
        public static void Postfix(XUiV_Window __instance)
        {
            if (__instance.panel == null || !HudLayout.HiddenAlpha(__instance, out float alpha)) return;
            __instance.targetAlpha = alpha;
            if (__instance.panel.alpha > alpha) __instance.panel.alpha = alpha;
        }
    }

    [HarmonyPatch(typeof(NGUIWindowManager), nameof(NGUIWindowManager.updateVersionLabelDisplayState))]
    public static class HudLayoutHideVersion
    {
        public static void Postfix(NGUIWindowManager __instance)
        {
            if ((HudLayout.MenuOpen || !Config.VersionText) && __instance.VersionUiVisible) __instance.ShowVersionUi(false);
        }
    }
}
