// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

using System;
using System.Drawing;
using System.Windows.Forms;
using FastColoredTextBoxNS;

namespace UserControls
{
    public static class DarkTheme
    {
        // Variables                                                                                                                
        public static readonly Color Surface = Color.FromArgb(41, 45, 51);
        public static readonly Color Input = Color.FromArgb(31, 35, 40);
        public static readonly Color Text = Color.FromArgb(222, 227, 234);
        public static readonly Color Muted = Color.FromArgb(155, 164, 176);
        public static readonly Color Border = Color.FromArgb(75, 82, 91);
        public static readonly Color ErrorBackground = Color.FromArgb(99, 46, 52);
        public static readonly Color Hover = Color.FromArgb(54, 74, 94);
        public static readonly Color Selection = Color.FromArgb(37, 83, 133);
        public static readonly Color Accent = Color.FromArgb(104, 175, 255);


        // Properties                                                                                                               
        public static bool Enabled { get; private set; }
        internal static Color HiddenText { get { return Enabled ? Muted : Color.Gray; } }
        public static Color Ink { get { return Enabled ? Text : Color.Black; } }


        // Static methods                                                                                                           
        public static void Enable()
        {
            if (SystemInformation.HighContrast) return;
            // The native controls and the SVG cache both select their palette before the first window is created.
#pragma warning disable WFO5001
            Application.SetColorMode(SystemColorMode.Dark);
#pragma warning restore WFO5001
            Enabled = true;
        }
        // Only for the built-in curve colors. User-defined curves keep their selected colors.
        internal static Color DefaultCurveColor(Color color)
        {
            if (!Enabled) return color;
            if (color == Color.Black) return Text;
            return color.GetBrightness() < 0.6F ? ControlPaint.Light(color, 0.45F) : color;
        }
        public static void Apply(Control control)
        {
            if (!Enabled || control == null || control.IsDisposed) return;
            if (control is PropertyGrid properties)
            {
                properties.BackColor = Surface;
                properties.ViewBackColor = Input;
                properties.ViewForeColor = Text;
                properties.ViewBorderColor = Border;
                properties.LineColor = Surface;
                properties.CategoryForeColor = Text;
                properties.CategorySplitterColor = Border;
                properties.HelpBackColor = Surface;
                properties.HelpForeColor = Text;
                properties.HelpBorderColor = Border;
                properties.DisabledItemForeColor = Muted;
                properties.SelectedItemWithFocusBackColor = Selection;
                properties.SelectedItemWithFocusForeColor = Color.White;
                return;
            }
            if (control is DataGridView grid)
            {
                grid.EnableHeadersVisualStyles = false;
                grid.BackgroundColor = Input;
                grid.GridColor = Border;
                ApplyCells(grid.DefaultCellStyle, Input);
                if (!grid.AlternatingRowsDefaultCellStyle.BackColor.IsEmpty)
                    grid.AlternatingRowsDefaultCellStyle.BackColor = Surface;
                ApplyCells(grid.ColumnHeadersDefaultCellStyle, Surface);
                ApplyCells(grid.RowHeadersDefaultCellStyle, Surface);
                return;
            }
            if (control is StatusStrip status)
            {
                status.RenderMode = ToolStripRenderMode.Professional;
                status.BackColor = Surface;
                foreach (ToolStripItem item in status.Items) item.ForeColor = Text;
            }
            if (control is ToolStrip) return;
            if (control is ListViewWithSelection list) list.MouseOverColor = Hover;
            if (control is CodersLabTreeView modelTree)
            {
                modelTree.MouseOverColor = Hover;
                modelTree.RelatedColor = Color.FromArgb(82, 61, 93);
                modelTree.SelectionBackColor = Selection;
                modelTree.HighlightForeErrorColor = Color.Salmon;
            }
            if (control is LinkLabel link)
            {
                link.LinkColor = Accent;
                link.VisitedLinkColor = Color.Plum;
                link.ActiveLinkColor = Color.LightSkyBlue;
            }
            if (control is TreeView tree) tree.LineColor = Muted;
            if (control is FastColoredTextBox editor)
            {
                editor.IndentBackColor = Surface;
                editor.LineNumberColor = Muted;
                editor.PaddingBackColor = Input;
                editor.CaretColor = Text;
                editor.SelectionColor = Color.FromArgb(110, Accent);
            }
            if (control is Button button && button.FlatStyle == FlatStyle.Flat)
            {
                button.FlatAppearance.BorderColor = Surface;
                if (button.FlatAppearance.MouseOverBackColor.IsEmpty) button.FlatAppearance.MouseOverBackColor = Hover;
                if (button.FlatAppearance.MouseDownBackColor.IsEmpty) button.FlatAppearance.MouseDownBackColor = Selection;
            }
            Color back = control.BackColor;
            if (control is TextBoxBase || control is ListControl || control is ListView || control is TreeView ||
                control is FastColoredTextBox || control is NumericUpDown || back == SystemColors.Window)
                control.BackColor = Input;
            else if (control is Form || control is TabPage || back == Color.White || back == SystemColors.Control ||
                     back == Color.WhiteSmoke || back == Color.Gainsboro)
                control.BackColor = Surface;
            if (control.ForeColor.IsSystemColor || control.ForeColor == Color.Black) control.ForeColor = Text;
            if (control is ContainerControl || control is Panel || control is GroupBox || control is TabControl)
            {
                control.ControlAdded -= ChildAdded;
                control.ControlAdded += ChildAdded;
            }
            foreach (Control child in control.Controls) Apply(child);
        }
        private static void ChildAdded(object sender, ControlEventArgs e)
        {
            Apply(e.Control);
        }
        private static void ApplyCells(DataGridViewCellStyle style, Color background)
        {
            style.BackColor = background;
            style.ForeColor = Text;
            style.SelectionBackColor = Selection;
            style.SelectionForeColor = Color.White;
        }
    }
}
