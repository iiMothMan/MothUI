using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;

namespace MothUI
{
    public static class Sounds
    {
        static readonly Dictionary<string, AudioClip> Clips = new Dictionary<string, AudioClip>();
        static readonly HashSet<string> Loading = new HashSet<string>(), Failed = new HashSet<string>();
        static AudioSource _source;

        public static void Play(string sound)
        {
            if (string.IsNullOrEmpty(sound)) return;
            try
            {
                if (!IsFile(sound))
                {
                    Audio.Manager.PlayInsidePlayerHead(sound);
                    return;
                }
                string path = Path.GetFullPath(sound);
                if (Clips.TryGetValue(path, out AudioClip clip))
                {
                    PlayClip(clip);
                    return;
                }
                if (Failed.Contains(path) || Loading.Contains(path)) return;
                if (!File.Exists(path))
                {
                    Failed.Add(path);
                    Log.Warning("[MothUI] sound file not found: " + path);
                    return;
                }
                GameManager.Instance?.StartCoroutine(Load(path));
            }
            catch (Exception e)
            {
                Log.Warning("[MothUI] sound " + sound + ": " + e.Message);
            }
        }

        static bool IsFile(string sound) =>
            sound.IndexOf('/') >= 0 || sound.IndexOf('\\') >= 0 || TypeOf(sound) != AudioType.UNKNOWN;

        static AudioType TypeOf(string path)
        {
            switch (Path.GetExtension(path).ToLowerInvariant())
            {
                case ".ogg": return AudioType.OGGVORBIS;
                case ".wav": return AudioType.WAV;
                case ".mp3": return AudioType.MPEG;
                default: return AudioType.UNKNOWN;
            }
        }

        static IEnumerator Load(string path)
        {
            Loading.Add(path);
            using (UnityWebRequest req = UnityWebRequestMultimedia.GetAudioClip(new Uri(path).AbsoluteUri, TypeOf(path)))
            {
                yield return req.SendWebRequest();
                Loading.Remove(path);
                if (req.result != UnityWebRequest.Result.Success)
                {
                    Failed.Add(path);
                    Log.Warning("[MothUI] sound file " + path + " didn't load: " + req.error);
                    yield break;
                }
                AudioClip clip = DownloadHandlerAudioClip.GetContent(req);
                if (clip == null) yield break;
                clip.name = Path.GetFileNameWithoutExtension(path);
                Clips[path] = clip;
                PlayClip(clip);
            }
        }

        static void PlayClip(AudioClip clip)
        {
            if (_source == null)
            {
                var go = new GameObject("MothUI.Sounds");
                UnityEngine.Object.DontDestroyOnLoad(go);
                _source = go.AddComponent<AudioSource>();
                _source.playOnAwake = false;
                _source.spatialBlend = 0f;
            }
            _source.PlayOneShot(clip, Mathf.Clamp01(GamePrefs.GetFloat(EnumGamePrefs.OptionsOverallAudioVolumeLevel)));
        }
    }
}
