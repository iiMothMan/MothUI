using System.Collections.Generic;
using UnityEngine;

namespace MothUI
{
    public enum MessageKind
    {
        Info,
        Warning,
        Good,
    }

    public static class Messages
    {
        const int QueueLimit = 32;

        internal struct Pending
        {
            public string Text;
            public MessageKind Kind;
            public float Time;

            public string PinKey;

            public bool Unpin;

            public string Sub, Icon, Sound;
            public Color Strip;
            public bool HasStrip, Glow;
            public float Seconds;
        }

        internal static readonly List<Pending> Queue = new List<Pending>();

        public static void Show(string text, MessageKind kind = MessageKind.Info)
        {
            if (string.IsNullOrEmpty(text)) return;
            Add(new Pending { Text = text, Kind = kind, Time = UnityEngine.Time.time });
        }

        public static void ShowStyled(string text, string sub, Color strip, string icon = null, bool glow = false,
                                      float seconds = 0f, string sound = null)
        {
            if (string.IsNullOrEmpty(text)) return;
            Add(new Pending { Text = text, Kind = MessageKind.Info, Time = UnityEngine.Time.time, Sub = sub, Strip = strip,
                              HasStrip = strip.a > 0f, Icon = icon, Glow = glow, Seconds = seconds, Sound = sound });
        }

        public static void ShowWarning(string text) => Show(text, MessageKind.Warning);
        public static void ShowGood(string text) => Show(text, MessageKind.Good);

        public static void Pin(string key, string text, MessageKind kind = MessageKind.Info)
        {
            if (string.IsNullOrEmpty(key) || string.IsNullOrEmpty(text)) return;
            Add(new Pending { Text = text, Kind = kind, Time = UnityEngine.Time.time, PinKey = key });
        }

        public static void Unpin(string key)
        {
            if (string.IsNullOrEmpty(key)) return;
            Add(new Pending { PinKey = key, Unpin = true, Time = UnityEngine.Time.time });
        }

        static void Add(Pending message)
        {
            if (Queue.Count >= QueueLimit)
            {
                int drop = Queue.FindIndex(p => p.PinKey == null);
                Queue.RemoveAt(drop >= 0 ? drop : 0);
            }
            Queue.Add(message);
        }
    }
}
