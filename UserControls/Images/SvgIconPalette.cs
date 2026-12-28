// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

using System.Xml.Linq;

namespace UserControls
{
    internal static class SvgIconPalette
    {
        // Static methods                                                                                                           
        internal static void ApplyDark(XElement root)
        {
            foreach (XElement element in root.DescendantsAndSelf())
            {
                ConvertAttribute(element, "fill");
                ConvertAttribute(element, "stroke");
            }
        }
        // A drawing overrules the table with a data-dark-fill or a data-dark-stroke attribute next to the color.
        private static void ConvertAttribute(XElement element, string name)
        {
            XAttribute color = element.Attribute(name);
            if (color == null) return;
            //
            color.Value = (string)element.Attribute("data-dark-" + name) ?? ConvertColor(color.Value);
        }
        private static string ConvertColor(string value)
        {
            switch (value.ToLowerInvariant())
            {
                case "#000":
                case "#000000":
                case "#4c4c4c":
                case "#5a5a5a": return "#C5CCD6";
                case "#1e78e6": return "#4C9DFF";
                // The grays keep their order against the outline, so the lightest fill becomes the darkest.
                // #dddddd is the middle band of the color scales and stays as drawn.
                case "#787878": return "#929292";
                case "#9a9a9a": return "#747474";
                case "#b4b4b4": return "#666666";
                case "#c8c8c8": return "#5C5C5C";
                case "#dcdcdc": return "#515151";
                case "#ececec": return "#494949";
                case "#fff":
                case "#ffffff": return "#30363E";
                default: return value;
            }
        }
    }
}
