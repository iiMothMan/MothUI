using System;
using System.Collections.Generic;
using UnityEngine;

namespace MothUI
{
    public class XUiC_Minimap : XUiController
    {
        const int Px = 192;
        const int Tile = 512;
        const float View = 188f;
        const float Edge = 6f;
        const int Marks = 40, Dots = 16;
        readonly HashSet<int> _marked = new HashSet<int>();
        static readonly float[] ZoomSteps = { 0.5f, 0.75f, 1f, 1.5f, 2f };
        int _zoomStep = 2;
        float _zoom = 1f;
        int _tileK = 1;

        XUiView _root, _roundBack, _roundRim, _squareBack, _squareRim, _north;
        XUiV_Texture _map;
        XUiV_Sprite _arrow;
        readonly XUiV_Sprite[] _marks = new XUiV_Sprite[Marks], _dots = new XUiV_Sprite[Dots];

        Texture2D _tex;
        readonly Color32[] _pixels = new Color32[Px * Px];
        readonly byte[] _mask = new byte[Px * Px];
        Color32[] _tile;
        int _tileX0, _tileZ0;
        Vector2 _tilePos;
        float _tileAt = -100f, _drawnHeading = 999f, _drawnRange = -1f;
        Vector2 _drawnPos = new Vector2(float.MaxValue, 0f);
        bool _maskRound, _maskMade, _drawnRound;

        public override void Init()
        {
            base.Init();
            _root = V("mui_maproot");
            _map = V("mui_map") as XUiV_Texture;
            _roundBack = V("mui_roundback");
            _roundRim = V("mui_roundrim");
            _squareBack = V("mui_squareback");
            _squareRim = V("mui_squarerim");
            _north = V("mui_mapnorth");
            _arrow = V("mui_maparrow") as XUiV_Sprite;
            for (int i = 0; i < Marks; i++) _marks[i] = V("mui_mk" + i) as XUiV_Sprite;
            for (int i = 0; i < Dots; i++) _dots[i] = V("mui_en" + i) as XUiV_Sprite;
        }

        XUiView V(string id) => GetChildById(id)?.ViewComponent;

        public override void Cleanup()
        {
            base.Cleanup();
            if (_tex != null) UnityEngine.Object.Destroy(_tex);
            _tex = null;
        }

        public override void Update(float _dt)
        {
            base.Update(_dt);
            EntityPlayerLocal player = xui.playerUI?.entityPlayer;
            bool show = Config.Minimap && player != null && !player.IsDead() && xui.playerUI.windowManager.IsHUDEnabled()
                        && player.ChunkObserver?.mapDatabase != null;
            if (_root == null || _map == null) return;
            if (_root.IsVisible != show) _root.IsVisible = show;
            if (!show) return;

            try
            {
                Entity body = player.AttachedToEntity != null ? player.AttachedToEntity : player;
                Vector3 p = body.GetPosition();
                var pos = new Vector2(p.x, p.z);
                float heading = Config.MinimapRotate && player.playerCamera != null ? player.playerCamera.transform.eulerAngles.y : 0f;
                if (!xui.playerUI.windowManager.IsInputActive() && !xui.playerUI.windowManager.IsModalWindowOpen())
                    _zoomStep = Mathf.Clamp(_zoomStep - MinimapZoomKeys.Step(), 0, ZoomSteps.Length - 1);
                float goal = ZoomSteps[_zoomStep];
                _zoom = Mathf.Abs(_zoom - goal) < 0.002f ? goal : Mathf.Lerp(_zoom, goal, 1f - Mathf.Exp(-12f * Time.unscaledDeltaTime));
                float range = Mathf.Clamp(Config.MinimapRange * _zoom, 20f, 600f);

                Shape();

                int k = range <= 120f ? 1 : range <= 260f ? 2 : 4;
                float half = Tile * k / 2f;

                float every = (pos - _tilePos).sqrMagnitude > 16f ? 3f : 15f;
                if (_tile == null || k != _tileK || Time.unscaledTime - _tileAt > every ||
                    Mathf.Abs(pos.x - (_tileX0 + half)) > half - range * 1.5f ||
                    Mathf.Abs(pos.y - (_tileZ0 + half)) > half - range * 1.5f)
                    BuildTile(player, pos, k);
                if (Mathf.Abs(Mathf.DeltaAngle(heading, _drawnHeading)) > 0.2f || (pos - _drawnPos).sqrMagnitude > 0.04f ||
                    range != _drawnRange || _drawnRound != Config.MinimapRound || Time.unscaledTime - _tileAt < 0.05f)
                    Draw(pos, heading, range);

                if (_arrow?.UiTransform != null)
                {
                    if (_arrow.Color != Config.Accent) _arrow.Color = Config.Accent;
                    float turn = Config.MinimapRotate ? 0f : -(player.playerCamera != null ? player.playerCamera.transform.eulerAngles.y : 0f);
                    _arrow.UiTransform.localRotation = Quaternion.Euler(0f, 0f, turn);
                }
                if (_north != null)
                {
                    Vector2 n = ToView(new Vector2(0f, 1f), heading, 1f);
                    Vector2 at = Rim(n * 1000f, Config.MinimapRound, -4f);
                    _north.Position = new Vector2i(Mathf.RoundToInt(100f + at.x), Mathf.RoundToInt(-100f + at.y));
                }
                PlaceMarks(player, pos, heading, range);
            }
            catch (Exception e)
            {
                Log.Warning("[MothUI] minimap: " + e.Message);
                _tile = null;
                _tileAt = Time.unscaledTime;
            }
        }

        void Shape()
        {
            bool round = Config.MinimapRound;
            if (_roundBack != null && _roundBack.IsVisible != round) _roundBack.IsVisible = round;
            if (_roundRim != null && _roundRim.IsVisible != round) _roundRim.IsVisible = round;
            if (_squareBack != null && _squareBack.IsVisible == round) _squareBack.IsVisible = !round;
            if (_squareRim != null && _squareRim.IsVisible == round) _squareRim.IsVisible = !round;
            if (_maskMade && _maskRound == round) return;
            _maskMade = true;
            _maskRound = round;
            float c = (Px - 1) / 2f, r = Px / 2f - 0.5f, corner = 14f;
            for (int j = 0; j < Px; j++)
                for (int i = 0; i < Px; i++)
                {
                    float d;
                    if (round) d = r - Mathf.Sqrt((i - c) * (i - c) + (j - c) * (j - c));
                    else
                    {
                        float qx = Mathf.Abs(i - c) - (r - corner), qy = Mathf.Abs(j - c) - (r - corner);
                        float outside = Mathf.Sqrt(Mathf.Max(qx, 0f) * Mathf.Max(qx, 0f) + Mathf.Max(qy, 0f) * Mathf.Max(qy, 0f));
                        d = corner - outside - Mathf.Min(Mathf.Max(qx, qy), 0f);
                    }
                    _mask[j * Px + i] = (byte)(Mathf.Clamp01(d) * 255f);
                }
        }

        void BuildTile(EntityPlayerLocal player, Vector2 pos, int k)
        {
            _tileAt = Time.unscaledTime;
            _tilePos = pos;
            _tileK = k;
            if (_tile == null) _tile = new Color32[Tile * Tile];
            int span = Tile * k;
            _tileX0 = (Mathf.FloorToInt(pos.x) >> 4 << 4) - span / 2;
            _tileZ0 = (Mathf.FloorToInt(pos.y) >> 4 << 4) - span / 2;
            IMapChunkDatabase db = player.ChunkObserver.mapDatabase;
            int per = 16 / k, chunks = span / 16, cx0 = _tileX0 >> 4, cz0 = _tileZ0 >> 4;
            var clear = new Color32(0, 0, 0, 0);
            for (int cz = 0; cz < chunks; cz++)
                for (int cx = 0; cx < chunks; cx++)
                {
                    ushort[] colors = db.GetMapColors(WorldChunkCache.MakeChunkKey(cx0 + cx, cz0 + cz));
                    int baseIndex = cz * per * Tile + cx * per;
                    for (int b = 0; b < per; b++)
                        for (int a = 0; a < per; a++)
                        {
                            int at = baseIndex + b * Tile + a;
                            if (colors == null) { _tile[at] = clear; continue; }
                            Color32 c = Utils.FromColor5To32(colors[b * k * 16 + a * k]);
                            _tile[at] = new Color32((byte)(c.r * 0.86f), (byte)(c.g * 0.86f), (byte)(c.b * 0.86f), 255);
                        }
                }
        }

        void Draw(Vector2 pos, float heading, float range)
        {
            _drawnHeading = heading;
            _drawnPos = pos;
            _drawnRange = range;
            _drawnRound = Config.MinimapRound;
            if (_tex == null)
            {
                _tex = new Texture2D(Px, Px, TextureFormat.RGBA32, false) { name = "MothUI.Minimap", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
                _map.Texture = _tex;
            }
            float s = range / (Px / 2f) / _tileK;
            float rad = heading * Mathf.Deg2Rad, cos = Mathf.Cos(rad), sin = Mathf.Sin(rad);
            float c = (Px - 1) / 2f;
            float ox = (pos.x - _tileX0) / _tileK, oz = (pos.y - _tileZ0) / _tileK;

            float stepXi = s * cos, stepZi = -s * sin, stepXj = s * sin, stepZj = s * cos;
            for (int j = 0; j < Px; j++)
            {
                float dy = j - c;
                float wx = ox + (-c) * stepXi + dy * stepXj, wz = oz + (-c) * stepZi + dy * stepZj;
                int row = j * Px;
                for (int i = 0; i < Px; i++, wx += stepXi, wz += stepZi)
                {
                    byte m = _mask[row + i];
                    int tx = (int)wx, tz = (int)wz;
                    if (m == 0 || tx < 0 || tz < 0 || tx >= Tile || tz >= Tile)
                    {
                        _pixels[row + i] = default;
                        continue;
                    }
                    Color32 t = _tile[tz * Tile + tx];
                    t.a = (byte)(t.a * m / 255);
                    _pixels[row + i] = t;
                }
            }
            _tex.SetPixels32(_pixels);
            _tex.Apply(false);
        }

        static Vector2 ToView(Vector2 offset, float heading, float perMetre)
        {
            float rad = heading * Mathf.Deg2Rad, cos = Mathf.Cos(rad), sin = Mathf.Sin(rad);
            return new Vector2(offset.x * cos - offset.y * sin, offset.x * sin + offset.y * cos) * perMetre;
        }

        static Vector2 Rim(Vector2 v, bool round, float inset)
        {
            float r = View / 2f + inset;
            if (round) return v.sqrMagnitude > r * r ? v.normalized * r : v;
            float m = Mathf.Max(Mathf.Abs(v.x), Mathf.Abs(v.y));
            return m > r ? v * (r / m) : v;
        }

        static bool Inside(Vector2 v, bool round, float inset)
        {
            float r = View / 2f + inset;
            return round ? v.sqrMagnitude <= r * r : Mathf.Abs(v.x) <= r && Mathf.Abs(v.y) <= r;
        }

        enum Kind { None, Waypoint, Home, Party, Creature, ModMark }

        static readonly HashSet<string> GameClasses = new HashSet<string>
        {
            "player", "spear", "NOJunkDrone", "junk_turret", "junk_sledge", "zombie", "clear_sleeper", "sleeper_volume",
            "editor_quest_loot_container", "editor_block_trigger",
        };

        static Kind KindOf(NavObject nav)
        {
            if (nav.TrackType == NavObject.TrackTypes.Entity && (nav.TrackedEntity is EntityEnemy || nav.TrackedEntity is EntityAnimal))
                return Kind.Creature;
            string name = nav.NavObjectClass.NavObjectClassName;
            Kind kind = KindOf(name);
            if (kind != Kind.None || string.IsNullOrEmpty(name) || GameClasses.Contains(name) ||
                name.StartsWith("twitch_", StringComparison.Ordinal) || name.StartsWith("animaltracking_", StringComparison.Ordinal))
                return kind;
            return Kind.ModMark;
        }

        static Kind KindOf(string name)
        {
            switch (name)
            {
                case "waypoint": case "quick_waypoint": case "waypoint_invite": case "quest": case "rally": case "go_to_trader":
                case "return_to_trader": case "fetch_container": case "quest_switch": case "restore_power": case "treasure":
                case "treasure_direct": case "quest_resource": case "trader": case "supply_drop": case "vending_machine":
                    return Kind.Waypoint;
                case "sleeping_bag": case "backpack": case "backpack_distant": case "land_claim": case "bicycle": case "minibike":
                case "motorcycle": case "4x4": case "gyrocopter": case "raft":
                    return Kind.Home;
                case "party": case "ally":
                    return Kind.Party;
            }
            return Kind.None;
        }

        void PlaceMarks(EntityPlayerLocal player, Vector2 pos, float heading, float range)
        {
            bool round = Config.MinimapRound;
            float perMetre = (View / 2f) / range;
            int used = 0;
            _marked.Clear();
            List<NavObject> navs = NavObjectManager.Instance?.NavObjectList;

            if (navs != null)
                for (int pass = 0; pass < 2; pass++)
                    for (int i = 0; i < navs.Count && used < Marks; i++)
                    {
                        NavObject nav = navs[i];
                        if (nav == null || nav.hiddenOnMap || !nav.IsValid() || nav.NavObjectClass == null) continue;
                        Kind kind = KindOf(nav);
                        if ((kind == Kind.Creature) != (pass == 1)) continue;
                        if (kind == Kind.None || (kind == Kind.Waypoint && !Config.MapWaypoints) || (kind == Kind.Home && !Config.MapHome) ||
                            (kind == Kind.Party && !Config.MapParty) || (kind == Kind.Creature && !Config.MapCreatures) ||
                            (kind == Kind.ModMark && !Config.MapModMarks)) continue;
                        if (nav.TrackedEntity == player) continue;
                        if (kind == Kind.Creature && nav.TrackedEntity is EntityAlive a && a.IsDead()) continue;
                        NavObjectMapSettings ms = nav.CurrentMapSettings;
                        if (ms == null) continue;
                        string sprite = nav.GetSpriteName(ms);
                        if (string.IsNullOrEmpty(sprite)) continue;
                        Vector3 w = nav.GetPosition() + Origin.position;
                        Vector2 v = ToView(new Vector2(w.x, w.z) - pos, heading, perMetre);
                        if (!Inside(v, round, -9f))
                        {
                            if (kind != Kind.Waypoint) continue;
                            v = Rim(v, round, -9f);
                        }
                        XUiV_Sprite m = _marks[used++];
                        if (m == null) continue;
                        if (kind == Kind.Creature) _marked.Add(nav.EntityID);
                        if (m.SpriteName != sprite) m.SpriteName = sprite;
                        Color col = nav.UseOverrideColor ? nav.OverrideColor : ms.Color;
                        if (m.Color != col) m.Color = col;

                        int size = Mathf.RoundToInt((kind == Kind.Creature ? 14f : 18f) * Mathf.Clamp(ms.IconScale, 0.6f, 1.6f));
                        var sz = new Vector2i(size, size);
                        if (m.Size != sz) m.Size = sz;
                        m.Position = new Vector2i(Mathf.RoundToInt(100f + v.x), Mathf.RoundToInt(-100f + v.y));
                        if (!m.IsVisible) m.IsVisible = true;
                    }
            for (int i = used; i < Marks; i++)
                if (_marks[i] != null && _marks[i].IsVisible) _marks[i].IsVisible = false;

            int dots = 0;
            if (Config.MapEnemies)
            {
                List<Entity> list = GameManager.Instance?.World?.Entities?.list;
                float r2 = range * range;
                if (list != null)
                    for (int i = 0; i < list.Count && dots < Dots; i++)
                    {
                        if (!(list[i] is EntityEnemy e) || e.IsDead() || _marked.Contains(e.entityId)) continue;
                        Vector2 d = new Vector2(e.position.x, e.position.z) - pos;
                        if (d.sqrMagnitude > r2) continue;
                        Vector2 v = ToView(d, heading, perMetre);
                        if (!Inside(v, round, -4f)) continue;
                        XUiV_Sprite dot = _dots[dots++];
                        if (dot == null) continue;
                        dot.Position = new Vector2i(Mathf.RoundToInt(100f + v.x), Mathf.RoundToInt(-100f + v.y));
                        if (!dot.IsVisible) dot.IsVisible = true;
                    }
            }
            for (int i = dots; i < Dots; i++)
                if (_dots[i] != null && _dots[i].IsVisible) _dots[i].IsVisible = false;
        }
    }

    static class MinimapZoomKeys
    {
        static bool _looked;
        static InControl.PlayerAction _in, _out;

        public static int Step()
        {
            if (!_looked) Look();
            if (_in != null || _out != null)
                return (_in != null && _in.WasPressed ? 1 : 0) - (_out != null && _out.WasPressed ? 1 : 0);
            return Input.GetKeyDown(KeyCode.KeypadPlus) ? 1 : Input.GetKeyDown(KeyCode.KeypadMinus) ? -1 : 0;
        }

        static void Look()
        {
            _looked = true;
            try
            {
                foreach (System.Reflection.Assembly a in AppDomain.CurrentDomain.GetAssemblies())
                {
                    if (a.GetName().Name != "Quartz") continue;
                    object set = a.GetType("Quartz.Inputs.QuartzInputManager")?.GetField("minimapActions")?.GetValue(null);
                    if (set == null) return;
                    _in = set.GetType().GetField("MinimapZoomIn")?.GetValue(set) as InControl.PlayerAction;
                    _out = set.GetType().GetField("MinimapZoomOut")?.GetValue(set) as InControl.PlayerAction;
                    Log.Out("[MothUI] Minimap zoom uses Quartz's Minimap Zoom In / Out keys");
                    return;
                }
            }
            catch (Exception e)
            {
                Log.Warning("[MothUI] Quartz's minimap keys not found (" + e.Message + "): keypad + and - zoom the minimap");
            }
        }
    }
}
