using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace MothUI
{
    public class XUiC_HudEditor : XUiController
    {
        public const string GroupName = "MothUIHudEditor";
        const float SnapRange = 10f, Margin = 24f, Gap = 8f, Outset = 6f, HandleHit = 12f, SizeStep = 0.05f, FineStep = 0.01f;
        const string SampleKey = "mothui_hudeditor";

        internal static XUiC_HudEditor Instance;
        static bool _fromMenu, _toSettings;

        enum Mode { None, Move, Corner }

        readonly List<XUiC_HudEditorFrame> _frames = new List<XUiC_HudEditorFrame>();
        Rect[] _rects = new Rect[HudPieces.All.Length];
        bool[] _shown = new bool[HudPieces.All.Length];
        readonly List<KeyValuePair<Dictionary<string, HudLayout.Entry>, string>> _undo =
            new List<KeyValuePair<Dictionary<string, HudLayout.Entry>, string>>();
        XUiV_Sprite _guideX, _guideY;
        Rect _screen;

        int _sel = -1;
        Mode _mode;
        int _drag, _corner;
        bool _moved;
        int _target = -1;
        Vector2 _startMouse, _lastMouse;
        Rect _startRect;
        HudLayout.Entry _startEntry;
        Dictionary<string, HudLayout.Entry> _before;
        float? _gx, _gy;
        int _wheelPiece = -1;
        float _wheelAt;
        int _savedEdits;
        bool _justLoaded;

        internal string Status = "";
        float _statusUntil;

        public static void Open(XUi xui, bool fromMenu)
        {
            _fromMenu = fromMenu;
            GUIWindowManager wm = xui.playerUI.windowManager;
            wm.Open("toolbelt", _bModal: false);
            wm.Open(GroupName, _bModal: true);
        }

        public override void Init()
        {
            base.Init();
            Instance = this;
            _frames.AddRange(GetChildrenByType<XUiC_HudEditorFrame>());
            _guideX = GetChildById("guidex")?.ViewComponent as XUiV_Sprite;
            _guideY = GetChildById("guidey")?.ViewComponent as XUiV_Sprite;
        }

        public override void OnOpen()
        {
            base.OnOpen();
            if (_toSettings)
            {
                _toSettings = false;
                xui.playerUI.windowManager.Open("toolbelt", _bModal: false);
            }
            HudLayout.Editing = true;
            _undo.Clear();
            _sel = -1;
            _mode = Mode.None;
            Status = "";
            _savedEdits = HudLayout.Edits;
            _justLoaded = false;
            Messages.Pin(SampleKey, Localization.Get("mothuiEditorSample"));
        }

        public override void OnClose()
        {
            base.OnClose();
            HudLayout.Editing = false;
            HudLayout.Peek = false;
            _peek = false;
            XUiV_Window bar = xui.GetWindow("MothUIHudEditorBar");
            if (bar != null && !bar.IsVisible) bar.IsVisible = true;
            HudLayout.Save();
            _mode = Mode.None;
            Messages.Unpin(SampleKey);
            if (_fromMenu && !_toSettings)
            {
                _fromMenu = false;
                GameManager.Instance.Pause(_bOn: false);
                XUi.InGameMenuOpen = false;
            }
        }

        public override void Update(float _dt)
        {
            base.Update(_dt);
            if (ViewComponent?.UiTransform == null || !ViewComponent.IsVisible) return;
            try
            {
                if (Peek()) return;
                Measure();
                Interact();
                Draw();
                AutoSave();
            }
            catch (Exception e)
            {
                Log.Warning("[MothUI] HUD editor: " + e);
                _mode = Mode.None;
            }
        }

        Transform Me => ViewComponent.UiTransform;

        Vector2 Local(Vector3 world)
        {
            Vector3 p = Me.InverseTransformPoint(world);
            return new Vector2(p.x, p.y);
        }

        void Measure()
        {
            Transform bl = xui.GetAnchor(UIAnchor.Side.BottomLeft)?.transform, tr = xui.GetAnchor(UIAnchor.Side.TopRight)?.transform;
            if (bl != null && tr != null)
            {
                Vector2 a = Local(bl.position), b = Local(tr.position);
                _screen = Rect.MinMaxRect(a.x, a.y, b.x, b.y);
            }
            if (_rects.Length != HudPieces.All.Length)
            {
                _rects = new Rect[HudPieces.All.Length];
                _shown = new bool[HudPieces.All.Length];
            }
            for (int i = 0; i < HudPieces.All.Length; i++)
                _shown[i] = HudPieces.All[i].Available() && HudLayout.OwnPiece(HudPieces.All[i]) && Bounds(HudPieces.All[i], out _rects[i]);
        }

        static readonly List<UIWidget> _widgets = new List<UIWidget>();

        bool Bounds(HudPiece p, out Rect r)
        {
            r = default(Rect);
            float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
            XUiV_Window first = null;
            foreach (string name in HudLayout.WindowsOf(p))
            {
                XUiV_Window w = xui.GetWindow(name);
                if (w?.UiTransform == null) continue;
                if (first == null) first = w;
                if (!w.IsOpen) continue;
                Accumulate(w.UiTransform, ref x0, ref y0, ref x1, ref y1);
            }
            if (first == null) return false;
            if (x0 < x1 && y0 < y1)
            {
                r = Rect.MinMaxRect(x0, y0, x1, y1);
                return true;
            }

            HudLayout.Entry e = HudLayout.Get(p.Id);
            Vector2 pivot = HudLayout.Pivot(p, xui);
            Vector2 tl = pivot + (new Vector2(p.X, p.Top) - pivot) * e.Scale + new Vector2(e.X, e.Y);
            Vector2 br = tl + new Vector2(p.Width, -p.Height) * e.Scale;
            Transform anchor = first.UiTransform.parent;
            Vector2 a = Local(anchor.TransformPoint(new Vector3(tl.x, tl.y, 0f))), b = Local(anchor.TransformPoint(new Vector3(br.x, br.y, 0f)));
            r = Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
            return true;
        }

        void Accumulate(Transform root, ref float x0, ref float y0, ref float x1, ref float y1)
        {
            _widgets.Clear();
            root.GetComponentsInChildren(false, _widgets);
            foreach (UIWidget wd in _widgets)
            {
                if (!wd.enabled || AlphaUnder(wd, root) < 0.02f || wd.width < 3 || wd.height < 3) continue;

                if (!(wd is UIBasicSprite) && !(wd is UILabel)) continue;
                string n = wd.name;

                if (n.Contains("shade") || n.Contains("glow")) continue;
                if (wd is UILabel label && string.IsNullOrEmpty(label.text)) continue;
                Vector3[] c = wd is UILabel text ? PrintedCorners(text) : wd.worldCorners;
                for (int k = 0; k < 4; k++)
                {
                    Vector2 q = Local(c[k]);
                    x0 = Mathf.Min(x0, q.x); y0 = Mathf.Min(y0, q.y);
                    x1 = Mathf.Max(x1, q.x); y1 = Mathf.Max(y1, q.y);
                }
            }
        }

        static float AlphaUnder(UIWidget wd, Transform root)
        {
            float a = wd.color.a;
            for (Transform t = wd.cachedTransform.parent; a >= 0.02f && t != null && t != root; t = t.parent)
            {
                UIWidget above = t.GetComponent<UIWidget>();
                if (above != null) a *= above.color.a;
            }
            return a;
        }

        static readonly Vector3[] _corners = new Vector3[4];

        internal static Vector3[] PrintedCorners(UILabel label)
        {
            Vector3[] box = label.localCorners;
            float left = box[0].x, right = box[2].x, printed = Mathf.Min(label.printedSize.x, right - left);
            if (printed <= 0f) return label.worldCorners;
            NGUIText.Alignment a = label.alignment;
            if (a == NGUIText.Alignment.Automatic)
                a = label.pivot == UIWidget.Pivot.Right || label.pivot == UIWidget.Pivot.TopRight || label.pivot == UIWidget.Pivot.BottomRight
                    ? NGUIText.Alignment.Right
                    : label.pivot == UIWidget.Pivot.Center || label.pivot == UIWidget.Pivot.Top || label.pivot == UIWidget.Pivot.Bottom
                        ? NGUIText.Alignment.Center : NGUIText.Alignment.Left;
            float x0 = a == NGUIText.Alignment.Right ? right - printed : a == NGUIText.Alignment.Center ? (left + right - printed) / 2f : left;
            Transform t = label.cachedTransform;
            _corners[0] = t.TransformPoint(new Vector3(x0, box[0].y, 0f));
            _corners[1] = t.TransformPoint(new Vector3(x0, box[1].y, 0f));
            _corners[2] = t.TransformPoint(new Vector3(x0 + printed, box[2].y, 0f));
            _corners[3] = t.TransformPoint(new Vector3(x0 + printed, box[3].y, 0f));
            return _corners;
        }

        Rect? HostViewRect(HudPiece q)
        {
            if (q.HostView == null) return null;
            HudPiece host = HudPieces.Of(q.Host);
            XUiView v = host == null ? null : xui.GetWindow(host.Windows[0])?.Controller?.GetChildById(q.HostView)?.ViewComponent;
            if (v?.UiTransform == null || !v.IsVisible) return null;
            float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
            Accumulate(v.UiTransform, ref x0, ref y0, ref x1, ref y1);
            return x0 < x1 && y0 < y1 ? Rect.MinMaxRect(x0, y0, x1, y1) : (Rect?)null;
        }

        void Interact()
        {
            Vector2 screen = xui.playerUI.CursorController.GetScreenPosition();
            Camera cam = xui.playerUI.camera;
            Vector2 mouse = Local(cam.ScreenToWorldPoint(new Vector3(screen.x, screen.y, 0f)));
            bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);

            if (_mode != Mode.None)
            {
                if (Input.GetMouseButton(0)) Drag(mouse, shift);
                else EndDrag();
                return;
            }
            _gx = _gy = null;
            XUiC_HudEditorMenu menu = XUiC_HudEditorMenu.Instance;
            if (menu != null && menu.Showing)
            {
                if (menu.Over()) return;
                if (Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1)) menu.Hide();
                if (!Input.GetMouseButtonDown(1)) return;
            }
            if (OverToolbar()) return;

            int hit = HitPiece(mouse);
            if (Input.GetMouseButtonDown(0))
            {
                int corner = _sel >= 0 && _shown[_sel] ? HitCorner(_rects[_sel], mouse) : -1;
                if (corner >= 0) StartDrag(_sel, Mode.Corner, corner, mouse);
                else if (hit >= 0)
                {
                    _sel = hit;
                    StartDrag(hit, Mode.Move, -1, mouse);
                }
                else _sel = -1;
            }
            else if (Input.GetMouseButtonDown(1) && hit >= 0)
            {
                _sel = hit;
                OpenMenu(hit);
            }
            float wheel = Input.mouseScrollDelta.y;
            if (wheel != 0f && hit >= 0)
            {
                if (hit != _wheelPiece || Time.unscaledTime - _wheelAt > 0.75f) PushUndo();
                _wheelPiece = hit;
                _wheelAt = Time.unscaledTime;
                _sel = hit;
                HudLayout.Entry e = HudLayout.Get(HudPieces.All[hit].Id);
                float s = Mathf.Clamp(NextSize(e.Scale, Mathf.Sign(wheel), shift), HudLayout.MinScale, HudLayout.MaxScale);
                if (!Mathf.Approximately(s, e.Scale))
                {
                    Rect r = _rects[hit];
                    Vector2 size = r.size * (s / e.Scale);
                    SetRect(hit, r, e, new Rect(r.center - size / 2f, size), s);
                    HudLayout.MarkChanged();
                }
            }
        }

        void OpenMenu(int index)
        {
            XUiC_HudEditorMenu menu = XUiC_HudEditorMenu.Instance;
            if (menu == null) return;
            HudPiece p = HudPieces.All[index];
            HudLayout.Entry e = HudLayout.Get(p.Id);
            var items = new List<XUiC_HudEditorMenu.Item>
            {
                Item(e.Hidden ? "mothuiMenuShow" : "mothuiMenuHide", false, () => Change(p.Id, x => { x.Hidden = !x.Hidden; return x; })),
                Item("mothuiMenuResetPiece", false, () => Change(p.Id, x => new HudLayout.Entry { Scale = 1f, Hidden = x.Hidden, Style = x.Style })),
            };
            switch (p.Id)
            {
                case "buffs":
                    items.Add(Item("mothuiMenuBuffsRow", e.Style == 0, () => Change(p.Id, x => { x.Style = 0; return x; })));
                    items.Add(Item("mothuiMenuBuffsColumn", e.Style == 1, () => Change(p.Id, x => { x.Style = 1; return x; })));
                    break;
                case "xp":
                    items.Add(Item("mothuiMenuXpCard", e.Style == 0, () => Change(p.Id, x => { x.Style = 0; return x; })));
                    items.Add(Item("mothuiMenuXpLine", e.Style == 1, () => Change(p.Id, x => { x.Style = 1; return x; })));
                    break;
                case "held":
                    foreach (var (key, bit) in new[] { ("mothuiMenuHeldIcon", XUiC_HeldItem.HideIcon), ("mothuiMenuHeldQuality", XUiC_HeldItem.HideQuality),
                                                       ("mothuiMenuHeldDurability", XUiC_HeldItem.HideDurability), ("mothuiMenuHeldAmmoType", XUiC_HeldItem.HideAmmoName),
                                                       ("mothuiMenuHeldAmmoCarried", XUiC_HeldItem.HideCarried) })
                    {
                        int b = bit;
                        items.Add(Item(key, (e.Style & b) == 0, () => Change(p.Id, x => { x.Style ^= b; return x; })));
                    }
                    break;
                case "stealth":
                    items.Add(Item("mothuiMenuStealthCrosshair", e.Style == 0, () => Change(p.Id, x => { x.Style = 0; x.X = 0f; x.Y = 0f; return x; })));
                    items.Add(Item("mothuiMenuStealthFree", e.Style == 1, () => Change(p.Id, x => { x.Style = 1; return x; })));
                    break;
            }

            if (p.IsGroup)
            {
                bool column = Groups.Column(p);
                items.Add(Item("mothuiMenuGroupRow", !column, () => Change(p.Id, x => { x.Style &= ~1; return x; })));
                items.Add(Item("mothuiMenuGroupColumn", column, () => Change(p.Id, x => { x.Style |= 1; return x; })));
                foreach (HudPiece member in Groups.Members(Groups.SlotOf(p)))
                {
                    HudPiece m = member;
                    items.Add(new XUiC_HudEditorMenu.Item
                    {
                        Text = string.Format(Localization.Get("mothuiMenuInGroup"), m.DisplayName),
                        Ticked = true,
                        Act = () =>
                        {
                            PushUndo();
                            Groups.Release(m, xui);
                            HudLayout.MarkChanged();
                        },
                    });
                }
            }

            foreach (WidgetOption o in WidgetOptions.For(p.Id)) AddOption(items, o);

            foreach (HudPiece q in HudPieces.All)
                if (q.Host == p.Id || (q.Host != null && HudPieces.Of(q.Host) is HudPiece h && h.Host == p.Id && h.Follows &&
                                       HudLayout.Attached(h)))
                    items.Add(PartItem(q));
            if (p.Host != null) items.Add(PartItem(p));
            menu.Show(NameOf(p), items);
        }

        void AddOption(List<XUiC_HudEditorMenu.Item> items, WidgetOption o)
        {
            int now = WidgetOptions.Index(o);
            if (o.Toggle)
            {
                bool on = (WidgetOptions.Value(o) == "True") != WidgetOptions.Inverted(o);
                items.Add(new XUiC_HudEditorMenu.Item { Text = WidgetOptions.Text(o), Ticked = on, Act = () => Option(o, now == 0 ? 1 : 0) });
            }
            else if (o.Values.Length == 2)
                for (int v = 0; v < 2; v++)
                {
                    int pick = v;
                    items.Add(new XUiC_HudEditorMenu.Item { Text = WidgetOptions.Text(o, pick), Ticked = now == pick, Act = () => Option(o, pick) });
                }
            else items.Add(new XUiC_HudEditorMenu.Item { Text = WidgetOptions.Text(o), Ticked = false, Act = () => Option(o, (now + 1) % o.Values.Length) });
        }

        void Option(WidgetOption o, int value)
        {
            PushUndo();
            WidgetOptions.Set(o, value);
            HudLayout.MarkChanged();
        }

        XUiC_HudEditorMenu.Item PartItem(HudPiece q) => Item(PartKey(q), HudLayout.Attached(q), () =>
        {
            PushUndo();
            if (HudLayout.Attached(q))
            {
                Rect? over = HostViewRect(q);
                HudLayout.Detach(q, xui);
                int i = HudPieces.IndexOf(q.Id);
                if (over.HasValue && Bounds(q, out Rect now))
                {
                    HudLayout.Entry e = HudLayout.Get(q.Id);
                    SetRect(i, now, e, new Rect(over.Value.min, now.size), e.Scale);
                }
                _sel = i;
            }
            else HudLayout.Attach(q);
            HudLayout.MarkChanged();
        });

        static string PartKey(HudPiece q) => "mothuiAttach" + char.ToUpperInvariant(q.Id[0]) + q.Id.Substring(1);

        static XUiC_HudEditorMenu.Item Item(string key, bool ticked, Action act) =>
            new XUiC_HudEditorMenu.Item { Text = Localization.Get(key), Ticked = ticked, Act = act };

        void Change(string id, Func<HudLayout.Entry, HudLayout.Entry> change)
        {
            PushUndo();
            HudLayout.Set(id, change(HudLayout.Get(id)));
            HudLayout.MarkChanged();
        }

        bool OverToolbar()
        {
            GameObject hovered = UICamera.hoveredObject;
            XUiV_Window bar = xui.GetWindow("MothUIHudEditorBar");
            return hovered != null && bar?.UiTransform != null && hovered.transform.IsChildOf(bar.UiTransform);
        }

        int HitPiece(Vector2 m)
        {
            int best = -1;
            float bestArea = float.MaxValue;
            for (int i = 0; i < _rects.Length; i++)
            {
                if (!_shown[i]) continue;
                Rect r = Grow(_rects[i], Outset);
                if (!r.Contains(m)) continue;
                float area = r.width * r.height;
                if (area < bestArea)
                {
                    bestArea = area;
                    best = i;
                }
            }
            return best;
        }

        static int HitCorner(Rect r, Vector2 m)
        {
            r = Grow(r, Outset);
            Vector2[] c = { new Vector2(r.xMin, r.yMax), new Vector2(r.xMax, r.yMax), new Vector2(r.xMin, r.yMin), new Vector2(r.xMax, r.yMin) };
            for (int k = 0; k < 4; k++)
                if (Mathf.Abs(m.x - c[k].x) <= HandleHit && Mathf.Abs(m.y - c[k].y) <= HandleHit) return k;
            return -1;
        }

        static Rect Grow(Rect r, float by) => Rect.MinMaxRect(r.xMin - by, r.yMin - by, r.xMax + by, r.yMax + by);

        void StartDrag(int piece, Mode mode, int corner, Vector2 mouse)
        {
            _mode = mode;
            _drag = piece;
            _corner = corner;
            _moved = false;
            _startMouse = mouse;
            _startRect = _rects[piece];
            _startEntry = HudLayout.Get(HudPieces.All[piece].Id);
            _before = HudLayout.Snapshot();

            if (HudPieces.All[piece].Id == "stealth" && _startEntry.Style == 0) _startEntry.Style = 1;
        }

        void Drag(Vector2 mouse, bool shift)
        {
            Vector2 d = mouse - _startMouse;
            if (!_moved && d.sqrMagnitude < 9f) return;
            if (!_moved)
            {
                _moved = true;
                _undo.Add(new KeyValuePair<Dictionary<string, HudLayout.Entry>, string>(_before, HudLayout.Preset));
                if (_undo.Count > 50) _undo.RemoveAt(0);
            }
            HudPiece p = HudPieces.All[_drag];
            if (_mode == Mode.Move)
            {
                Rect r = _startRect;
                r.position += d;
                _gx = _gy = null;
                if (!shift) Snap(ref r, _drag);
                HudLayout.Entry e = _startEntry;
                Vector2 a = AnchorVector(p, r.position - _startRect.position);
                e.X += a.x;
                e.Y += a.y;
                HudLayout.Set(p.Id, e);
                _lastMouse = mouse;
                _target = CombineTarget(mouse);
            }
            else
            {
                Rect r = _startRect;
                bool left = _corner == 0 || _corner == 2, top = _corner == 0 || _corner == 1;
                var fixedPt = new Vector2(left ? r.xMax : r.xMin, top ? r.yMin : r.yMax);
                float ratio = Mathf.Max(Mathf.Abs(mouse.x - fixedPt.x) / r.width, Mathf.Abs(mouse.y - fixedPt.y) / r.height);
                float step = shift ? FineStep : SizeStep;
                float s = Mathf.Clamp(Mathf.Round(_startEntry.Scale * ratio / step) * step, HudLayout.MinScale, HudLayout.MaxScale);
                s = Mathf.Round(s * 100f) / 100f;
                Vector2 size = r.size * (s / _startEntry.Scale);
                var target = new Rect(new Vector2(left ? fixedPt.x - size.x : fixedPt.x, top ? fixedPt.y : fixedPt.y - size.y), size);
                SetRect(_drag, r, _startEntry, target, s);
            }

            HudLayout.Entry now = HudLayout.Get(HudPieces.All[_drag].Id);
            if (Mathf.Abs(now.X - _startEntry.X) > 0.5f || Mathf.Abs(now.Y - _startEntry.Y) > 0.5f || !Mathf.Approximately(now.Scale, _startEntry.Scale))
                HudLayout.MarkChanged();
        }

        static float NextSize(float scale, float dir, bool shift)
        {
            int pct = Mathf.RoundToInt(scale * 100f);
            int step = shift ? 1 : 5;
            int next = dir > 0 ? (pct / step + 1) * step : ((pct + step - 1) / step - 1) * step;
            return next / 100f;
        }

        void EndDrag()
        {
            int target = _mode == Mode.Move && _moved ? _target : -1;
            _mode = Mode.None;
            _gx = _gy = null;
            _target = -1;
            if (target >= 0) Combine(_drag, target, _lastMouse);
        }

        int CombineTarget(Vector2 m)
        {
            HudPiece d = HudPieces.All[_drag];
            if (!d.IsGroup && !HudPieces.Combinable(d)) return -1;
            int best = -1;
            float bestArea = float.MaxValue;
            for (int i = 0; i < _rects.Length; i++)
            {
                if (i == _drag || !_shown[i]) continue;
                HudPiece q = HudPieces.All[i];
                if (!q.IsGroup && !HudPieces.Combinable(q)) continue;
                Rect r = Grow(_rects[i], Outset);
                if (!r.Contains(m)) continue;
                float area = r.width * r.height;
                if (area < bestArea)
                {
                    bestArea = area;
                    best = i;
                }
            }
            return best;
        }

        void Combine(int dragged, int target, Vector2 m)
        {
            HudPiece d = HudPieces.All[dragged], t = HudPieces.All[target];
            int at;
            if (t.IsGroup)
            {
                bool column = Groups.Column(t);
                at = 0;
                foreach (HudPiece member in Groups.Members(Groups.SlotOf(t)))
                    if (Bounds(member, out Rect r) && (column ? m.y < r.center.y : m.x > r.center.x)) at++;
            }
            else at = m.x > _rects[target].center.x ? 1 : 0;
            if (!Groups.Combine(d, t, at, xui)) return;
            HudLayout.MarkChanged();
            string group = t.IsGroup ? t.Id : "group" + Groups.GroupOf(t);
            _sel = HudPieces.IndexOf(group);
        }

        static string NameOf(HudPiece p) => p.IsGroup ? Groups.Name(p) : p.DisplayName;

        void SetRect(int i, Rect from, HudLayout.Entry entry, Rect target, float s)
        {
            HudPiece p = HudPieces.All[i];
            XUiV_Window w = FirstWindow(p);
            if (w == null) return;
            Transform anchor = w.UiTransform.parent;
            Vector2 pivotA = HudLayout.Pivot(p, xui);
            Vector2 pivot = Local(anchor.TransformPoint(new Vector3(pivotA.x, pivotA.y, 0f)));
            Vector2 offset = EditorVector(p, new Vector2(entry.X, entry.Y));
            Vector2 baseMin = pivot + (from.min - pivot - offset) / entry.Scale;
            Vector2 newOffset = target.min - pivot - (baseMin - pivot) * s;
            Vector2 a = AnchorVector(p, newOffset);
            HudLayout.Set(p.Id, new HudLayout.Entry { X = a.x, Y = a.y, Scale = s, Hidden = entry.Hidden, Style = entry.Style });
        }

        XUiV_Window FirstWindow(HudPiece p)
        {
            foreach (string name in p.Windows)
            {
                XUiV_Window w = xui.GetWindow(name);
                if (w?.UiTransform != null) return w;
            }
            return null;
        }

        Vector2 AnchorVector(HudPiece p, Vector2 v)
        {
            Transform anchor = FirstWindow(p)?.UiTransform.parent;
            if (anchor == null) return v;
            Vector3 a = anchor.InverseTransformVector(Me.TransformVector(new Vector3(v.x, v.y, 0f)));
            return new Vector2(a.x, a.y);
        }

        Vector2 EditorVector(HudPiece p, Vector2 v)
        {
            Transform anchor = FirstWindow(p)?.UiTransform.parent;
            if (anchor == null) return v;
            Vector3 a = Me.InverseTransformVector(anchor.TransformVector(new Vector3(v.x, v.y, 0f)));
            return new Vector2(a.x, a.y);
        }

        void Snap(ref Rect r, int self)
        {
            float w = r.width, h = r.height;
            var xs = new List<Vector2>
            {
                new Vector2(_screen.xMin + Margin, _screen.xMin + Margin),
                new Vector2(_screen.xMax - Margin - w, _screen.xMax - Margin),
                new Vector2(_screen.center.x - w / 2f, _screen.center.x),
            };
            var ys = new List<Vector2>
            {
                new Vector2(_screen.yMin + Margin, _screen.yMin + Margin),
                new Vector2(_screen.yMax - Margin - h, _screen.yMax - Margin),
                new Vector2(_screen.center.y - h / 2f, _screen.center.y),
            };
            for (int j = 0; j < _rects.Length; j++)
            {
                if (j == self || !_shown[j] || HudLayout.Get(HudPieces.All[j].Id).Hidden) continue;
                Rect o = _rects[j];
                xs.Add(new Vector2(o.xMin, o.xMin));
                xs.Add(new Vector2(o.xMax - w, o.xMax));
                xs.Add(new Vector2(o.xMax + Gap, o.xMax + Gap));
                xs.Add(new Vector2(o.xMin - Gap - w, o.xMin - Gap));
                xs.Add(new Vector2(o.center.x - w / 2f, o.center.x));
                ys.Add(new Vector2(o.yMin, o.yMin));
                ys.Add(new Vector2(o.yMax - h, o.yMax));
                ys.Add(new Vector2(o.yMax + Gap, o.yMax + Gap));
                ys.Add(new Vector2(o.yMin - Gap - h, o.yMin - Gap));
                ys.Add(new Vector2(o.center.y - h / 2f, o.center.y));
            }
            float bx = SnapRange + 1f, by = SnapRange + 1f;
            Vector2? sx = null, sy = null;
            foreach (Vector2 c in xs)
            {
                float e = Mathf.Abs(c.x - r.x);
                if (e < bx) { bx = e; sx = c; }
            }
            foreach (Vector2 c in ys)
            {
                float e = Mathf.Abs(c.x - r.y);
                if (e < by) { by = e; sy = c; }
            }
            if (sx.HasValue && bx <= SnapRange) { r.x = sx.Value.x; _gx = sx.Value.y; }
            if (sy.HasValue && by <= SnapRange) { r.y = sy.Value.x; _gy = sy.Value.y; }
        }

        void PushUndo()
        {
            _undo.Add(new KeyValuePair<Dictionary<string, HudLayout.Entry>, string>(HudLayout.Snapshot(), HudLayout.Preset));
            if (_undo.Count > 50) _undo.RemoveAt(0);
        }

        internal bool CanUndo => _undo.Count > 0;

        internal void Undo()
        {
            if (_undo.Count == 0) return;
            KeyValuePair<Dictionary<string, HudLayout.Entry>, string> last = _undo[_undo.Count - 1];
            _undo.RemoveAt(_undo.Count - 1);
            HudLayout.Restore(last.Key, last.Value);
        }

        internal void ResetAll()
        {
            PushUndo();
            HudLayout.Restore(new Dictionary<string, HudLayout.Entry>(), "Default");
            SetStatus("mothuiEditorResetDone");
        }

        static readonly string[] Presets = { "Default", "Compact", "Minimal" };
        static readonly string[] MinimalHides = { "food", "water", "xp", "buffs", "topstats", "quest", "minimap" };

        internal void NextPreset(int step = 1)
        {
            var all = new List<string>(Presets);
            all.AddRange(HudLayout.SavedPresets());
            int i = all.IndexOf(HudLayout.Preset);
            if (i < 0) i = step > 0 ? -1 : 0;

            for (int k = 1; k <= all.Count; k++)
            {
                string name = all[((i + step * k) % all.Count + all.Count) % all.Count];
                if (IsBuiltIn(name) || HudLayout.ReadPreset(name, out _, out _) || k == all.Count)
                {
                    ApplyPreset(name);
                    return;
                }
            }
        }

        internal static bool IsBuiltIn(string name) => HudLayout.IsBuiltIn(name);

        internal void OpenLoadMenu()
        {
            XUiC_HudEditorMenu menu = XUiC_HudEditorMenu.Instance;
            if (menu == null) return;
            var names = new List<string>(Presets);
            names.AddRange(HudLayout.SavedPresets());
            var items = new List<XUiC_HudEditorMenu.Item>();
            foreach (string n in names)
            {
                string name = n;
                string text = Localization.Exists("mothuiPreset" + name) ? Localization.Get("mothuiPreset" + name) : name;
                items.Add(new XUiC_HudEditorMenu.Item { Text = text, Ticked = name == HudLayout.Preset, Act = () => ApplyPreset(name) });
            }
            menu.Show(Localization.Get("mothuiEditorLoad"), items);
        }

        internal void SavePreset(string name)
        {
            name = HudLayout.SafeName(name);
            if (name.Length == 0 && !IsBuiltIn(HudLayout.Preset)) name = HudLayout.Preset;
            if (name.Length == 0 || IsBuiltIn(name))
            {
                SetStatus("mothuiEditorNeedName");
                return;
            }
            if (HudLayout.SavePreset(name)) SetStatus("mothuiEditorSaved", name);
            else SetStatus("mothuiEditorSaveFailed", name);
        }

        internal void DeletePreset()
        {
            string name = HudLayout.Preset;
            if (IsBuiltIn(name) || !HudLayout.DeletePreset(name))
            {
                SetStatus("mothuiEditorNotSaved");
                return;
            }
            HudLayout.Preset = "Custom";
            SetStatus("mothuiEditorDeleted", name);
        }

        internal void OpenFolder()
        {
            try
            {
                System.IO.Directory.CreateDirectory(HudLayout.PresetDir);
                Application.OpenURL("file:///" + HudLayout.PresetDir.Replace('\\', '/'));
                SetStatus("mothuiEditorFolder");
            }
            catch (Exception e)
            {
                Log.Warning("[MothUI] the presets folder could not be opened: " + e.Message);
            }
        }

        void AutoSave()
        {
            if (!Config.HudAutosave || _mode != Mode.None || HudLayout.Edits == _savedEdits) return;
            _savedEdits = HudLayout.Edits;
            bool own = !IsBuiltIn(HudLayout.Preset);
            if (own && !_justLoaded)
            {
                if (HudLayout.SavePreset(HudLayout.Preset)) SetStatus("mothuiEditorAutosaved", HudLayout.Preset);
                else SetStatus("mothuiEditorSaveFailed", HudLayout.Preset);
            }
            else HudLayout.Save();
            _justLoaded = false;
        }

        void ApplyPreset(string name)
        {
            PushUndo();
            _justLoaded = true;
            if (!IsBuiltIn(name))
            {
                if (HudLayout.ReadPreset(name, out Dictionary<string, HudLayout.Entry> saved, out Dictionary<string, HudLayout.Base> bases))
                    HudLayout.Restore(saved, name, bases);
                else SetStatus("mothuiEditorSaveFailed", name);
                _sel = -1;
                return;
            }
            HudLayout.Restore(new Dictionary<string, HudLayout.Entry>(), name);
            if (name == "Minimal")
            {
                foreach (string id in MinimalHides) HudLayout.Set(id, new HudLayout.Entry { Scale = 1f, Hidden = true });
            }
            else if (name == "Compact")
            {
                Measure();
                for (int i = 0; i < HudPieces.All.Length; i++)
                {
                    if (!_shown[i]) continue;
                    XUiV_Window w = FirstWindow(HudPieces.All[i]);
                    string anchor = (w?.Anchor ?? "").ToLowerInvariant();
                    Rect r = _rects[i];
                    const float s = 0.85f;
                    Vector2 size = r.size * s;
                    float x = anchor.Contains("left") ? r.xMin : anchor.Contains("right") ? r.xMax - size.x : r.center.x - size.x / 2f;
                    float y = anchor.Contains("bottom") ? r.yMin : anchor.Contains("top") ? r.yMax - size.y : r.center.y - size.y / 2f;
                    SetRect(i, r, HudLayout.Entry.Default, new Rect(x, y, size.x, size.y), s);
                }
            }
            HudLayout.Preset = name;
            _sel = -1;
        }

        internal void CopyCode()
        {
            GUIUtility.systemCopyBuffer = HudLayout.Encode();
            SetStatus("mothuiEditorCopied");
        }

        internal void PasteCode()
        {
            if (!HudLayout.Decode(GUIUtility.systemCopyBuffer, out Dictionary<string, HudLayout.Entry> layout, out Dictionary<string, HudLayout.Base> bases))
            {
                SetStatus("mothuiEditorBadCode");
                return;
            }
            PushUndo();
            HudLayout.Restore(layout, "Custom", bases);
            SetStatus("mothuiEditorPasted");
        }

        internal void Done() => xui.playerUI.windowManager.Close(GroupName);

        internal void OpenSettings()
        {
            _toSettings = true;
            xui.playerUI.windowManager.Close(GroupName);
            if (!GearsLink.Open(xui, GroupName))
            {
                _toSettings = false;
                xui.playerUI.windowManager.Open(GroupName, _bModal: true);
                SetStatus("mothuiEditorNoGears");
            }
        }

        void SetStatus(string key, string arg = null)
        {
            Status = arg == null ? Localization.Get(key) : string.Format(Localization.Get(key), arg);
            _statusUntil = Time.unscaledTime + 3f;
        }

        internal string StatusNow => Time.unscaledTime < _statusUntil ? Status : "";

        bool _peek;

        bool Peek()
        {
            bool peek = _mode == Mode.None && Input.GetKey(KeyCode.Tab);
            if (peek == _peek) return peek;
            _peek = peek;
            HudLayout.Peek = peek;
            if (peek)
            {
                foreach (XUiC_HudEditorFrame f in _frames) f.Hide();
                if (_guideX != null) _guideX.IsVisible = false;
                if (_guideY != null) _guideY.IsVisible = false;
                XUiC_HudEditorMenu.Instance?.Hide();
                Messages.Unpin(SampleKey);
            }
            else Messages.Pin(SampleKey, Localization.Get("mothuiEditorSample"));
            XUiV_Window bar = xui.GetWindow("MothUIHudEditorBar");
            if (bar != null && bar.IsVisible == peek) bar.IsVisible = !peek;
            return peek;
        }

        void Draw()
        {
            Color accent = Config.Accent;
            bool busy = _mode != Mode.None && _moved;
            int k = 0;

            bool selShown = _sel >= 0 && _sel < _rects.Length && _shown[_sel];
            int room = _frames.Count - (selShown ? 1 : 0);
            for (int i = 0; i < _rects.Length && k < room; i++)
                if (_shown[i] && i != _sel) Frame(i, ref k, busy, accent);
            if (selShown && k < _frames.Count) Frame(_sel, ref k, busy, accent);
            for (; k < _frames.Count; k++) _frames[k].Hide();
            Guide(_guideX, _gx, true, accent);
            Guide(_guideY, _gy, false, accent);
        }

        void Frame(int i, ref int k, bool busy, Color accent)
        {
            HudPiece p = HudPieces.All[i];
            HudLayout.Entry e = HudLayout.Get(p.Id);
            bool sel = i == _sel, joins = busy && _mode == Mode.Move && i == _target;
            string label = NameOf(p);
            if (sel) label += "  ·  " + Mathf.RoundToInt(e.Scale * 100f) + "%";
            if (e.Hidden) label += "  ·  " + Localization.Get("mothuiEditorHidden");
            if (joins) label = NameOf(p) + "  ·  " + Localization.Get("mothuiEditorCombine");
            _frames[k++].Show(Grow(_rects[i], Outset), label, sel || joins, e.Hidden, accent, !busy || _mode == Mode.Corner && i == _drag || joins);
        }

        void Guide(XUiV_Sprite s, float? at, bool vertical, Color accent)
        {
            if (s == null) return;
            bool show = at.HasValue;
            if (s.IsVisible != show) s.IsVisible = show;
            if (!show) return;
            s.Color = accent;
            Vector2i pos = vertical ? new Vector2i(Mathf.RoundToInt(at.Value) - 1, Mathf.RoundToInt(_screen.yMax))
                                    : new Vector2i(Mathf.RoundToInt(_screen.xMin), Mathf.RoundToInt(at.Value) + 1);
            Vector2i size = vertical ? new Vector2i(2, Mathf.RoundToInt(_screen.height)) : new Vector2i(Mathf.RoundToInt(_screen.width), 2);
            if (s.Position != pos) s.Position = pos;
            if (s.Size != size) s.Size = size;
        }
    }

    public class XUiC_HudEditorFrame : XUiController
    {
        static readonly Color Line = new Color(1f, 1f, 1f, 0.6f), Ghost = new Color(1f, 1f, 1f, 0.3f);
        static readonly Color ChipText = new Color32(17, 19, 22, 255);

        XUiV_Sprite _t, _b, _l, _r, _chip;
        XUiV_Label _text;
        readonly XUiV_Sprite[] _outer = new XUiV_Sprite[4], _inner = new XUiV_Sprite[4];

        public override void Init()
        {
            base.Init();
            _t = S("t"); _b = S("b"); _l = S("l"); _r = S("r"); _chip = S("chip");
            _text = GetChildById("chiptext")?.ViewComponent as XUiV_Label;
            for (int k = 0; k < 4; k++)
            {
                _outer[k] = S("h" + k);
                _inner[k] = S("i" + k);
            }
        }

        XUiV_Sprite S(string id) => GetChildById(id)?.ViewComponent as XUiV_Sprite;

        public void Hide()
        {
            if (ViewComponent.IsVisible) ViewComponent.IsVisible = false;
        }

        public void Show(Rect r, string label, bool selected, bool hidden, Color accent, bool chip = true)
        {
            if (!ViewComponent.IsVisible) ViewComponent.IsVisible = true;
            int x = Mathf.RoundToInt(r.xMin), y = Mathf.RoundToInt(r.yMax), w = Mathf.RoundToInt(r.width), h = Mathf.RoundToInt(r.height);
            var at = new Vector2i(x, y);
            if (ViewComponent.Position != at) ViewComponent.Position = at;
            int lw = selected ? 2 : 1;
            Color c = selected ? accent : hidden ? Ghost : Line;
            Set(_t, 0, 0, w, lw, c);
            Set(_b, 0, -h + lw, w, lw, c);
            Set(_l, 0, 0, lw, h, c);
            Set(_r, w - lw, 0, lw, h, c);

            if (_text != null && _text.IsVisible != chip) _text.IsVisible = chip;
            if (_chip != null && _chip.IsVisible != chip) _chip.IsVisible = chip;
            if (_text != null)
            {
                if (_text.Text != label) _text.Text = label;
                _text.Color = selected ? Color.white : ChipText;
                var tp = new Vector2i(16, 13);
                if (_text.Position != tp) _text.Position = tp;
            }
            int chipW = Mathf.RoundToInt(_text?.label != null ? _text.label.printedSize.x : 80f) + 16;
            Set(_chip, 8, 14, chipW, 20, selected ? accent : hidden ? new Color(0.85f, 0.85f, 0.85f, 0.7f) : Color.white);

            Vector2i[] corners = { new Vector2i(0, 0), new Vector2i(w, 0), new Vector2i(0, -h), new Vector2i(w, -h) };
            for (int k = 0; k < 4; k++)
            {
                if (_outer[k] == null || _inner[k] == null) continue;
                if (_outer[k].IsVisible != selected) _outer[k].IsVisible = selected;
                if (_inner[k].IsVisible != selected) _inner[k].IsVisible = selected;
                if (!selected) continue;
                Set(_outer[k], corners[k].x - 7, corners[k].y + 7, 14, 14, accent);
                Set(_inner[k], corners[k].x - 5, corners[k].y + 5, 10, 10, Color.white);
            }
        }

        static void Set(XUiV_Sprite s, int x, int y, int w, int h, Color c)
        {
            if (s == null) return;
            var p = new Vector2i(x, y);
            if (s.Position != p) s.Position = p;
            var z = new Vector2i(Mathf.Max(1, w), Mathf.Max(1, h));
            if (s.Size != z) s.Size = z;
            if (s.Color != c) s.Color = c;
        }
    }

    public class XUiC_HudEditorBar : XUiController
    {
        static readonly Color Normal = new Color(1f, 1f, 1f, 0.09f), Hover = new Color(1f, 1f, 1f, 0.22f);
        static bool _folded;

        XUiV_Label _preset, _hint, _title, _autosave;
        XUiV_Sprite _doneBg, _eye;
        XUiController _undo, _content;
        XUiC_TextInput _name;
        XUiView _grip;
        bool _dragging;
        Vector3 _dragFrom;
        Vector2i _dragStart;
        const string PrefX = "MothUI.EditorBar.x", PrefY = "MothUI.EditorBar.y";

        public override void Init()
        {
            base.Init();
            Hook("btnUndo", null, _ => XUiC_HudEditor.Instance?.Undo());
            Hook("btnReset", null, _ => XUiC_HudEditor.Instance?.ResetAll());
            Hook("btnPreset", null, b => XUiC_HudEditor.Instance?.NextPreset(b == -2 || b == 1 ? -1 : 1));
            Hook("btnCopy", null, _ => XUiC_HudEditor.Instance?.CopyCode());
            Hook("btnPaste", null, _ => XUiC_HudEditor.Instance?.PasteCode());
            Hook("btnDone", "mothuiEditorDone", _ => XUiC_HudEditor.Instance?.Done());
            Hook("btnSave", null, _ => XUiC_HudEditor.Instance?.SavePreset(_name?.Text ?? ""));
            Hook("btnLoad", null, _ => XUiC_HudEditor.Instance?.OpenLoadMenu());
            Hook("btnDelete", null, _ => XUiC_HudEditor.Instance?.DeletePreset());
            Hook("btnFolder", null, _ => XUiC_HudEditor.Instance?.OpenFolder());
            Hook("btnSettings", null, _ => XUiC_HudEditor.Instance?.OpenSettings());
            Hook("btnAutosave", null, _ => MothGears.SetGlobal("HudAutosave", (!Config.HudAutosave).ToString()));
            _autosave = GetChildById("btnAutosave")?.GetChildById("text")?.ViewComponent as XUiV_Label;
            _undo = GetChildById("btnUndo");
            _preset = GetChildById("btnPreset")?.GetChildById("text")?.ViewComponent as XUiV_Label;
            _hint = GetChildById("hint")?.ViewComponent as XUiV_Label;
            _title = GetChildById("title")?.ViewComponent as XUiV_Label;
            _doneBg = GetChildById("btnDone")?.GetChildById("bg")?.ViewComponent as XUiV_Sprite;
            _name = GetChildById("presetName") as XUiC_TextInput ?? GetChildById("presetName")?.GetChildByType<XUiC_TextInput>();
            _content = GetChildById("barcontent");
            _grip = GetChildById("mui_grip")?.ViewComponent;
            XUiController eye = GetChildById("btnEye");
            _eye = eye?.GetChildById("icon")?.ViewComponent as XUiV_Sprite;
            if (eye != null)
            {
                eye.OnPress += (_sender, _button) => Fold(!_folded);
                eye.OnHover += (_sender, _over) =>
                {
                    if (_sender.GetChildById("bg")?.ViewComponent is XUiV_Sprite bg) bg.Color = _over ? new Color(0.17f, 0.18f, 0.2f, 0.96f) : new Color(0.055f, 0.06f, 0.067f, 0.94f);
                };
            }
        }

        public override void OnOpen()
        {
            base.OnOpen();
            Fold(_folded);
            if (_name != null && !XUiC_HudEditor.IsBuiltIn(HudLayout.Preset)) _name.Text = HudLayout.Preset;

            if (PlayerPrefs.HasKey(PrefX) && ViewComponent is XUiV_Window w)
                Place(w, new Vector2i(PlayerPrefs.GetInt(PrefX), PlayerPrefs.GetInt(PrefY)));
        }

        void Fold(bool folded)
        {
            _folded = folded;
            if (_content?.ViewComponent != null && _content.ViewComponent.IsVisible == folded) _content.ViewComponent.IsVisible = !folded;
            if (_eye != null) _eye.SpriteName = folded ? "mui_n_eyeoff" : "mui_n_eye";
        }

        void Hook(string id, string key, Action<int> action)
        {
            XUiController button = GetChildById(id);
            if (button == null) return;
            if (key != null && button.GetChildById("text")?.ViewComponent is XUiV_Label label) label.Text = Localization.Get(key);
            button.OnPress += (_sender, _button) => action(_button);
            if (id != "btnDone")
                button.OnHover += (_sender, _over) =>
                {
                    if (_sender.GetChildById("bg")?.ViewComponent is XUiV_Sprite bg) bg.Color = _over ? Hover : Normal;
                };
        }

        void Drag()
        {
            if (!(ViewComponent is XUiV_Window w) || w.UiTransform?.parent == null) return;
            Vector3 mouse = XUiC_CraftTab.Mouse(xui);
            Transform anchor = w.UiTransform.parent;
            if (_dragging)
            {
                if (!Input.GetMouseButton(0))
                {
                    _dragging = false;
                    PlayerPrefs.SetInt(PrefX, w.Position.x);
                    PlayerPrefs.SetInt(PrefY, w.Position.y);
                    PlayerPrefs.Save();
                    return;
                }
                Vector3 d = anchor.InverseTransformPoint(mouse) - _dragFrom;
                Place(w, new Vector2i(_dragStart.x + Mathf.RoundToInt(d.x), _dragStart.y + Mathf.RoundToInt(d.y)));
            }
            else if (Input.GetMouseButtonDown(0) && XUiC_CraftTab.Hit(_grip, mouse))
            {
                _dragging = true;
                _dragFrom = anchor.InverseTransformPoint(mouse);
                _dragStart = w.Position;
            }
        }

        void Place(XUiV_Window w, Vector2i at)
        {
            Vector2i screen = xui.GetXUiScreenSize();

            at = new Vector2i(Mathf.Clamp(at.x, -screen.x / 2 + 50, screen.x / 2 - w.Size.x), Mathf.Clamp(at.y, w.Size.y, screen.y));
            if (w.Position != at) w.Position = at;
            w.UiTransform.localPosition = new Vector3(at.x, at.y, w.UiTransform.localPosition.z);
        }

        public override void Update(float _dt)
        {
            base.Update(_dt);
            Drag();
            Color accent = Config.Accent;
            if (_title != null && _title.Color != accent) _title.Color = accent;
            if (_doneBg != null && _doneBg.Color != accent) _doneBg.Color = accent;
            if (_preset != null)
            {
                string p = HudLayout.Preset;
                string name = Localization.Exists("mothuiPreset" + p) ? Localization.Get("mothuiPreset" + p) : p;
                if (HudLayout.Changed) name += Localization.Get("mothuiEditorChangedMark");
                string text = string.Format(Localization.Get("mothuiEditorPreset"), name);
                if (_preset.Text != text) _preset.Text = text;
            }
            if (_autosave != null)
            {
                string text = Localization.Get(Config.HudAutosave ? "mothuiEditorAutosaveOn" : "mothuiEditorAutosaveOff");
                if (_autosave.Text != text) _autosave.Text = text;
                Color c = Config.HudAutosave ? Color.white : new Color(0.945f, 0.953f, 0.961f, 0.55f);
                if (_autosave.Color != c) _autosave.Color = c;
            }
            if (_undo?.ViewComponent is XUiView uv)
            {
                bool can = XUiC_HudEditor.Instance?.CanUndo ?? false;
                Color c = can ? new Color(0.945f, 0.953f, 0.961f, 1f) : new Color(0.945f, 0.953f, 0.961f, 0.35f);
                if (_undo.GetChildById("text")?.ViewComponent is XUiV_Label ul && ul.Color != c) ul.Color = c;
                if (_undo.GetChildById("icon")?.ViewComponent is XUiV_Sprite ui && ui.Color != c) ui.Color = c;
            }
            if (_hint != null)
            {
                string status = XUiC_HudEditor.Instance?.StatusNow ?? "";
                string text = status.Length > 0 ? status : Localization.Get("mothuiEditorHint");
                if (_hint.Text != text) _hint.Text = text;
            }
        }
    }

    [HarmonyPatch(typeof(XUiC_InGameMenuWindow), nameof(XUiC_InGameMenuWindow.Init))]
    public static class EditHudButton
    {
        public static void Postfix(XUiC_InGameMenuWindow __instance)
        {
            XUiC_SimpleButton button = __instance.GetChildById("btnMothUIEditHud")?.GetChildByType<XUiC_SimpleButton>();
            if (button == null) return;
            button.OnPressed += (_sender, _mouseButton) =>
            {
                __instance.continueGamePause = true;
                __instance.xui.playerUI.windowManager.Close(__instance.windowGroup);
                XUiC_HudEditor.Open(__instance.xui, true);
            };
        }
    }
}
