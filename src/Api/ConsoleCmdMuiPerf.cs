using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Text;
using HarmonyLib;
using UnityEngine;

namespace MothUI
{
    public class ConsoleCmdMuiPerf : ConsoleCmdAbstract
    {
        public override string[] getCommands() => new[] { "muiperf" };

        public override string getDescription() => "MothUI: log where frame time goes while menus are open (again to stop)";

        public override string getHelp() => "muiperf - starts / stops; a line every 3 seconds in the log for the screens open\n" +
                                            "muiperf deep - the same, and every UI controller and view timed on its own";

        public override bool IsExecuteOnClient => true;

        public override void Execute(List<string> _params, CommandSenderInfo _senderInfo)
        {
            if (PerfProbe.Running)
            {
                PerfProbe.Stop();
                SdtdConsole.Instance.Output("[MothUI] muiperf stopped");
            }
            else if (PerfProbe.Start(_params.Count > 0 && _params[0].EqualsCaseInsensitive("deep")))
                SdtdConsole.Instance.Output("[MothUI] muiperf recording" + (PerfProbe.DeepCount > 0 ? " (deep: " + PerfProbe.DeepCount + " methods)" : "") +
                                            ": open the screens to compare; type muiperf again to stop");
        }
    }

    public sealed class PerfProbe : MonoBehaviour
    {
        const string Id = "com.iimothman.mothui.perf";
        const float Every = 3f;

        static PerfProbe _on;
        static Harmony _harmony;
        static readonly Dictionary<string, double> _ms = new Dictionary<string, double>();
        static readonly Dictionary<string, int> _calls = new Dictionary<string, int>();
        static readonly Dictionary<Camera, long> _camStart = new Dictionary<Camera, long>();
        static readonly double TickMs = 1000.0 / Stopwatch.Frequency;

        static readonly Dictionary<string, double> _fms = new Dictionary<string, double>();
        static readonly Dictionary<string, int> _fcalls = new Dictionary<string, int>();
        static readonly List<string> _opened = new List<string>();

        public static bool Running => _on != null;
        internal static bool On;

        float _since, _worst;
        int _frames;
        long _lastTick;
        double _usualMs;
        int _gc, _hitches;

        public static int DeepCount => _deepNames.Count;

        public static bool Start(bool deep = false)
        {
            if (_on != null) return false;
            _deepNames.Clear();
            _stack.Clear();
            try
            {
                _harmony = new Harmony(Id);
                Time(AccessTools.Method(typeof(XUi), nameof(XUi.OnUpdateDeltaTime)), "XUi");
                Time(AccessTools.Method(typeof(XUiC_ItemStack), nameof(XUiC_ItemStack.Update)), "Item slots");
                Time(AccessTools.Method(typeof(XUiC_ItemActionEntry), nameof(XUiC_ItemActionEntry.Update)), "Action buttons");
                Time(AccessTools.Method(typeof(UIPanel), "LateUpdate"), "NGUI panels");
                Time(AccessTools.Method(typeof(Kit.XUiV_MuiBox), nameof(Kit.XUiV_MuiBox.Update)), "Kit boxes");
                MethodInfo open = AccessTools.Method(typeof(XUiWindowGroup), nameof(XUiWindowGroup.OnOpen));
                Time(open, "Group opens");
                _harmony.Patch(open, prefix: new HarmonyMethod(typeof(PerfProbe), nameof(Opened)));
                _harmony.Patch(AccessTools.Method(typeof(UIPanel), nameof(UIPanel.FillDrawCall), new[] { typeof(UIDrawCall), typeof(bool) }),
                    prefix: new HarmonyMethod(typeof(PerfProbe), nameof(Rebuilt)));

                foreach (Type t in typeof(PerfProbe).Assembly.GetTypes())
                {
                    if (!typeof(XUiController).IsAssignableFrom(t) || t.IsGenericTypeDefinition) continue;
                    MethodInfo m = t.GetMethod("Update", BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly, null, new[] { typeof(float) }, null);
                    if (m == null || m.IsAbstract) continue;
                    try
                    {
                        Time(m, "mui " + t.Name.Replace("XUiC_", ""));
                    }
                    catch (Exception)
                    {
                    }
                }
                if (deep) Deep();
            }
            catch (Exception e)
            {
                Log.Warning("[MothUI] muiperf: " + e.Message);
                _harmony?.UnpatchSelf();
                _harmony = null;
                return false;
            }
            Camera.onPreCull += PreCull;
            Camera.onPostRender += PostRender;
            var go = new GameObject("MothUI perf");
            DontDestroyOnLoad(go);
            _on = go.AddComponent<PerfProbe>();
            On = true;
            Clear();
            return true;
        }

        public static void Stop()
        {
            On = false;
            Camera.onPreCull -= PreCull;
            Camera.onPostRender -= PostRender;
            _harmony?.UnpatchSelf();
            _harmony = null;
            if (_on != null) Destroy(_on.gameObject);
            _on = null;
        }

        static readonly Dictionary<MethodBase, string> _names = new Dictionary<MethodBase, string>();

        static void Time(MethodBase m, string name)
        {
            if (m == null) return;
            _names[m] = name;
            _harmony.Patch(m, prefix: new HarmonyMethod(typeof(PerfProbe), nameof(Pre)), postfix: new HarmonyMethod(typeof(PerfProbe), nameof(Post)));
        }

        static readonly Dictionary<MethodBase, string> _deepNames = new Dictionary<MethodBase, string>();
        static readonly List<long> _stack = new List<long>();

        static void Deep()
        {
            XUi xui = LocalPlayerUI.GetUIForPrimaryPlayer()?.xui;
            if (xui?.WindowGroups == null) return;
            var types = new HashSet<Type>();
            var seen = new HashSet<XUiController>();
            void Walk(XUiController c)
            {
                if (c == null || !seen.Add(c)) return;
                types.Add(c.GetType());
                if (c.ViewComponent != null) types.Add(c.ViewComponent.GetType());
                if (c.Children != null)
                    foreach (XUiController child in c.Children) Walk(child);
            }
            foreach (XUiWindowGroup g in xui.WindowGroups) Walk(g.Controller);
            var done = new HashSet<MethodBase>();
            const BindingFlags Own = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            foreach (Type t in types)
                for (Type b = t; b != null && b != typeof(object); b = b.BaseType)
                {
                    if (b.IsGenericType || b.ContainsGenericParameters) continue;
                    bool view = typeof(XUiView).IsAssignableFrom(b);
                    var wanted = new List<MethodInfo>
                    {
                        b.GetMethod("Update", Own, null, new[] { typeof(float) }, null),
                        b.GetMethod(view ? "updateData" : "OnOpen", Own, null, Type.EmptyTypes, null),
                    };
                    if (b == typeof(XUiController))
                    {
                        wanted.Add(b.GetMethod("RefreshBindings", Own, null, Type.EmptyTypes, null));
                        wanted.Add(b.GetMethod("RefreshBindings", Own, null, new[] { typeof(bool) }, null));
                    }
                    foreach (MethodInfo m in wanted)
                    {
                        if (m == null || m.IsAbstract || m.GetMethodBody() == null || !done.Add(m)) continue;
                        _deepNames[m] = (view ? "v " : "c ") + b.Name.Replace("XUiC_", "").Replace("XUiV_", "") + "." + m.Name;
                        try
                        {
                            _harmony.Patch(m, prefix: new HarmonyMethod(typeof(PerfProbe), nameof(DeepPre)), finalizer: new HarmonyMethod(typeof(PerfProbe), nameof(DeepEnd)));
                        }
                        catch (Exception)
                        {
                            _deepNames.Remove(m);
                        }
                    }
                }
        }

        static void DeepPre(out long __state)
        {
            _stack.Add(0L);
            __state = Stopwatch.GetTimestamp();
        }

        static void DeepEnd(long __state, MethodBase __originalMethod)
        {
            long total = Stopwatch.GetTimestamp() - __state;
            int i = _stack.Count - 1;
            if (i < 0) return;
            long inner = _stack[i];
            _stack.RemoveAt(i);
            if (i > 0) _stack[i - 1] += total;
            if (_deepNames.TryGetValue(__originalMethod, out string name)) Add(name, (total - inner) * TickMs);
        }

        static void Top(StringBuilder sb, Dictionary<string, double> ms, Dictionary<string, int> calls, double frames, int n)
        {
            if (_deepNames.Count == 0) return;
            sb.Append(" | deep");
            foreach (KeyValuePair<string, double> c in ms.Where(k => k.Key.StartsWith("c ") || k.Key.StartsWith("v ")).OrderByDescending(k => k.Value).Take(n))
                sb.AppendFormat(" {0} {1:0.00} ({2}x)", c.Key.Substring(2), c.Value / frames,
                    (int)Math.Round((calls.TryGetValue(c.Key, out int cn) ? cn : 0) / frames));
        }

        static readonly FrameTiming[] _timing = new FrameTiming[1];
        static double _gpuLast, _gpuSum, _gpuWorst;
        static int _gpuFrames;

        static void Gpu()
        {
            FrameTimingManager.CaptureFrameTimings();
            if (FrameTimingManager.GetLatestTimings(1, _timing) == 0) return;
            _gpuLast = _timing[0].gpuFrameTime;
            if (_gpuLast <= 0.0) return;
            _gpuSum += _gpuLast;
            _gpuWorst = Math.Max(_gpuWorst, _gpuLast);
            _gpuFrames++;
        }

        static void Pre(out long __state) => __state = Stopwatch.GetTimestamp();

        static void Post(long __state, MethodBase __originalMethod)
        {
            if (_names.TryGetValue(__originalMethod, out string name)) Add(name, (Stopwatch.GetTimestamp() - __state) * TickMs);
        }

        static void Rebuilt() => Add("rebuilds", 0.0);

        static void Opened(XUiWindowGroup __instance)
        {
            if (_opened.Count < 10) _opened.Add(__instance.Id);
        }

        internal static void Painted(long ticks) => Add("Kit paints", ticks * TickMs);

        static void Add(string name, double ms)
        {
            _ms[name] = (_ms.TryGetValue(name, out double t) ? t : 0.0) + ms;
            _calls[name] = (_calls.TryGetValue(name, out int n) ? n : 0) + 1;
            _fms[name] = (_fms.TryGetValue(name, out double ft) ? ft : 0.0) + ms;
            _fcalls[name] = (_fcalls.TryGetValue(name, out int fn) ? fn : 0) + 1;
        }

        static void PreCull(Camera cam) => _camStart[cam] = Stopwatch.GetTimestamp();

        static void PostRender(Camera cam)
        {
            if (cam != null && _camStart.TryGetValue(cam, out long t0))
                Add("cam " + cam.name, (Stopwatch.GetTimestamp() - t0) * TickMs);
        }

        static void Clear()
        {
            _ms.Clear();
            _calls.Clear();
        }

        void Update()
        {
            float dt = UnityEngine.Time.unscaledDeltaTime;
            long now = Stopwatch.GetTimestamp();
            try
            {
                Gpu();
                if (_lastTick != 0) Hitch((now - _lastTick) * TickMs);
            }
            catch (Exception e)
            {
                Log.Warning("[MothUI] muiperf: " + e.Message);
            }
            _lastTick = now;
            _fms.Clear();
            _fcalls.Clear();
            _opened.Clear();
            _frames++;
            _since += dt;
            _worst = Mathf.Max(_worst, dt);
            if (_since < Every) return;
            try
            {
                Report();
            }
            catch (Exception e)
            {
                Log.Warning("[MothUI] muiperf: " + e.Message);
            }
            _since = _worst = 0f;
            _frames = 0;
            _hitches = 0;
            _gpuSum = _gpuWorst = 0.0;
            _gpuFrames = 0;
            Clear();
        }

        void Hitch(double ms)
        {
            int gc = GC.CollectionCount(0), collections = gc - _gc;
            _gc = gc;
            bool slow = _usualMs > 0.0 && ms > Math.Max(25.0, _usualMs * 2.0);
            _usualMs = _usualMs <= 0.0 ? ms : _usualMs + (Math.Min(ms, 100.0) - _usualMs) * 0.05;
            if (!slow || _hitches >= 6) return;
            _hitches++;
            double F(string name) => _fms.TryGetValue(name, out double t) ? t : 0.0;
            int N(string name) => _fcalls.TryGetValue(name, out int n) ? n : 0;
            var sb = new StringBuilder();
            sb.AppendFormat("[MothUI] hitch {0:0.0} ms (usual {1:0.0})", ms, _usualMs);
            if (_opened.Count > 0) sb.Append(" opened [").Append(string.Join(",", _opened)).Append(']');
            sb.AppendFormat(" | XUi {0:0.00} ms, group opens {1:0.00} | Kit boxes {2}x {3:0.00} ms, paints {4} ({5:0.0} ms)", F("XUi"), F("Group opens"),
                N("Kit boxes"), F("Kit boxes"), N("Kit paints"), F("Kit paints"));
            sb.AppendFormat(" | item slots {0}x {1:0.00} ms, action buttons {2}x {3:0.00} ms", N("Item slots"), F("Item slots"), N("Action buttons"), F("Action buttons"));
            sb.AppendFormat(" | NGUI {0:0.00} ms, {1} rebuilds | GC {2}", F("NGUI panels"), N("rebuilds"), collections);
            sb.Append(" | cameras");
            foreach (KeyValuePair<string, double> c in _fms.Where(k => k.Key.StartsWith("cam ")).OrderByDescending(k => k.Value).Take(3))
                sb.AppendFormat(" {0} {1:0.00}", c.Key.Substring(4), c.Value);
            sb.Append(" | MothUI");
            foreach (KeyValuePair<string, double> c in _fms.Where(k => k.Key.StartsWith("mui ")).OrderByDescending(k => k.Value).Take(5))
                sb.AppendFormat(" {0} {1:0.00}", c.Key.Substring(4), c.Value);
            if (_gpuLast > 0.0) sb.AppendFormat(" | gpu {0:0.0} ms", _gpuLast);
            Top(sb, _fms, _fcalls, 1.0, 10);
            Log.Out(sb.ToString());
        }

        void Report()
        {
            double f = Mathf.Max(1, _frames);
            double Ms(string name) => _ms.TryGetValue(name, out double t) ? t / f : 0.0;
            int Calls(string name) => _calls.TryGetValue(name, out int n) ? (int)Math.Round(n / f) : 0;
            var sb = new StringBuilder("[MothUI] perf ");
            XUi xui = LocalPlayerUI.GetUIForPrimaryPlayer()?.xui;
            if (xui?.WindowGroups != null)
                sb.Append('[').Append(string.Join(",", xui.WindowGroups.Where(g => g.isShowing && g.Id != "toolbelt").Select(g => g.Id).Take(8))).Append("] ");
            sb.AppendFormat("{0:0} fps ({1:0.0} ms, worst {2:0.0}) | XUi {3:0.00} ms", _frames / _since, _since * 1000f / f, _worst * 1000f, Ms("XUi"));
            sb.AppendFormat(" | Kit boxes {0}x {1:0.00} ms, paints {2} ({3:0.0} ms)", Calls("Kit boxes"), Ms("Kit boxes"),
                _calls.TryGetValue("Kit paints", out int p) ? p : 0, _ms.TryGetValue("Kit paints", out double pm) ? pm : 0.0);
            sb.AppendFormat(" | item slots {0}x {1:0.00} ms, action buttons {2}x {3:0.00} ms", Calls("Item slots"), Ms("Item slots"),
                Calls("Action buttons"), Ms("Action buttons"));
            sb.AppendFormat(" | NGUI {0:0.00} ms, {1} draw calls, {2} rebuilds a frame", Ms("NGUI panels"), UIDrawCall.activeList.size, Calls("rebuilds"));
            sb.Append(" | cameras");
            foreach (KeyValuePair<string, double> c in _ms.Where(k => k.Key.StartsWith("cam ")).OrderByDescending(k => k.Value).Take(5))
                sb.AppendFormat(" {0} {1:0.00}", c.Key.Substring(4), c.Value / f);
            sb.Append(" | MothUI");
            foreach (KeyValuePair<string, double> c in _ms.Where(k => k.Key.StartsWith("mui ")).OrderByDescending(k => k.Value).Take(8))
                sb.AppendFormat(" {0} {1:0.00}", c.Key.Substring(4), c.Value / f);
            if (_gpuFrames > 0) sb.AppendFormat(" | gpu {0:0.0} ms, worst {1:0.0}", _gpuSum / _gpuFrames, _gpuWorst);
            Top(sb, _ms, _calls, f, 10);
            Log.Out(sb.ToString());
        }
    }
}
