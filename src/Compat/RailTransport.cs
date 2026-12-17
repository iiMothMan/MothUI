using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Xml.Linq;

namespace MothUI
{
    public static class RailTransport
    {
        public const string ModName = "Rail_Transport_System";
        static readonly string[] Windows = { "windowSkillList", "windowSkillAttributeInfo", "itemInfoPanel", "windowCraftingList", "focusedBlockHealth", "windowCreative2" };
        static readonly Dictionary<string, XElement> _mine = new Dictionary<string, XElement>();

        public static void Keep(XElement root)
        {
            _mine.Clear();
            foreach (string id in Windows)
            {
                XElement w = Window(root, id);
                if (w != null) _mine[id] = new XElement(w);
            }
        }

        public static void Adopt(XElement root)
        {
            if (_mine.Count == 0 || !ModManager.ModLoaded(ModName)) return;
            var done = new List<string>();
            foreach (KeyValuePair<string, XElement> kv in _mine)
            {
                XElement theirs = Window(root, kv.Key);
                if (theirs == null || XNode.DeepEquals(theirs, kv.Value)) continue;
                if (kv.Key == "windowCreative2")
                {
                    Headers(kv.Value, theirs);
                    continue;
                }
                var mine = new XElement(kv.Value);
                string visible = (string)theirs.Attribute("visible");
                if (visible != null && mine.Attribute("visible") == null) mine.SetAttributeValue("visible", visible);
                if (kv.Key == "windowSkillList") SkillList(mine, theirs);
                else if (kv.Key == "windowSkillAttributeInfo") AttributeInfo(mine, theirs);
                else if (kv.Key == "itemInfoPanel") ItemCard(mine, theirs);
                theirs.ReplaceWith(mine);
                done.Add(kv.Key);
            }
            if (done.Count > 0)
                Log.Out("[MothUI] Rail Transport System: MothUI's " + string.Join(", ", done.ToArray()) + " kept, with RTS's parts moved in.");
        }

        static void SkillList(XElement mine, XElement theirs)
        {
            XElement content = Child(mine, "content"), header = Child(content, "categoryHeader");
            XElement grid = Named(header, "categories"), theirGrid = Named(theirs, "categories");

            if (grid != null && Int(theirGrid, "cols") > Int(grid, "cols"))
                grid.SetAttributeValue("cols", Int(theirGrid, "cols"));
            string list = (string)Named(theirs, "vanillaSkillList")?.Attribute("visible");
            if (list != null)
            {
                XElement rows = Child(content, "mui_list");
                rows?.SetAttributeValue("name", "vanillaSkillList");
                rows?.SetAttributeValue("visible", list);
                Child(content, "tableHeader")?.SetAttributeValue("visible", list);
            }
            Move(Named(theirs, "rtsTraderReputationList"), content, "28,-84");
        }

        static void AttributeInfo(XElement mine, XElement theirs)
        {
            XElement content = Child(mine, "content");
            string table = (string)Named(theirs, "tableBox")?.Attribute("visible");
            if (content != null && table != null)
            {
                var box = new XElement("rect", new XAttribute("name", "tableBox"), new XAttribute("pos", "0,0"),
                    new XAttribute("width", (string)content.Attribute("width") ?? "720"), new XAttribute("height", (string)content.Attribute("height") ?? "632"),
                    new XAttribute("visible", table));
                List<XElement> parts = content.Elements().Where(e => (string)e.Attribute("name") == "tableHeader" ||
                    (string)e.Attribute("name") == "levels" || e.Name.LocalName == "mui_skill_details").ToList();
                foreach (XElement p in parts) p.Remove();
                box.Add(parts);
                content.Add(box);
            }

            XElement dial = Move(Named(theirs, "rtsTraderProgressBox"), content, "0,0");
            if (dial != null)
            {
                const float s = 0.745f;
                Scale(dial, s);
                int w = Int(dial, "width");
                dial.SetAttributeValue("pos", (720 - w) / 2 + "," + (int)Math.Round(-166 - 175 * s));
            }
        }

        static void Headers(XElement mine, XElement theirs)
        {
            string glass = (string)mine.Descendants("headerbg").FirstOrDefault(h => h.Attribute("backcolor") != null)?.Attribute("backcolor");
            if (glass == null) return;
            foreach (XElement h in theirs.Descendants("headerbg").Where(h => h.Attribute("backcolor") == null))
                h.SetAttributeValue("backcolor", glass);
        }

        static void Scale(XElement root, float s)
        {
            foreach (XElement e in root.DescendantsAndSelf())
            {
                foreach (string a in new[] { "pos", "size" })
                {
                    string[] p = ((string)e.Attribute(a) ?? "").Split(',');
                    if (p.Length == 2 && Num(p[0], out float x) && Num(p[1], out float y))
                        e.SetAttributeValue(a, (int)Math.Round(x * s) + "," + (int)Math.Round(y * s));
                }
                foreach (string a in new[] { "width", "height", "font_size" })
                    if (Num((string)e.Attribute(a), out float v)) e.SetAttributeValue(a, Math.Max(1, (int)Math.Round(v * s)));
            }
        }

        static void ItemCard(XElement mine, XElement theirs)
        {
            XElement core = Named(theirs, "rtsDyeCore");
            string plain = (string)theirs.Descendants("sprite").FirstOrDefault(s => (string)s.Attribute("name") == "itemPreview")?.Attribute("visible");
            string dyed = (string)core?.Attribute("visible");
            if (core == null || plain == null || dyed == null) return;
            int n = 0;
            foreach (XElement icon in mine.Descendants("sprite").Where(s => (string)s.Attribute("sprite") == "{itemicon}" && s.Attribute("visible") == null).ToList())
            {
                var under = new XElement(icon);
                under.SetAttributeValue("name", "rtsDyeCore" + (n == 0 ? "" : n.ToString()));
                under.SetAttributeValue("sprite", (string)core.Attribute("sprite"));
                if (core.Attribute("atlas") != null) under.SetAttributeValue("atlas", (string)core.Attribute("atlas"));
                under.SetAttributeValue("depth", Int(icon, "depth") - 1);
                under.SetAttributeValue("visible", dyed);
                var over = new XElement(icon);
                over.SetAttributeValue("name", "rtsItemPreview" + (n == 0 ? "" : n.ToString()));
                over.SetAttributeValue("color", "255,255,255,255");
                over.SetAttributeValue("visible", dyed);
                icon.SetAttributeValue("visible", plain);
                icon.AddBeforeSelf(under);
                icon.AddAfterSelf(over);
                n++;
            }
        }

        static XElement Move(XElement part, XElement into, string pos)
        {
            if (part == null || into == null) return null;
            var copy = new XElement(part);
            copy.SetAttributeValue("pos", pos);
            foreach (XElement s in copy.Elements("sprite").Where(s => (string)s.Attribute("name") == "background" || (string)s.Attribute("name") == "backgroundMain"))
                s.SetAttributeValue("visible", "false");
            into.Add(copy);
            return copy;
        }

        static XElement Window(XElement root, string name) => root.Elements("window").FirstOrDefault(w => (string)w.Attribute("name") == name);

        static XElement Child(XElement e, string name) => e?.Elements().FirstOrDefault(c => (string)c.Attribute("name") == name);

        static XElement Named(XElement e, string name) => e?.Descendants().FirstOrDefault(c => (string)c.Attribute("name") == name);

        static int Int(XElement e, string attr) => int.TryParse((string)e?.Attribute(attr), NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) ? v : 0;

        static bool Num(string s, out float v) => float.TryParse((s ?? "").Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out v);
    }
}
