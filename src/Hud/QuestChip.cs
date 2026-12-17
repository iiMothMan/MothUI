using UnityEngine;

namespace MothUI
{
    public class XUiC_QuestChip : XUiController
    {
        bool _recipe, _open;
        int _sig;
        bool _seen;
        float _openUntil;
        string _progress = "";

        public override void Init()
        {
            base.Init();
            _recipe = GetParentByType<XUiC_RecipeTrackerWindow>() != null;
        }

        public override void Update(float _dt)
        {
            base.Update(_dt);
            int done, total, sig;
            if (_recipe) Recipe(out done, out total, out sig);
            else Quest(out done, out total, out sig);
            float now = Time.unscaledTime;
            if (_seen && sig != _sig) _openUntil = now + Config.QuestOpenSeconds;
            _seen = true;
            _sig = sig;
            bool open = now < _openUntil || Access.Held(Config.QuestKey) || HudLayout.Editing;
            string progress = total > 0 ? done + "/" + total : "";
            if (open != _open || progress != _progress)
            {
                _open = open;
                _progress = progress;
                RefreshBindings();
            }
        }

        void Quest(out int done, out int total, out int sig)
        {
            done = total = 0;
            sig = 17;
            Quest quest = xui.QuestTracker?.TrackedQuest;
            if (quest != null)
            {
                sig = sig * 31 + quest.GetHashCode();
                sig = sig * 31 + quest.CurrentPhase;
                foreach (BaseObjective o in quest.Objectives)
                {
                    sig = (sig * 31 + (int)o.ObjectiveState) * 31 + o.CurrentValue;
                    if (o.HiddenObjective || o.Optional || o.Phase != quest.CurrentPhase) continue;
                    total++;
                    if (o.Complete) done++;
                }
                return;
            }
            Challenges.Challenge challenge = xui.QuestTracker?.TrackedChallenge;
            if (challenge?.ObjectiveList == null) return;
            sig = sig * 31 + challenge.GetHashCode();
            foreach (Challenges.BaseChallengeObjective o in challenge.ObjectiveList)
            {
                sig = (sig * 31 + o.Current) * 31 + (o.Complete ? 1 : 0);
                total++;
                if (o.Complete) done++;
            }
        }

        void Recipe(out int done, out int total, out int sig)
        {
            done = total = 0;
            sig = 17;
            Recipe recipe = xui.Recipes?.TrackedRecipe;
            if (recipe?.ingredients == null || xui.PlayerInventory == null) return;
            int count = Mathf.Max(1, xui.Recipes.TrackedRecipeCount);
            sig = (sig * 31 + recipe.GetHashCode()) * 31 + count;
            foreach (ItemStack ing in recipe.ingredients)
            {
                if (ing == null || ing.IsEmpty()) continue;
                bool enough = Storage.Supply.TrackerCount(xui.PlayerInventory, ing.itemValue) >= ing.count * count;
                sig = sig * 31 + (enough ? 1 : 0);
                total++;
                if (enough) done++;
            }
        }

        public override bool GetBindingValueInternal(ref string value, string bindingName)
        {
            switch (bindingName)
            {
                case "mui_questopen": value = _open.ToString(); return true;
                case "mui_questclosed": value = (!_open).ToString(); return true;
                case "mui_questprogress": value = _progress; return true;
            }
            return base.GetBindingValueInternal(ref value, bindingName);
        }
    }
}
