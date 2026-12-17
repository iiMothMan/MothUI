using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;

namespace MothUI
{
    public static class SharpText
    {
        const float MinRelScale = 0.05f, MaxRelScale = 20f;

        sealed class Entry
        {
            public Transform Parent;
            public bool InXui;
        }

        static readonly ConditionalWeakTable<UILabel, Entry> cache = new ConditionalWeakTable<UILabel, Entry>();
        static bool _logged;
        static bool? _standalone;

        public static bool Standalone => _standalone ??= ModManager.ModLoaded("iiMothMan_Crisp_Text");

        static bool On => Config.SharpText;

        public static bool InXui(UILabel label)
        {
            Transform parent = label.cachedTransform.parent;
            if (cache.TryGetValue(label, out Entry entry) && entry.Parent == parent) return entry.InXui;
            bool inXui = parent != null && label.GetComponentInParent<XUi>(true) != null;
            if (entry == null) cache.Add(label, new Entry { Parent = parent, InXui = inXui });
            else
            {
                entry.Parent = parent;
                entry.InXui = inXui;
            }
            return inXui;
        }

        public static bool KeepCrisp(UILabel label)
        {
            if (label.trueTypeFont == null) return false;
            if (On && InXui(label)) return true;
            return label.keepCrispWhenShrunk != UILabel.Crispness.Never;
        }

        public static float Density(UIRoot root, UILabel label)
        {
            float psa = root.pixelSizeAdjustment;
            if (!On || !InXui(label)) return psa;
            float rootScale = Mathf.Abs(root.transform.lossyScale.y);
            float labelScale = Mathf.Abs(label.cachedTransform.lossyScale.y);
            if (rootScale <= 0f || labelScale <= 0f) return psa;
            float rel = labelScale / rootScale;
            if (float.IsNaN(rel) || rel < MinRelScale || rel > MaxRelScale) return psa;

            float density = Mathf.Round(psa / rel * 1024f) / 1024f;
            if (density <= 0f) return psa;
            if (!_logged && label.fontSize >= 20)
            {
                _logged = true;
                int size = label.fontSize;
                Log.Out($"[MothUI] Sharp text: '{label.name}' font_size {size} is shown at {size * rel / psa:0.0} px and now rasterised at " +
                        $"{Mathf.RoundToInt(size / density)} px (UIRoot adjustment {psa:0.###}, XUi scale {rel:0.###}, screen {Screen.width}x{Screen.height}).");
            }
            return density;
        }

        public static int Refresh(Component root)
        {
            if (root == null) return 0;
            UILabel[] labels = root.GetComponentsInChildren<UILabel>(true);
            foreach (UILabel label in labels) label.MarkAsChanged();
            return labels.Length;
        }

        public static int RefreshAll()
        {
            UILabel[] labels = Object.FindObjectsByType<UILabel>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (UILabel label in labels) label.MarkAsChanged();
            return labels.Length;
        }

        sealed class Requested
        {
            public UILabel.Effect Style;
        }

        static readonly ConditionalWeakTable<UILabel, Requested> requested = new ConditionalWeakTable<UILabel, Requested>();

        public static void Record(UILabel label, UILabel.Effect style)
        {
            if (label == null) return;
            if (requested.TryGetValue(label, out Requested r)) r.Style = style;
            else requested.Add(label, new Requested { Style = style });
        }

        public static UILabel.Effect Translate(UILabel.Effect style)
        {
            if (Config.HighContrast || (style != UILabel.Effect.Outline && style != UILabel.Effect.Outline8)) return style;
            switch (Config.TextOutline)
            {
                case 1: return UILabel.Effect.Shadow;
                case 2: return UILabel.Effect.None;
                default: return style;
            }
        }

        public static int Reapply()
        {
            int n = 0;
            foreach (UILabel label in Object.FindObjectsByType<UILabel>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!requested.TryGetValue(label, out Requested r)) continue;
                label.effectStyle = r.Style;
                n++;
            }
            return n;
        }
    }

    [HarmonyPatch]
    static class SharpTextDensity
    {
        static readonly MethodInfo KeepCrispGetter = AccessTools.PropertyGetter(typeof(UILabel), "keepCrisp");
        static readonly MethodInfo PixelSizeGetter = AccessTools.PropertyGetter(typeof(UIRoot), nameof(UIRoot.pixelSizeAdjustment));
        static readonly MethodInfo KeepCrispHook = AccessTools.Method(typeof(SharpText), nameof(SharpText.KeepCrisp));
        static readonly MethodInfo DensityHook = AccessTools.Method(typeof(SharpText), nameof(SharpText.Density));

        static bool Prepare() => !SharpText.Standalone;

        static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(UILabel), nameof(UILabel.ProcessText), new[] { typeof(bool), typeof(bool) });
            yield return AccessTools.Method(typeof(UILabel), nameof(UILabel.UpdateNGUIText));
        }

        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, MethodBase original)
        {
            var source = new List<CodeInstruction>(instructions);
            var output = new List<CodeInstruction>(source.Count + 4);
            int crisp = 0, density = 0;
            foreach (CodeInstruction ins in source)
            {
                if ((ins.opcode == OpCodes.Call || ins.opcode == OpCodes.Callvirt) && ins.operand is MethodInfo called)
                {
                    if (called == KeepCrispGetter)
                    {
                        output.Add(new CodeInstruction(OpCodes.Call, KeepCrispHook).MoveLabelsFrom(ins).MoveBlocksFrom(ins));
                        crisp++;
                        continue;
                    }
                    if (called == PixelSizeGetter)
                    {
                        output.Add(new CodeInstruction(OpCodes.Ldarg_0).MoveLabelsFrom(ins).MoveBlocksFrom(ins));
                        output.Add(new CodeInstruction(OpCodes.Call, DensityHook));
                        density++;
                        continue;
                    }
                }
                output.Add(ins);
            }
            int wantCrisp = original.Name == nameof(UILabel.ProcessText) ? 2 : 1;
            if (crisp != wantCrisp || density != 1)
            {
                Log.Warning($"[MothUI] Sharp text: UILabel.{original.Name} has {crisp} crisp checks and {density} density reads " +
                            $"(expected {wantCrisp} and 1). NGUI has changed; leaving this method vanilla.");
                return source;
            }
            return output;
        }
    }

    [HarmonyPatch(typeof(XUi), nameof(XUi.SetScale))]
    static class SharpTextScale
    {
        static bool Prepare() => !SharpText.Standalone;
        static void Postfix(XUi __instance)
        {
            if (Config.SharpText) SharpText.Refresh(__instance);
        }
    }

    [HarmonyPatch(typeof(XUi), nameof(XUi.SetStackPanelScale))]
    static class SharpTextPanelScale
    {
        static bool Prepare() => !SharpText.Standalone;
        static void Postfix(XUi __instance)
        {
            if (Config.SharpText) SharpText.Refresh(__instance);
        }
    }

    [HarmonyPatch(typeof(UILabel), nameof(UILabel.effectStyle), MethodType.Setter)]
    static class SharpTextOutline
    {
        static bool Prepare() => !SharpText.Standalone;
        static void Prefix(UILabel __instance, ref UILabel.Effect value)
        {
            SharpText.Record(__instance, value);
            value = SharpText.Translate(value);
        }
    }
}
