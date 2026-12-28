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
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Runtime.CompilerServices;
using System.Windows.Forms;
using FastColoredTextBoxNS;

namespace UserControls
{
    public static class DarkTheme
    {
        // Variables                                                                                                                
        public static readonly Color Surface = Color.FromArgb(41, 45, 51);
        public static readonly Color Input = Color.FromArgb(31, 35, 40);
        public static readonly Color Text = Color.FromArgb(197, 204, 214);
        public static readonly Color Muted = Color.FromArgb(155, 164, 176);
        public static readonly Color Border = Color.FromArgb(63, 69, 77);
        public static readonly Color GridLine = Color.FromArgb(53, 59, 66);
        public static readonly Color DeleteColor = Color.FromArgb(255, 107, 102);
        private static readonly ConditionalWeakTable<TextStyle, Action> _editorStyles =
            new ConditionalWeakTable<TextStyle, Action>();
        private static readonly ConditionalWeakTable<Button, Action> _standardButtons = new ConditionalWeakTable<Button, Action>();
        private static bool _switching;
        public static readonly Color ErrorBackground = Color.FromArgb(99, 46, 52);
        public static readonly Color Hover = Color.FromArgb(54, 74, 94);
        public static readonly Color Selection = Color.FromArgb(37, 83, 133);
        public static readonly Color Accent = Color.FromArgb(104, 175, 255);
        internal static readonly Brush TextBrush = new SolidBrush(Text);
        internal static readonly Brush CommentBrush = new SolidBrush(Color.FromArgb(150, 210, 150));


        // Properties                                                                                                               
        public static bool Enabled { get; private set; }
        internal static Color HiddenText { get { return Enabled ? Muted : Color.Gray; } }
        public static Color Ink { get { return Enabled ? Text : Color.Black; } }


        // Static methods                                                                                                           
        public static void Enable()
        {
            Switch(true);
        }
        public static void Switch(bool dark)
        {
            dark &= !SystemInformation.HighContrast;
            if (dark == Enabled) return;
            Enabled = dark;
#pragma warning disable WFO5001
            Application.SetColorMode(dark ? SystemColorMode.Dark : SystemColorMode.Classic);
#pragma warning restore WFO5001
            CaeGlobals.DpiAwareMessageBox.ApplyDarkTheme = dark ? Apply : null;
            if (dark) ToolStripManager.Renderer = new DarkToolStripRenderer();
            else ToolStripManager.RenderMode = ToolStripManagerRenderMode.Professional;
            SvgIcons.RefreshPalette();
            foreach (var style in _editorStyles) style.Value();
            List<Form> forms = new List<Form>();
            foreach (Form form in Application.OpenForms) forms.Add(form);
            _switching = true;
            try
            {
                foreach (Form form in forms)
                {
                    if (form.IsDisposed || form.Parent != null || form.InvokeRequired) continue;
                    Apply(form);
                    form.Invalidate(true);
                }
            }
            finally { _switching = false; }
        }
        // The text buffer keeps style references, so update the brushes without replacing its text or undo history.
        internal static TextStyle CreateTextStyle(Brush light, Brush dark, FontStyle font, bool highlight = false)
        {
            SolidBrush background = highlight ? new SolidBrush(Color.Empty) : null;
            TextStyle style = new TextStyle(light, background, font);
            Action update = () =>
            {
                style.ForeBrush = Enabled ? dark : light;
                if (background != null)
                    background.Color = Enabled ? Color.FromArgb(34, 64, 46) : Color.FromArgb(230, 255, 230);
            };
            update();
            _editorStyles.Add(style, update);
            return style;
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
            if ((!Enabled && !_switching) || control == null || control.IsDisposed) return;
            if (_switching && control is ModelTree model) model.RefreshPalette();
            else ApplyColors(control);
        }
        internal static void ApplyColors(Control control)
        {
            if (_switching)
            {
                if (control is PlotView plot) plot.ApplyPalette();
                if (control.IsHandleCreated)
                {
                    if (control is Form form && form.TopLevel)
                    {
                        int dark = Enabled ? 1 : 0;
                        DwmSetWindowAttribute(form.Handle, 20, ref dark, sizeof(int));
                    }
                    // Combo, scroll bar and tab renderers cache the system palette for the lifetime of their native handle.
                    if ((control is ComboBox && !(control.Parent is ToolStrip)) || control is TabControl || control is ScrollBar)
                        RecreateHandle(control);
                    else if (control is TextBoxBase || control is TreeView || control is ListView || control is ListBox ||
                             control is ButtonBase || control is FastColoredTextBox)
                        SetWindowTheme(control.Handle, Enabled ? "DarkMode_Explorer" : "Explorer", null);
                }
            }
            if (control is GroupBox group)
            {
                group.Paint -= PaintGroup;
                if (Enabled) group.Paint += PaintGroup;
            }
            if (Enabled) DarkBorder.Attach(control);
            if (control is PropertyGrid properties)
            {
                if (_switching) RefreshScrollBars(properties);
                properties.BackColor = Enabled ? Surface : SystemColors.Control;
                properties.ViewBackColor = Enabled ? Input : SystemColors.Window;
                properties.ViewForeColor = Enabled ? Text : SystemColors.WindowText;
                properties.ViewBorderColor = Enabled ? Border : SystemColors.ControlDark;
                properties.LineColor = Enabled ? Color.FromArgb(37, 41, 46) : SystemColors.InactiveBorder;
                properties.CategoryForeColor = Enabled ? Text : SystemColors.ControlText;
                properties.CategorySplitterColor = Enabled ? Border : SystemColors.Control;
                properties.HelpBackColor = Enabled ? Surface : SystemColors.Control;
                properties.HelpForeColor = Enabled ? Text : SystemColors.ControlText;
                properties.HelpBorderColor = Enabled ? Border : SystemColors.ControlDark;
                properties.DisabledItemForeColor = Enabled ? Muted : SystemColors.GrayText;
                properties.SelectedItemWithFocusBackColor = Enabled ? Selection : SystemColors.Highlight;
                properties.SelectedItemWithFocusForeColor = Enabled ? Color.White : SystemColors.HighlightText;
                return;
            }
            if (control is DataGridView grid)
            {
                if (_switching) RefreshScrollBars(grid);
                grid.Paint -= PaintGridBorder;
                if (Enabled) grid.Paint += PaintGridBorder;
                grid.EnableHeadersVisualStyles = !Enabled;
                grid.BackgroundColor = Enabled ? Input : SystemColors.AppWorkspace;
                grid.GridColor = Enabled ? GridLine : SystemColors.ControlDark;
                ApplyCells(grid.DefaultCellStyle, Input);
                if (!grid.AlternatingRowsDefaultCellStyle.BackColor.IsEmpty)
                    grid.AlternatingRowsDefaultCellStyle.BackColor = Enabled ? Surface : Color.WhiteSmoke;
                ApplyCells(grid.ColumnHeadersDefaultCellStyle, Surface);
                ApplyCells(grid.RowHeadersDefaultCellStyle, Surface);
                return;
            }
            if (control is StatusStrip status)
            {
                status.RenderMode = Enabled ? ToolStripRenderMode.Professional : ToolStripRenderMode.System;
                status.BackColor = Enabled ? Surface : SystemColors.Control;
                foreach (ToolStripItem item in status.Items) item.ForeColor = Enabled ? Text : SystemColors.ControlText;
            }
            if (control is ToolStrip strip)
            {
                foreach (ToolStripItem item in strip.Items)
                {
                    if (item is ToolStripComboBox dropdown)
                    {
                        ComboBox combo = dropdown.ComboBox;
                        combo.DrawItem -= DrawToolbarItem;
                        if (Enabled) combo.DrawItem += DrawToolbarItem;
                        Apply(combo);
                        combo.DrawMode = Enabled ? DrawMode.OwnerDrawFixed : DrawMode.Normal;
                    }
                    else if (item is ToolStripTextBox field) Apply(field.TextBox);
                }
                strip.Invalidate();
                return;
            }
            if (!Enabled)
            {
                if (control.BackColor == Surface || control.BackColor == Input) control.ResetBackColor();
                if (control.ForeColor == Text) control.ResetForeColor();
            }
            if (control is NumericUpDown number)
            {
                foreach (Control child in number.Controls)
                {
                    if (child is TextBoxBase) continue;
                    child.Paint -= PaintSpinner;
                    if (Enabled) child.Paint += PaintSpinner;
                }
            }
            if (control is ListViewWithSelection list)
            {
                list.MouseOverColor = Enabled ? Hover : Color.FromArgb(204, 232, 255);
                list.UpdateDisabledAppearance();
            }
            if (control is CodersLabTreeView modelTree)
            {
                modelTree.MouseOverColor = Enabled ? Hover : Color.FromArgb(204, 232, 255);
                modelTree.RelatedColor = Enabled ? Color.FromArgb(82, 61, 93) : Color.FromArgb(235, 223, 235);
                modelTree.SelectionBackColor = Enabled ? Selection : SystemColors.Highlight;
                modelTree.HighlightForeErrorColor = Enabled ? DeleteColor : Color.Red;
                if (_switching) modelTree.RefreshNodeColors(modelTree.Nodes);
            }
            if (control is LinkLabel link)
            {
                link.LinkColor = Enabled ? Accent : Color.Blue;
                link.VisitedLinkColor = Enabled ? Color.Plum : Color.Purple;
                link.ActiveLinkColor = Enabled ? Color.LightSkyBlue : Color.Red;
            }
            if (control is TreeView tree) tree.LineColor = Enabled ? Muted : SystemColors.GrayText;
            if (control is FastColoredTextBox editor)
            {
                editor.IndentBackColor = Enabled ? Surface : Color.WhiteSmoke;
                editor.LineNumberColor = Enabled ? Muted : Color.Teal;
                editor.PaddingBackColor = Enabled ? Input : Color.Transparent;
                editor.CaretColor = Enabled ? Text : Color.Black;
                editor.SelectionColor = Enabled ? Color.FromArgb(110, Accent) : Color.FromArgb(60, Color.Blue);
            }
            if (control is Button standard && ApplyStandardButton(standard)) return;
            if (control is Button button && button.FlatStyle == FlatStyle.Flat)
            {
                button.FlatAppearance.BorderColor = Enabled ? Surface : Color.Empty;
                if (!Enabled)
                {
                    if (button.FlatAppearance.MouseOverBackColor == Hover) button.FlatAppearance.MouseOverBackColor = Color.Empty;
                    if (button.FlatAppearance.MouseDownBackColor == Selection)
                        button.FlatAppearance.MouseDownBackColor = Color.Empty;
                }
                else if (button.FlatAppearance.MouseOverBackColor.IsEmpty) button.FlatAppearance.MouseOverBackColor = Hover;
                if (Enabled && button.FlatAppearance.MouseDownBackColor.IsEmpty)
                    button.FlatAppearance.MouseDownBackColor = Selection;
            }
            if (!Enabled)
            {
                control.ControlAdded -= ChildAdded;
                foreach (Control child in control.Controls) Apply(child);
                return;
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
        [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "RecreateHandle")]
        private static extern void RecreateHandle(Control control);
        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr handle, int attribute, ref int value, int size);
        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        private static extern int SetWindowTheme(IntPtr handle, string theme, string classes);
        private static void RefreshScrollBars(Control parent)
        {
            foreach (Control child in parent.Controls)
            {
                if (child is ScrollBar) Apply(child);
                else RefreshScrollBars(child);
            }
        }
        private static bool ApplyStandardButton(Button button)
        {
            if (_standardButtons.TryGetValue(button, out Action restore))
            {
                if (!Enabled)
                {
                    _standardButtons.Remove(button);
                    restore();
                }
                return true;
            }
            if (!Enabled || button.FlatStyle != FlatStyle.Standard ||
                (!button.UseVisualStyleBackColor && button.BackColor != Surface && button.BackColor != SystemColors.Control))
                return false;
            //
            bool visualStyle = button.UseVisualStyleBackColor;
            _standardButtons.Add(button, () =>
            {
                button.Paint -= PaintButtonFrame;
                button.FlatStyle = FlatStyle.Standard;
                button.FlatAppearance.MouseOverBackColor = Color.Empty;
                button.FlatAppearance.MouseDownBackColor = Color.Empty;
                button.UseVisualStyleBackColor = visualStyle;
            });
            button.FlatStyle = FlatStyle.Flat;
            button.BackColor = Input;
            // The dark button renderer uses ForeColor only after it has changed, and the parent already gave this color.
            button.ForeColor = Muted;
            button.ForeColor = Text;
            button.FlatAppearance.MouseOverBackColor = Hover;
            button.FlatAppearance.MouseDownBackColor = Selection;
            button.Paint += PaintButtonFrame;
            return true;
        }
        private static void PaintButtonFrame(object sender, PaintEventArgs e)
        {
            Button button = (Button)sender;
            // Windows paints a rounded focus ring even on flat buttons. Replace it without covering the label.
            int width = button.Width;
            int height = button.Height;
            int radius = Math.Min(button.LogicalToDeviceUnits(6), Math.Min(width, height) / 2);
            if (radius < 2) return;
            using (Brush fill = new SolidBrush(button.BackColor))
            {
                int inset = Math.Min(button.LogicalToDeviceUnits(3), radius);
                e.Graphics.FillRectangle(fill, 0, 0, width, inset);
                e.Graphics.FillRectangle(fill, 0, height - inset, width, inset);
                e.Graphics.FillRectangle(fill, 0, 0, inset, height);
                e.Graphics.FillRectangle(fill, width - inset, 0, inset, height);
                e.Graphics.FillRectangle(fill, 0, 0, radius, radius);
                e.Graphics.FillRectangle(fill, width - radius, 0, radius, radius);
                e.Graphics.FillRectangle(fill, 0, height - radius, radius, radius);
                e.Graphics.FillRectangle(fill, width - radius, height - radius, radius, radius);
            }
            using (Pen border = new Pen(button.Focused ? Accent : Border))
                e.Graphics.DrawRectangle(border, 0, 0, width - 1, height - 1);
        }
        private static void DrawToolbarItem(object sender, DrawItemEventArgs e)
        {
            ComboBox combo = (ComboBox)sender;
            bool field = (e.State & DrawItemState.ComboBoxEdit) != 0;
            bool selected = !field && (e.State & DrawItemState.Selected) != 0;
            using (Brush brush = new SolidBrush(selected ? Selection : Input)) e.Graphics.FillRectangle(brush, e.Bounds);
            if (e.Index < 0 || e.Index >= combo.Items.Count) return;
            Color ink = !combo.Enabled ? Muted : selected ? Color.White : Text;
            TextRenderer.DrawText(e.Graphics, combo.GetItemText(combo.Items[e.Index]), e.Font, e.Bounds, ink,
                                  TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                                  TextFormatFlags.EndEllipsis);
            if (field && combo.Focused && !combo.DroppedDown) e.DrawFocusRectangle();
        }
        private static void PaintSpinner(object sender, PaintEventArgs e)
        {
            Control buttons = (Control)sender;
            Graphics graphics = e.Graphics;
            graphics.Clear(Input);
            Point mouse = buttons.PointToClient(Control.MousePosition);
            int half = buttons.Height / 2;
            if (buttons.Enabled && buttons.ClientRectangle.Contains(mouse))
            {
                using (Brush brush = new SolidBrush(buttons.Capture ? Selection : Hover))
                    graphics.FillRectangle(brush, 0, mouse.Y < half ? 0 : half, buttons.Width, half);
            }
            int x = buttons.Width / 2;
            int size = Math.Max(2, buttons.LogicalToDeviceUnits(3));
            using (Brush brush = new SolidBrush(buttons.Enabled ? Text : Muted))
            {
                for (int i = 0; i < 2; i++)
                {
                    int y = i * half + half / 2;
                    int direction = i == 0 ? 1 : -1;
                    graphics.FillPolygon(brush, new Point[] { new Point(x - size, y + direction),
                                         new Point(x + size, y + direction), new Point(x, y + direction * (1 - size)) });
                }
            }
        }
        // DataGridView draws its frame in the client area along with the cells.
        private static void PaintGridBorder(object sender, PaintEventArgs e)
        {
            DataGridView grid = (DataGridView)sender;
            if (grid.BorderStyle == BorderStyle.None) return;
            Rectangle bounds = grid.ClientRectangle;
            bounds.Width--;
            bounds.Height--;
            using (Pen pen = new Pen(Border))
            {
                e.Graphics.DrawRectangle(pen, bounds);
                if (grid.BorderStyle == BorderStyle.Fixed3D)
                {
                    bounds.Inflate(-1, -1);
                    e.Graphics.DrawRectangle(pen, bounds);
                }
            }
        }
        private static void PaintGroup(object sender, PaintEventArgs e)
        {
            GroupBox group = (GroupBox)sender;
            DrawGroup(group, e.Graphics, 7, group.Font.Height / 2);
        }
        internal static void DrawGroup(GroupBox group, Graphics graphics, int left, int top)
        {
            graphics.Clear(group.BackColor);
            using (Pen pen = new Pen(Border))
                graphics.DrawRectangle(pen, 0, top, group.Width - 1, group.Height - top - 1);
            TextRenderer.DrawText(graphics, group.Text, group.Font, new Point(left, 0), group.ForeColor, group.BackColor);
        }
        private static void ChildAdded(object sender, ControlEventArgs e)
        {
            Apply(e.Control);
        }
        private static void ApplyCells(DataGridViewCellStyle style, Color background)
        {
            style.BackColor = Enabled ? background : background == Input ? SystemColors.Window : SystemColors.Control;
            style.ForeColor = Enabled ? Text : SystemColors.WindowText;
            style.SelectionBackColor = Enabled ? Selection : SystemColors.Highlight;
            style.SelectionForeColor = Enabled ? Color.White : SystemColors.HighlightText;
        }
    }
}
