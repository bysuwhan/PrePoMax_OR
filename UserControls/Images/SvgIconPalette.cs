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
        internal static void ApplyDark(XElement root, string name)
        {
            foreach (XElement element in root.DescendantsAndSelf())
            {
                XAttribute fill = element.Attribute("fill");
                XAttribute stroke = element.Attribute("stroke");
                if (fill != null) fill.Value = (string)element.Attribute("data-dark-fill") ?? ConvertColor(fill.Value, name);
                if (stroke != null) stroke.Value = ConvertColor(stroke.Value, name);
            }
        }
        private static string ConvertColor(string value, string name)
        {
            switch (value.ToLowerInvariant())
            {
                case "#4c4c4c": return "#D7DEE8";
                case "#1e78e6": return "#68AFFF";
                case "#9a9a9a": return "#747474";
                case "#787878": return name == "NoEdges" ? "#808080" : "#929292";
                case "#a8a8a8": return name == "NoEdges" ? "#ACACAC" : value;
                case "#e41a1a": return name == "Delete" ? System.Drawing.ColorTranslator.ToHtml(DarkTheme.DeleteColor) : value;
                case "#000":
                case "#000000": return "#D7DEE8";
                case "#ffffff":
                case "#fff":
                    if (name == "NoEdges") return "#DEDEDE";
                    if (name == "NoResult" || name == "OK" || name == "Close_White" || name == "Warning" ||
                        name.EndsWith("_small_features", System.StringComparison.Ordinal)) return value;
                    return "#30363E";
                case "#ececec":
                    if (name == "Geometry" || name == "GeomPart" || name == "BasePart" || name == "Part" || name == "Mesh" ||
                        name == "Element_set" || name == "Surface" || name == "Bc" || name == "Load") return "#494949";
                    return value;
                default: return value;
            }
        }
    }
}
