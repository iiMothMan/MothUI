using UnityEngine;

namespace MothUI
{
    public class XUiC_BlockHealth : XUiC_FocusedBlockHealth
    {
        static readonly Color32 Red = new Color32(229, 72, 77, 255), Amber = new Color32(224, 176, 74, 255), Green = new Color32(143, 203, 91, 255);
        readonly CachedStringFormatterXuiRgbaColor _colour = new CachedStringFormatterXuiRgbaColor();
        UIRoot _root;
        int _placedY = int.MinValue;
        float _placedSize = -1f;

        public override void OnOpen()
        {
            base.OnOpen();
            RefreshBindings();
            _placedY = int.MinValue;
            _placedSize = -1f;
        }

        public override void Update(float _dt)
        {
            base.Update(_dt);
            Place();
        }

        void Place()
        {
            XUiView w = ViewComponent;
            Transform t = w?.UiTransform;
            if (t?.parent == null) return;
            if (_root == null) _root = NGUITools.FindInParents<UIRoot>(t);
            if (_root == null) return;
            float rootScale = Mathf.Abs(_root.transform.lossyScale.y), above = Mathf.Abs(t.parent.lossyScale.y), psa = _root.pixelSizeAdjustment;
            if (rootScale <= 0f || above <= 0f || psa <= 0f) return;
            float size = Config.BlockHealthSize;
            float below = Screen.height * 0.059f * Config.CrossBlockSize * 0.5f + 6f;
            int y = -Mathf.RoundToInt(below / (above / rootScale / psa) + 4f * size);
            if (y == _placedY && size == _placedSize) return;
            _placedY = y;
            _placedSize = size;
            w.Position = new Vector2i(w.Position.x, y);
            t.localPosition = new Vector3(t.localPosition.x, y, t.localPosition.z);
            t.localScale = new Vector3(size, size, 1f);
        }

        public override bool GetBindingValueInternal(ref string _value, string _bindingName)
        {
            switch (_bindingName)
            {
                case "mui_fillcolor":
                    float f = Mathf.Clamp01(fill);
                    _value = _colour.Format(f < 0.5f ? Color32.Lerp(Red, Amber, f * 2f) : Color32.Lerp(Amber, Green, (f - 0.5f) * 2f));
                    return true;
                case "mui_text":
                    _value = (text ?? "").Replace("/", " / ");
                    return true;
            }
            return base.GetBindingValueInternal(ref _value, _bindingName);
        }
    }
}
