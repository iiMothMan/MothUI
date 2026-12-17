using HarmonyLib;

namespace MothUI
{
    [HarmonyPatch(typeof(XUiC_CategoryList), nameof(XUiC_CategoryList.SetCategoryEntry))]
    public static class CategoryGuard
    {
        static bool _said;

        public static bool Prefix(XUiC_CategoryList __instance, int _index, string _categoryName)
        {
            if (_index >= 0 && _index < __instance.CategoryButtons.Count) return true;
            if (!_said)
            {
                _said = true;
                Log.Warning("[MothUI] no room for the category '" + _categoryName + "': the page shows " + __instance.CategoryButtons.Count);
            }
            return false;
        }
    }
}
