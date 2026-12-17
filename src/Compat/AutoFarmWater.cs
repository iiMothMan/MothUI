using System;
using System.Reflection;
using HarmonyLib;

namespace MothUI
{
    public static class AutoFarmWater
    {
        static bool _looked;

        public static void Hook()
        {
            if (_looked) return;
            _looked = true;
            Type t = AccessTools.TypeByName("AutoFarming.CraftingIngredientUi");
            if (t == null) return;
            try
            {
                var h = new Harmony(ModApi.HarmonyId + ".autofarm");
                int n = 0;
                n += Skip(h, t, "ApplyList", nameof(NotMineList));
                n += Skip(h, t, "HandleMouseWheel", nameof(NotMineList));
                n += Skip(h, t, "ApplyEntryVisibility", nameof(NotMineEntry));
                Log.Out("[MothUI] Auto Farm And Water: its ingredient-list sizing stands down on MothUI's recipe cards (" + n + " of 3; MothUI's list scrolls)");
            }
            catch (Exception e)
            {
                Log.Warning("[MothUI] Auto Farm And Water: " + (e.InnerException ?? e).Message);
            }
        }

        static int Skip(Harmony h, Type t, string name, string prefix)
        {
            MethodInfo m = AccessTools.Method(t, name);
            if (m == null || m.GetParameters().Length == 0) return 0;
            h.Patch(m, prefix: new HarmonyMethod(typeof(AutoFarmWater), prefix));
            return 1;
        }

        static bool NotMineList(object __0) => !(__0 is XUiC_IngredientScroll);

        static bool NotMineEntry(object __0)
        {
            for (XUiController c = __0 as XUiController; c != null; c = c.Parent)
                if (c is XUiC_IngredientList) return !(c is XUiC_IngredientScroll);
            return true;
        }
    }
}
