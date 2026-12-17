using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace MothUI
{
    internal static class StartupScreen
    {
        static readonly string[] Targets = { "news_background", "bg_large", "startup", "splash", "loading_screen", "background" };

        internal static string First;

        public static void Begin(string modPath)
        {
            if (!Config.MenuPictures || string.IsNullOrEmpty(modPath)) return;
            try
            {
                string[] files = Directory.GetFiles(Path.Combine(Path.Combine(modPath, "Textures"), "Menu"), "*.jpg");
                if (files.Length == 0) return;
                First = files[UnityEngine.Random.Range(0, files.Length)];
                var go = new GameObject("MothUIStartupScreen");
                UnityEngine.Object.DontDestroyOnLoad(go);
                go.AddComponent<Watcher>();
            }
            catch (Exception e)
            {
                Log.Warning("[MothUI] start-up screen: " + e.Message);
            }
        }

        sealed class Watcher : MonoBehaviour
        {
            readonly HashSet<int> _seen = new HashSet<int>();
            Texture2D _pic;
            float _next, _until;
            int _swapped;

            void Start() => _until = Time.realtimeSinceStartup + 180f;

            void Update()
            {
                if (Time.realtimeSinceStartup < _next) return;
                _next = Time.realtimeSinceStartup + 0.1f;
                try
                {
                    if (Time.realtimeSinceStartup > _until || MainMenuUp())
                    {
                        Log.Out("[MothUI] start-up screen: done (" + _swapped + " picture(s) swapped)");
                        Destroy(gameObject);
                        return;
                    }
                    Scan();
                }
                catch (Exception e)
                {
                    Log.Warning("[MothUI] start-up screen: " + e.Message);
                    Destroy(gameObject);
                }
            }

            static bool MainMenuUp()
            {
                GUIWindowManager wm = LocalPlayerUI.primaryUI?.windowManager;
                return wm != null && !string.IsNullOrEmpty(XUiC_MainMenu.ID) && wm.IsWindowOpen(XUiC_MainMenu.ID);
            }

            void Scan()
            {
                foreach (UITexture t in FindObjectsOfType<UITexture>()) Look(t, t.mainTexture, tex => t.mainTexture = tex);
                foreach (UnityEngine.UI.RawImage r in FindObjectsOfType<UnityEngine.UI.RawImage>()) Look(r, r.texture, tex => r.texture = tex);
            }

            void Look(Component c, Texture current, Action<Texture> set)
            {
                if (current == null || current == _pic || current.width < 1024) return;
                string name = (current.name ?? "").ToLowerInvariant();
                bool target = false;
                foreach (string t in Targets)
                    if (name.Contains(t)) target = true;
                if (_seen.Add(c.GetInstanceID()))
                    Log.Out("[MothUI] start-up screen: " + c.GetType().Name + " '" + Path(c.transform) + "' shows '" + current.name + "' " +
                            current.width + "x" + current.height + (target ? " - swapped" : ""));
                if (!target) return;
                if (_pic == null) _pic = Load(First);
                if (_pic == null) return;
                set(_pic);
                _swapped++;
            }

            static string Path(Transform t)
            {
                string p = t.name;
                for (Transform up = t.parent; up != null; up = up.parent) p = up.name + "/" + p;
                return p;
            }

            static Texture2D Load(string file)
            {
                try
                {
                    var tex = new Texture2D(2, 2, TextureFormat.RGB24, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "mothui_startup" };
                    if (tex.LoadImage(File.ReadAllBytes(file), true)) return tex;
                    UnityEngine.Object.Destroy(tex);
                }
                catch (Exception e)
                {
                    Log.Warning("[MothUI] start-up screen picture: " + e.Message);
                }
                return null;
            }
        }
    }
}
