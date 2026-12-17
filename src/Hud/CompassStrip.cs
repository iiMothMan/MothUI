using System.Collections.Generic;
using UnityEngine;

namespace MothUI
{
    public class XUiC_CompassStrip : XUiController
    {
        const float Span = 90f, Fade = 12f;
        float _centre = 252f, _width = 400f;
        readonly List<Mark> _marks = new List<Mark>();

        struct Mark
        {
            public Transform T;
            public UIWidget W;
            public float Angle, Y;
        }

        public override void Init()
        {
            base.Init();
            for (int i = 0; i < 8; i++) Add("mui_c" + i, i * 45f);
            int t = 0;
            for (int step = 0; step < 24; step++)
                if (step % 3 != 0) Add("mui_t" + t++, step * 15f);
        }

        void Add(string id, float angle)
        {
            XUiView v = GetChildById(id)?.ViewComponent;
            if (v?.UiTransform == null) return;
            _marks.Add(new Mark { T = v.UiTransform, W = v.UiTransform.GetComponent<UIWidget>(), Angle = angle, Y = v.Position.y });
        }

        public override bool ParseAttribute(string _name, string _value)
        {
            switch (_name)
            {
                case "centre": _centre = float.Parse(_value, System.Globalization.CultureInfo.InvariantCulture); return true;
                case "span_width": _width = float.Parse(_value, System.Globalization.CultureInfo.InvariantCulture); return true;
            }
            return base.ParseAttribute(_name, _value);
        }

        public override void Update(float _dt)
        {
            base.Update(_dt);
            EntityPlayerLocal player = xui.playerUI?.entityPlayer;
            float heading = player?.playerCamera != null ? player.playerCamera.transform.eulerAngles.y : 0f;
            float perDegree = _width / Span;
            foreach (Mark m in _marks)
            {
                if (m.T == null) continue;
                float d = Mathf.DeltaAngle(heading, m.Angle);
                float a = Mathf.Clamp01((Span / 2f - Mathf.Abs(d)) / Fade);
                if (m.W != null && !Mathf.Approximately(m.W.alpha, a)) m.W.alpha = a;
                var p = new Vector3(Mathf.Round(_centre + d * perDegree), m.Y, m.T.localPosition.z);
                if (m.T.localPosition != p) m.T.localPosition = p;
            }
        }
    }
}
