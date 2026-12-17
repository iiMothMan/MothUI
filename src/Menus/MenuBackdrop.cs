using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace MothUI
{
    public class XUiC_MenuBackdrop : XUiController
    {
        const float Hold = 18f, Fade = 2.5f, Zoom = 0.06f;
        static readonly string[] Kinds = { "*.jpg", "*.jpeg", "*.png" };

        readonly List<string> _files = new List<string>();
        XUiV_Texture _a, _b;
        Texture2D _ta, _tb;
        float _bornA, _bornB, _fadeAt = -1f;
        Vector2 _driftA, _driftB;
        int _index = -1;
        bool _on, _wanted;

        internal static bool Covering;

        public static string UserFolder => Path.Combine(Path.Combine(GameIO.GetUserGameDataDir(), "MothUI"), "Menu pictures");

        public override void Init()
        {
            base.Init();
            _a = GetChildById("mui_bgA")?.ViewComponent as XUiV_Texture;
            _b = GetChildById("mui_bgB")?.ViewComponent as XUiV_Texture;
        }

        public override void OnOpen()
        {
            base.OnOpen();
            Apply();
        }

        public override void OnClose()
        {
            base.OnClose();
            Clear();
        }

        public override void Update(float _dt)
        {
            base.Update(_dt);
            if (_wanted != Config.MenuPictures) Apply();
            if (!_on || _ta == null) return;
            float now = Time.unscaledTime;
            if (_fadeAt < 0f && now - _bornA >= Hold && _files.Count > 1)
            {
                _tb = Load(Next());
                if (_tb != null)
                {
                    SetTexture(_b, _tb);
                    _bornB = _fadeAt = now;
                    _driftB = Drift();
                }
                else _bornA = now;
            }
            Show(_a, Cover(_ta, now - _bornA, _driftA), 1f);
            if (_fadeAt >= 0f)
            {
                float t = Mathf.Clamp01((now - _fadeAt) / Fade);
                Show(_b, Cover(_tb, now - _bornB, _driftB), t * t * (3f - 2f * t));
                if (t >= 1f)
                {
                    UnityEngine.Object.Destroy(_ta);
                    _ta = _tb;
                    _tb = null;
                    _bornA = _bornB;
                    _driftA = _driftB;
                    SetTexture(_a, _ta);
                    Show(_a, Cover(_ta, now - _bornA, _driftA), 1f);
                    SetTexture(_b, null);
                    _b.Color = new Color(1f, 1f, 1f, 0f);
                    _fadeAt = -1f;
                }
            }
            _a.uiTexture.UpdateAnchors();
            _b.uiTexture.UpdateAnchors();
        }

        static void Show(XUiV_Texture view, Rect uv, float alpha)
        {
            UITexture tex = view.uiTexture;
            tex.uvRect = uv;
            tex.color = new Color(1f, 1f, 1f, alpha);
        }

        static void SetTexture(XUiV_Texture view, Texture2D picture)
        {
            view.Texture = picture;
            view.uiTexture.mainTexture = picture;
            view.uiTexture.enabled = picture != null;
        }

        void Apply()
        {
            Clear();
            _wanted = Config.MenuPictures;
            _on = _wanted && _a != null && _b != null && Find() > 0;
            if (_on)
            {
                int first = StartupScreen.First != null ? _files.IndexOf(StartupScreen.First) : -1;
                StartupScreen.First = null;
                _index = (first >= 0 ? first : UnityEngine.Random.Range(0, _files.Count)) - 1;
                _ta = Load(Next());
                _on = _ta != null;
            }
            if (_on)
            {
                SetTexture(_a, _ta);
                _a.Color = Color.white;
                _b.Color = new Color(1f, 1f, 1f, 0f);
                _bornA = Time.unscaledTime;
                _driftA = Drift();
            }
            ViewComponent.IsVisible = _on;
            Covering = _on;
            if (WindowGroup?.Controller?.GetChildById("videoTexture")?.ViewComponent is XUiV_Video video)
            {
                video.IsVisible = !_on;
                try
                {
                    if (_on) video.stopVideo();
                    else if (!video.Playing) video.startVideo();
                }
                catch (Exception)
                {
                }
            }
        }

        void Clear()
        {
            if (_a != null) SetTexture(_a, null);
            if (_b != null) SetTexture(_b, null);
            if (_ta != null) UnityEngine.Object.Destroy(_ta);
            if (_tb != null) UnityEngine.Object.Destroy(_tb);
            _ta = _tb = null;
            _fadeAt = -1f;
        }

        int Find()
        {
            _files.Clear();
            Add(Path.Combine(Path.Combine(ModCompat.ModPath ?? "", "Textures"), "Menu"));
            try
            {
                Directory.CreateDirectory(UserFolder);
            }
            catch (Exception)
            {
            }
            Add(UserFolder);
            return _files.Count;
        }

        void Add(string folder)
        {
            if (!Directory.Exists(folder)) return;
            foreach (string kind in Kinds)
                foreach (string f in Directory.GetFiles(folder, kind))
                    if (!_files.Contains(f)) _files.Add(f);
        }

        string Next()
        {
            _index = (_index + 1) % _files.Count;
            return _files[_index];
        }

        static Texture2D Load(string path)
        {
            try
            {
                var tex = new Texture2D(2, 2, TextureFormat.RGB24, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                if (tex.LoadImage(File.ReadAllBytes(path), true)) return tex;
                UnityEngine.Object.Destroy(tex);
            }
            catch (Exception e)
            {
                Log.Warning("[MothUI] menu picture " + Path.GetFileName(path) + ": " + e.Message);
            }
            return null;
        }

        static Vector2 Drift() => UnityEngine.Random.insideUnitCircle.normalized * 0.6f;

        static Rect Cover(Texture tex, float age, Vector2 drift)
        {
            float screen = Screen.width / (float)Mathf.Max(1, Screen.height), pic = tex.width / (float)Mathf.Max(1, tex.height);
            float w = 1f, h = 1f;
            if (screen > pic) h = pic / screen;
            else w = screen / pic;
            float p = Mathf.Clamp01(age / (Hold + Fade * 2f));
            float z = 1f + Zoom * p;
            w /= z;
            h /= z;
            float cx = 0.5f + drift.x * p * (1f - w) / 2f, cy = 0.5f + drift.y * p * (1f - h) / 2f;
            return new Rect(cx - w / 2f, cy - h / 2f, w, h);
        }
    }

    [HarmonyLib.HarmonyPatch(typeof(XUiV_Video), nameof(XUiV_Video.startVideo))]
    public static class MenuVideoHeld
    {
        static bool Prefix(XUiV_Video __instance) =>
            !(XUiC_MenuBackdrop.Covering && __instance.ID == "videoTexture" && __instance.xui?.GetWindow("menuBackground") is XUiV_Window w &&
              __instance.UiTransform != null && __instance.UiTransform.IsChildOf(w.UiTransform));
    }
}
