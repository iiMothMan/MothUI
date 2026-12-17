using UnityEngine;

namespace MothUI
{
    public class XUiC_HeldItem : XUiController
    {
        const float Poll = 0.25f;
        const float LowDurability = 0.25f;

        bool _show, _hasQuality, _hasDur, _hasAmmo;
        string _icon = "", _name = "", _ammoName = "";
        Color _iconTint = Color.white, _qualityColor = Color.white;
        int _quality, _loaded, _carried, _durPercent;
        float _dur, _next;
        int _slot = -1, _type = -1, _ammoType = -1, _version = -1, _flags = -1;
        ItemValue _ammo = ItemValue.None;

        public const int HideIcon = 1, HideQuality = 2, HideDurability = 4, HideAmmoName = 8, HideCarried = 16;
        static int Flags => HudLayout.Get("held").Style;
        bool Shows(int bit) => (_flags & bit) == 0;

        public override void Update(float _dt)
        {
            base.Update(_dt);
            if (Flags != _flags)
            {
                _flags = Flags;
                IsDirty = true;
            }
            if (IsDirty)
            {
                IsDirty = false;
                RefreshBindings();
                Layout();
            }
            EntityPlayerLocal player = xui?.playerUI?.entityPlayer;
            if (player?.inventory == null) return;
            Inventory inv = player.inventory;
            ItemValue held = inv.holdingItemItemValue;
            bool changed = inv.holdingItemIdx != _slot || (held?.type ?? 0) != _type || (held?.SelectedAmmoTypeIndex ?? 0) != _ammoType;
            if (!changed && Time.unscaledTime < _next && _version == Config.Version) return;
            _next = Time.unscaledTime + Poll;
            _version = Config.Version;
            _slot = inv.holdingItemIdx;
            _type = held?.type ?? 0;
            _ammoType = held?.SelectedAmmoTypeIndex ?? 0;
            if (Read(player, inv, held)) IsDirty = true;
        }

        public static bool ShowsAmmo(ItemValue held, EntityPlayerLocal player, out ItemActionAttack attack)
        {
            ItemClass ic = held?.ItemClass;
            attack = ic?.Actions != null && ic.Actions.Length > 0 ? ic.Actions[0] as ItemActionAttack : null;
            return attack != null && !(attack is ItemActionMelee) && !attack.IsEditingTool() && ic.IsGun() &&
                   (!attack.InfiniteAmmo || attack.ForceShowAmmo) &&
                   (int)EffectManager.GetValue(PassiveEffects.MagazineSize, held, 0f, player) > 0;
        }

        bool Read(EntityPlayerLocal player, Inventory inv, ItemValue held)
        {
            string before = _show + _icon + _name + _quality + _durPercent + _hasAmmo + _loaded + "/" + _carried + _ammoName + _hasDur + _iconTint;
            ItemClass ic = held?.ItemClass;
            bool hudHidden = xui.playerUI.windowManager.IsFullHUDDisabled() ||
                             (!xui.DragAndDropWindow.InMenu && xui.playerUI.windowManager.IsHUDPartialHidden());
            _hasAmmo = false;
            _ammo = ItemValue.None;
            if (ic != null)
            {
                _hasAmmo = ShowsAmmo(held, player, out ItemActionAttack attack);
                if (_hasAmmo && attack.MagazineItemNames != null && attack.MagazineItemNames.Length > 0)
                {
                    string ammo = attack.MagazineItemNames[Mathf.Clamp(held.SelectedAmmoTypeIndex, 0, attack.MagazineItemNames.Length - 1)];
                    _ammo = ItemClass.GetItem(ammo);
                    _ammoName = ItemClass.GetItemClass(ammo)?.GetLocalizedItemName() ?? ammo;
                }
                else _ammoName = "";
                _loaded = held.Meta;

                _carried = _ammo.type != 0 ? inv.GetItemCount(_ammo) + (player.bag?.GetItemCount(_ammo) ?? 0) + BeyondStorage.AmmoInStorage(_ammo)
                    + (Config.StorageReload && !Storage.Supply.StoodDown ? Storage.Supply.Count(_ammo.type) : 0) : 0;

                _hasQuality = held.HasQuality && held.Quality > 0;
                _quality = held.Quality;
                _qualityColor = QualityInfo.GetQualityColor(_quality);
                _hasDur = held.MaxUseTimes > 0;
                _dur = _hasDur ? Mathf.Clamp01((held.MaxUseTimes - held.UseTimes) / (float)held.MaxUseTimes) : 1f;
                _durPercent = Mathf.RoundToInt(_dur * 100f);
                _icon = ic.GetIconName() ?? "";
                _iconTint = ic.GetIconTint(held);
                _name = ic.GetLocalizedItemName() ?? "";
            }
            _show = ic != null && (_hasQuality || _hasAmmo) && !player.IsDead() && !hudHidden;
            string after = _show + _icon + _name + _quality + _durPercent + _hasAmmo + _loaded + "/" + _carried + _ammoName + _hasDur + _iconTint;
            return before != after;
        }

        public override bool GetBindingValueInternal(ref string value, string bindingName)
        {
            switch (bindingName)
            {
                case "mui_show": value = _show.ToString(); return true;
                case "mui_icon": value = _icon; return true;
                case "mui_showicon": value = Shows(HideIcon).ToString(); return true;
                case "mui_showcarried": value = (_hasAmmo && _show && Shows(HideCarried)).ToString(); return true;
                case "mui_showammoname": value = (_hasAmmo && _show && Shows(HideAmmoName)).ToString(); return true;
                case "mui_icontint": value = Rgba(_iconTint); return true;
                case "mui_name": value = _name; return true;
                case "mui_hasquality": value = (_hasQuality && Shows(HideQuality)).ToString(); return true;
                case "mui_quality": value = string.Format(Localization.Get("mothuiQuality"), _quality); return true;
                case "mui_qualitycolor": value = Rgba(_qualityColor); return true;
                case "mui_hasdur": value = (_hasDur && _show && Shows(HideDurability)).ToString(); return true;
                case "mui_dur": value = _dur.ToCultureInvariantString(); return true;
                case "mui_durtext": value = _durPercent + "%"; return true;
                case "mui_durcolor": value = Rgba(_dur <= LowDurability ? Config.Accent : new Color(0.925f, 0.937f, 0.945f, 0.88f)); return true;
                case "mui_hasammo": value = (_hasAmmo && _show).ToString(); return true;
                case "mui_loaded": value = _loaded.ToString(); return true;
                case "mui_carried": value = "/ " + _carried; return true;
                case "mui_ammoname": value = _ammoName; return true;
            }
            return base.GetBindingValueInternal(ref value, bindingName);
        }

        XUiView V(string id) => GetChildById(id)?.ViewComponent;

        static float Printed(XUiView v, string text)
        {
            UILabel l = v?.UiTransform != null ? v.UiTransform.GetComponent<UILabel>() : null;
            if (l == null) return 0f;
            l.text = text;
            return l.printedSize.x;
        }

        void Layout()
        {
            if (!_show) return;
            bool icon = Shows(HideIcon), quality = _hasQuality && Shows(HideQuality), dur = _hasDur && Shows(HideDurability);
            bool ammo = _hasAmmo, ammoName = ammo && Shows(HideAmmoName) && _ammoName.Length > 0, carried = ammo && Shows(HideCarried);
            int textX = icon ? 80 : 16;
            float left = textX + Mathf.Max(Mathf.Min(220f, Printed(V("mui_name"), _name) + 4f),
                                           quality ? 16f + Printed(V("mui_quality"), string.Format(Localization.Get("mothuiQuality"), _quality)) : 0f);
            float loadedW = ammo ? Printed(V("mui_loaded"), _loaded.ToString()) : 0f;
            float right = !ammo ? 0f : Mathf.Max(loadedW + (carried ? 4f + Printed(V("mui_carried"), "/ " + _carried) : 0f),
                                                ammoName ? Printed(V("mui_ammoname"), _ammoName) : 0f);
            int w = Mathf.RoundToInt(Mathf.Max(dur ? 260f : 150f, left + (ammo ? 24f + right : 0f) + 16f));
            int h = dur ? 100 : 76;
            w = Mathf.Min(w, 344);

            Place("held", 344 - w, -(100 - h));
            Size("mui_glass", w, h);
            Size("mui_rim", w, h);
            Size("mui_hshade", w + 36, h + 36);
            Place("mui_name", textX, -14);
            Place("mui_qualitydot", textX + 1, -51);
            Place("mui_quality", textX + 16, -45);
            int carriedX = w - 16 - 54;
            Place("mui_carried", carriedX, -26);
            Place("mui_loaded", (carried ? carriedX - 4 : w - 16) - 82, -8);
            Place("mui_ammoname", w - 16 - 138, -56);
            Place("mui_durrow", 16, -76);
            int row = w - 32;
            Size("mui_durrow", row, 18);
            SizeAll(GetChildById("mui_durbar"), row - 96 - 58, 4);
            Place("mui_durtext", row - 50, 1);
        }

        static void SizeAll(XUiController c, int w, int h)
        {
            if (c == null) return;
            var z = new Vector2i(w, h);
            if (c.ViewComponent != null && c.ViewComponent.Size != z) c.ViewComponent.Size = z;
            foreach (XUiController child in c.Children) SizeAll(child, w, h);
        }

        void Place(string id, int x, int y)
        {
            XUiView v = V(id);
            var p = new Vector2i(x, y);
            if (v != null && v.Position != p) v.Position = p;
        }

        void Size(string id, int w, int h)
        {
            XUiView v = V(id);
            var z = new Vector2i(w, h);
            if (v != null && v.Size != z) v.Size = z;
        }

        public static string Rgba(Color c)
        {
            Color32 k = c;
            return k.r + "," + k.g + "," + k.b + "," + k.a;
        }
    }
}
