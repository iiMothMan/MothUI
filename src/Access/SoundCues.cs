using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace MothUI
{
    public class XUiC_SoundCues : XUiController
    {
        const int Marks = 10;
        const float Life = 2f, Radius = 150f;

        internal enum Kind { Zombie, Animal, Player, Gunshot, Explosion, Vehicle }

        sealed class Cue
        {
            public int Source;
            public Vector3 Pos;
            public Kind Kind;
            public float Time, KindTime;
        }

        static readonly List<Cue> _cues = new List<Cue>();
        static readonly string[] Icons = { "mui_i_skull", "mui_i_paw", "mui_r_player", "mui_i_shot", "mui_i_blast", "mui_i_vehicle" };

        readonly XUiView[] _mark = new XUiView[Marks];
        readonly XUiV_Sprite[] _arc = new XUiV_Sprite[Marks], _icon = new XUiV_Sprite[Marks];

        public override void Init()
        {
            base.Init();
            for (int i = 0; i < Marks; i++)
            {
                XUiController m = GetChildById("mui_cue" + i);
                _mark[i] = m?.ViewComponent;
                _arc[i] = m?.GetChildById("mui_cuearc")?.ViewComponent as XUiV_Sprite;
                _icon[i] = m?.GetChildById("mui_cueicon")?.ViewComponent as XUiV_Sprite;
            }
        }

        internal static void Heard(Entity entity, Vector3 pos, string sound)
        {
            if (!Config.SoundCues) return;
            EntityPlayerLocal me = GameManager.Instance?.World?.GetPrimaryPlayer();
            if (me == null || entity == me || (entity != null && entity == me.AttachedToEntity)) return;
            Kind kind;
            string name = sound ?? "";
            bool fire = name.EndsWith("_fire") && name.IndexOf("swing") < 0 && !name.StartsWith("bow") && !name.StartsWith("crossbow");
            if (name.IndexOf("explo") >= 0) kind = Kind.Explosion;
            else if (entity is EntityZombie) kind = Kind.Zombie;
            else if (entity is EntityAnimal || entity is EntityEnemyAnimal) kind = Kind.Animal;
            else if (entity is EntityVehicle) kind = Kind.Vehicle;
            else if (entity is EntityAlive && fire) kind = Kind.Gunshot;
            else if (entity is EntityPlayer) kind = Kind.Player;
            else return;
            if ((pos - me.position).sqrMagnitude > Config.SoundCueRange * Config.SoundCueRange) return;

            int id = entity != null ? entity.entityId : -1;
            float now = Time.time;
            Cue cue = id >= 0 ? _cues.Find(c => c.Source == id) : null;
            if (cue == null)
            {
                if (_cues.Count >= Marks)
                {
                    _cues.Sort((a, b) => a.Time.CompareTo(b.Time));
                    _cues.RemoveAt(0);
                }
                cue = new Cue { Source = id, Kind = kind, KindTime = now };
                _cues.Add(cue);
            }
            cue.Pos = pos;
            cue.Time = now;

            if (Rank(kind) >= Rank(cue.Kind) || now - cue.KindTime > Life)
            {
                cue.Kind = kind;
                cue.KindTime = now;
            }
        }

        static int Rank(Kind k) => k == Kind.Gunshot || k == Kind.Explosion ? 1 : 0;

        public override void Update(float _dt)
        {
            base.Update(_dt);
            EntityPlayerLocal me = xui.playerUI?.entityPlayer;
            bool on = Config.SoundCues && me != null && !HudLayout.MenuOpen && !HudLayout.Paused && !HudLayout.Editing;
            float now = Time.time;
            _cues.RemoveAll(c => now - c.Time > Life);
            Vector3 fwd = me != null && me.cameraTransform != null ? me.cameraTransform.forward : Vector3.forward;
            fwd.y = 0f;
            for (int i = 0; i < Marks; i++)
            {
                if (_mark[i] == null) continue;
                bool show = on && i < _cues.Count;
                if (_mark[i].IsVisible != show) _mark[i].IsVisible = show;
                if (!show) continue;
                Cue c = _cues[i];
                Vector3 to = c.Pos - me.position;
                float dist = to.magnitude;
                to.y = 0f;
                float angle = to.sqrMagnitude < 0.01f ? 0f : Vector3.SignedAngle(fwd, to, Vector3.up);
                float rad = angle * Mathf.Deg2Rad;
                float near = 1f - Mathf.Clamp01(dist / Mathf.Max(1f, Config.SoundCueRange));
                float alpha = (1f - (now - c.Time) / Life) * (0.45f + 0.55f * near);
                float size = 0.8f + 0.5f * near + (c.Kind >= Kind.Gunshot && c.Kind <= Kind.Explosion ? 0.25f : 0f);

                Transform t = _mark[i].UiTransform;
                t.localPosition = new Vector3(200f + Mathf.Sin(rad) * Radius, -200f + Mathf.Cos(rad) * Radius, t.localPosition.z);
                t.localScale = new Vector3(size, size, 1f);
                if (_arc[i] != null)
                {
                    _arc[i].UiTransform.localRotation = Quaternion.Euler(0f, 0f, -angle);
                    _arc[i].Color = Tint(c.Kind, alpha);
                }
                if (_icon[i] != null)
                {
                    if (_icon[i].SpriteName != Icons[(int)c.Kind]) _icon[i].SpriteName = Icons[(int)c.Kind];
                    _icon[i].Color = new Color(1f, 1f, 1f, alpha);
                    Transform it = _icon[i].UiTransform;
                    it.localPosition = new Vector3(Mathf.Sin(rad) * 22f, Mathf.Cos(rad) * 22f, it.localPosition.z);
                }
            }
        }

        static Color Tint(Kind k, float a)
        {
            Color c = k == Kind.Animal ? new Color32(242, 179, 61, 255) : k == Kind.Player || k == Kind.Vehicle ? Color.white : Config.Accent;
            c.a = a;
            return c;
        }
    }

    [HarmonyPatch(typeof(Audio.Manager), nameof(Audio.Manager.Play), new[] { typeof(Entity), typeof(string), typeof(float), typeof(bool) })]
    public static class SoundCueEntity
    {
        public static void Postfix(Entity _entity, string soundGroupName)
        {
            if (Config.SoundCues && _entity != null) XUiC_SoundCues.Heard(_entity, _entity.position, soundGroupName);
        }
    }

    [HarmonyPatch(typeof(Audio.Manager), nameof(Audio.Manager.Play), new[] { typeof(Vector3), typeof(string), typeof(int), typeof(bool), typeof(float) })]
    public static class SoundCuePlace
    {
        public static void Postfix(Vector3 position, string soundGroupName, int entityId)
        {
            if (!Config.SoundCues) return;
            Entity e = entityId >= 0 ? GameManager.Instance?.World?.GetEntity(entityId) : null;
            XUiC_SoundCues.Heard(e, position, soundGroupName);
        }
    }
}
