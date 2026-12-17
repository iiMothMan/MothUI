using System.Collections.Generic;
using UnityEngine;

namespace MothUI
{
    public static class TextCenter
    {
        static readonly Dictionary<long, int> _nudge = new Dictionary<long, int>();

        public static int Nudge(XUiV_Label label)
        {
            UILabel u = label?.label;
            Font f = u != null ? u.trueTypeFont : null;
            if (f == null || u.fontSize <= 0) return 0;
            int size = u.fontSize;
            long key = ((long)f.GetInstanceID() << 16) ^ size;
            if (_nudge.TryGetValue(key, out int n)) return n;
            n = 0;
            f.RequestCharactersInTexture(")H", size, FontStyle.Normal);
            if (f.GetCharacterInfo(')', out CharacterInfo bracket, size, FontStyle.Normal) && f.GetCharacterInfo('H', out CharacterInfo caps, size, FontStyle.Normal)
                && bracket.maxY > bracket.minY && caps.maxY > caps.minY)
                n = Mathf.RoundToInt((caps.maxY + caps.minY) / 2f - (bracket.maxY + bracket.minY) / 2f);
            _nudge[key] = n;
            return n;
        }
    }
}
