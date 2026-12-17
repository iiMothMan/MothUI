using System.Threading;
using HarmonyLib;
using UnityEngine;

namespace MothUI
{
    [HarmonyPatch(typeof(GUIWindowConsole), nameof(GUIWindowConsole.openConsole))]
    public static class ErrorConsole
    {
        const float NoteEvery = 60f;
        static int _pending;
        static float _noted = float.NegativeInfinity;

        static bool Prefix()
        {
            if (Config.ErrorConsole == 2) return true;
            if (Config.ErrorConsole == 0) Interlocked.Increment(ref _pending);
            return false;
        }

        internal static void Note()
        {
            if (Volatile.Read(ref _pending) == 0 || Time.time - _noted < NoteEvery) return;
            int count = Interlocked.Exchange(ref _pending, 0);
            _noted = Time.time;
            Messages.ShowWarning(count == 1 ? Localization.Get("mothuiErrorNote1") : string.Format(Localization.Get("mothuiErrorNote"), count));
        }
    }
}
