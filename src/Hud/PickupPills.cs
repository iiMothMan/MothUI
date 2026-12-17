using HarmonyLib;
using UnityEngine;

namespace MothUI
{
    [HarmonyPatch(typeof(XUiC_CollectedItemList), nameof(XUiC_CollectedItemList.Update))]
    public static class PickupPills
    {
        const float Right = 80f;
        const float TextRight = 12f;
        const float Pad = 16f;
        const int IconOnly = 62;

        public static void Postfix(XUiC_CollectedItemList __instance)
        {
            if (__instance.items == null) return;
            foreach (XUiC_CollectedItemList.Data data in __instance.items)
            {
                Transform item = data?.Item != null ? data.Item.transform : null;
                if (item == null) continue;
                UISprite pill = item.Find("Background")?.GetComponent<UISprite>();
                UILabel label = item.GetComponentInChildren<UILabel>();
                if (pill == null || label == null) continue;
                float text = string.IsNullOrEmpty(label.text) ? 0f : label.printedSize.x;
                int width = text > 0f ? Mathf.CeilToInt(Right - TextRight + text + Pad) : IconOnly;
                if (pill.width == width) continue;
                pill.width = width;
                Vector3 at = pill.transform.localPosition;
                pill.transform.localPosition = new Vector3(Right - width / 2f, at.y, at.z);
            }
        }
    }
}
