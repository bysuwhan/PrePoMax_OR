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
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.CompilerServices;
using System.Windows.Forms;
using FastColoredTextBoxNS;
using Microsoft.Win32;

namespace UserControls
{
    public static class DarkTheme
    {
        // Variables                                                                                                                
        public static readonly Color Surface = Color.FromArgb(43, 43, 43);
        public static readonly Color Input = Color.FromArgb(32, 32, 32);
        public static readonly Color Text = Color.FromArgb(197, 204, 214);
        public static readonly Color Muted = Color.FromArgb(155, 164, 176);
        public static readonly Color Border = Color.FromArgb(69, 69, 69);
        public static readonly Color GridLine = Color.FromArgb(56, 56, 56);
        public static readonly Color CurrentHeader = Color.FromArgb(62, 62, 62);
        public static readonly Color DeleteColor = Color.FromArgb(255, 107, 102);
        internal static readonly Color IncompleteOnDark = Color.FromArgb(240, 168, 72);
        internal static readonly Color IncompleteOnLight = Color.FromArgb(184, 92, 0);
        private static readonly ConditionalWeakTable<TextStyle, Action> _editorStyles =
            new ConditionalWeakTable<TextStyle, Action>();
        private static readonly ConditionalWeakTable<Button, Action> _standardButtons = new ConditionalWeakTable<Button, Action>();
        private static readonly ConditionalWeakTable<object, Dictionary<string, Color[]>> _replacedColors =
            new ConditionalWeakTable<object, Dictionary<string, Color[]>>();
        private static readonly ConditionalWeakTable<TabPage, object> _visualStylePages =
            new ConditionalWeakTable<TabPage, object>();
        private static readonly ConditionalWeakTable<ToolTip, StrongBox<(IntPtr Handle, bool Dark)>> _toolTipThemes =
            new ConditionalWeakTable<ToolTip, StrongBox<(IntPtr Handle, bool Dark)>>();
        private const int TVM_GETTOOLTIPS = 0x1119;
        private const int LVM_GETTOOLTIPS = 0x104E;
        private static bool _switching;
        private static bool _wasDark;
        public static readonly Color ErrorBackground = Color.FromArgb(99, 46, 52);
        public static readonly Color Hover = Color.FromArgb(54, 74, 94);
        public static readonly Color Selection = Color.FromArgb(37, 83, 133);
        public static readonly Color Accent = Color.FromArgb(104, 175, 255);
        internal static readonly Brush TextBrush = new SolidBrush(Text);
        internal static readonly Brush CommentBrush = new SolidBrush(Color.FromArgb(150, 210, 150));


        // Properties                                                                                                               
        public static bool Enabled { get; private set; }
        public static bool IsSystemDark
        {
            get
            {
                object light = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
                                                 "AppsUseLightTheme", 1);
                return light is int value && value == 0;
            }
        }
        internal static Color HiddenText { get { return Enabled ? Muted : Color.Gray; } }
        // The text of an item that is used without the references it lost
        internal static Color IncompleteText { get { return Enabled ? IncompleteOnDark : IncompleteOnLight; } }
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
            if (dark) _wasDark = true;
#pragma warning disable WFO5001
            Application.SetColorMode(dark ? SystemColorMode.Dark : SystemColorMode.Classic);
#pragma warning restore WFO5001
            RefreshSystemCaches();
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
                // A side panel or a tab page that is on no form now would come back with its dark colors
                if (!dark) foreach (Control control in GetDarkControlsOutsideForms()) Apply(control);
            }
            finally { _switching = false; }
        }
        // The brushes and pens of the system colors keep the color they were made with until a system event tells them of the
        // change. In some sessions the event never comes and they keep drawing the previous mode. The renderer of the themed
        // buttons keeps the theme data it has opened in the same way, and a change of the colors does not renew it.
        private static void RefreshSystemCaches()
        {
            Type tracker = typeof(SystemBrushes).Assembly.GetType("System.Drawing.Internal.SystemColorTracker");
            MethodInfo refresh = tracker?.GetMethod("OnUserPreferenceChanged", BindingFlags.Static | BindingFlags.NonPublic);
            refresh?.Invoke(null, new object[] { null, new UserPreferenceChangedEventArgs(UserPreferenceCategory.Color) });
            Type renderer = typeof(System.Windows.Forms.VisualStyles.VisualStyleRenderer);
            refresh = renderer.GetMethod("OnUserPreferenceChanging", BindingFlags.Static | BindingFlags.NonPublic);
            refresh?.Invoke(null, new object[] { null, new UserPreferenceChangingEventArgs(UserPreferenceCategory.VisualStyle) });
        }
        // The forms gave their kept colors back, so a control that still keeps some was not reached through a form
        private static List<Control> GetDarkControlsOutsideForms()
        {
            HashSet<Control> controls = new HashSet<Control>();
            foreach (KeyValuePair<object, Dictionary<string, Color[]>> entry in _replacedColors)
            {
                if (entry.Value.Count == 0 || !(entry.Key is Control control)) continue;
                //
                while (control.Parent != null) control = control.Parent;
                if (!control.IsDisposed && !control.InvokeRequired) controls.Add(control);
            }
            return new List<Control>(controls);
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
            // After a dark mode a control that was made in it, but not shown yet, can still hold dark colors
            if ((!Enabled && !_switching && !_wasDark) || control == null || control.IsDisposed) return;
            if (_switching && control is ModelTree model) model.RefreshPalette();
            else ApplyColors(control);
        }
        internal static void ApplyColors(Control control)
        {
            if (control is PlotView plot) plot.ApplyPalette();
            if (control is XYPlot xyPlot) xyPlot.RefreshCurveColors();
            // Before its handle is made again, which gives the native tabs their font back
            if (control is TabControl tabs) DarkTabs.Apply(tabs);
            if (control is Form window && window.TopLevel) ApplyTitleBar(window);
            if (_switching)
            {
                if (control is ButtonBase painted) ResetPainter(painted);
                if (control.IsHandleCreated)
                {
                    if (control is Form form && form.TopLevel)
                    {
                        int dark = Enabled ? 1 : 0;
                        DwmSetWindowAttribute(form.Handle, 20, ref dark, sizeof(int));
                    }
                    // Combo, scroll bar and tab renderers cache the system palette for the lifetime of their native handle.
                    if ((control is ComboBox && !(control.Parent is ToolStrip)) || control is TabControl || control is ScrollBar ||
                        control is ProgressBar)
                    {
                        RecreateHandle(control);
                        // Windows Forms draws a dark progress bar without a theme, so that it takes the colors of the control
                        if (Enabled && control is ProgressBar) SetWindowTheme(control.Handle, " ", " ");
                    }
                    else if (control is TextBoxBase || control is TreeView || control is ListView || control is ListBox ||
                             control is ButtonBase || control is FastColoredTextBox)
                        SetWindowTheme(control.Handle, Enabled ? "DarkMode_Explorer" : null, null);
                }
            }
            if (control is ContainerControl) ApplyToolTips(control);
            if (control is TreeView || control is ListView)
            {
                control.HandleCreated -= SetNativeToolTipTheme;
                control.HandleCreated += SetNativeToolTipTheme;
                if (control.IsHandleCreated) SetNativeToolTipTheme(control, EventArgs.Empty);
            }
            if (control is GroupBox group)
            {
                group.Paint -= PaintGroup;
                if (Enabled) group.Paint += PaintGroup;
            }
            if (Enabled) DarkBorder.Attach(control);
            if (control is PropertyGrid properties)
            {
                Color[] previous = { properties.ViewBackColor, properties.ViewForeColor, properties.DisabledItemForeColor };
                SetBackColor(properties, Surface);
                properties.ViewBackColor = Themed(properties, "ViewBackColor", properties.ViewBackColor, Input);
                properties.ViewForeColor = Themed(properties, "ViewForeColor", properties.ViewForeColor, Text);
                properties.ViewBorderColor = Themed(properties, "ViewBorderColor", properties.ViewBorderColor, Border);
                properties.LineColor = Themed(properties, "LineColor", properties.LineColor, Color.FromArgb(38, 38, 38));
                properties.CategoryForeColor = Themed(properties, "CategoryForeColor", properties.CategoryForeColor, Text);
                properties.CategorySplitterColor =
                    Themed(properties, "CategorySplitterColor", properties.CategorySplitterColor, Border);
                properties.HelpBackColor = Themed(properties, "HelpBackColor", properties.HelpBackColor, Surface);
                properties.HelpForeColor = Themed(properties, "HelpForeColor", properties.HelpForeColor, Text);
                properties.HelpBorderColor = Themed(properties, "HelpBorderColor", properties.HelpBorderColor, Border);
                properties.DisabledItemForeColor =
                    Themed(properties, "DisabledItemForeColor", properties.DisabledItemForeColor, Muted);
                properties.SelectedItemWithFocusBackColor =
                    Themed(properties, "SelectedItemWithFocusBackColor", properties.SelectedItemWithFocusBackColor, Selection);
                properties.SelectedItemWithFocusForeColor =
                    Themed(properties, "SelectedItemWithFocusForeColor", properties.SelectedItemWithFocusForeColor, Color.White);
                if (_switching)
                {
                    RefreshGridChildren(properties, properties, previous);
                    DiscardGridDropDown(properties);
                }
                RequestDarkGridButtons(properties);
                return;
            }
            if (control is DataGridView grid)
            {
                if (_switching) RefreshScrollBars(grid);
                grid.HandleCreated -= ApplyCellToolTip;
                grid.HandleCreated += ApplyCellToolTip;
                if (grid.IsHandleCreated) ApplyCellToolTip(grid, EventArgs.Empty);
                grid.Paint -= PaintGridBorder;
                if (Enabled) grid.Paint += PaintGridBorder;
                grid.EnableHeadersVisualStyles = !Enabled;
                grid.BackgroundColor = Themed(grid, "BackgroundColor", grid.BackgroundColor, Input);
                grid.GridColor = Themed(grid, "GridColor", grid.GridColor, GridLine);
                ApplyCells(grid, "Cells", grid.DefaultCellStyle, Input, Selection, Color.White);
                DataGridViewCellStyle alternating = grid.AlternatingRowsDefaultCellStyle;
                if (!alternating.BackColor.IsEmpty)
                    alternating.BackColor = Themed(grid, "AlternatingBackColor", alternating.BackColor, Surface);
                ApplyCells(grid, "ColumnHeaders", grid.ColumnHeadersDefaultCellStyle, Surface, CurrentHeader, Text);
                ApplyCells(grid, "RowHeaders", grid.RowHeadersDefaultCellStyle, Surface, CurrentHeader, Text);
                return;
            }
            if (control is StatusStrip status)
            {
                status.RenderMode = Enabled ? ToolStripRenderMode.Professional : ToolStripRenderMode.System;
                SetBackColor(status, Surface);
                foreach (ToolStripItem item in status.Items)
                {
                    Color own = ShouldSerializeForeColor(item) ? item.ForeColor : Color.Empty;
                    Color color = Themed(item, "ForeColor", own, Text);
                    if (color == own) continue;
                    //
                    if (color.IsEmpty) item.ResetForeColor();
                    else item.ForeColor = color;
                }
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
                    else if (item is ToolStripProgressBar progress) Apply(progress.ProgressBar);
                }
                ApplyToolTip(GetToolTip(strip));
                if (strip.OverflowButton != null) ApplyToolTip(GetToolTip(strip.OverflowButton.DropDown));
                strip.Invalidate();
                return;
            }
            if (!Enabled)
            {
                SetBackColor(control, Color.Empty);
                SetForeColor(control, Color.Empty);
                if (control is TabPage page && _visualStylePages.Remove(page)) page.UseVisualStyleBackColor = true;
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
                list.MouseOverColor = Themed(list, "MouseOverColor", list.MouseOverColor, Hover);
                list.UpdateDisabledAppearance();
                if (_switching) list.RefreshSelectionColors();
            }
            if (control is CodersLabTreeView modelTree)
            {
                modelTree.MouseOverColor = Themed(modelTree, "MouseOverColor", modelTree.MouseOverColor, Hover);
                modelTree.RelatedColor = Themed(modelTree, "RelatedColor", modelTree.RelatedColor, Color.FromArgb(82, 61, 93));
                modelTree.SelectionBackColor = Themed(modelTree, "SelectionBackColor", modelTree.SelectionBackColor, Selection);
                modelTree.HighlightForeErrorColor =
                    Themed(modelTree, "HighlightForeErrorColor", modelTree.HighlightForeErrorColor, DeleteColor);
                if (_switching) modelTree.RefreshNodeColors(modelTree.Nodes);
            }
            if (control is LinkLabel link)
            {
                link.LinkColor = Themed(link, "LinkColor", link.LinkColor, Accent);
                link.VisitedLinkColor = Themed(link, "VisitedLinkColor", link.VisitedLinkColor, Color.Plum);
                link.ActiveLinkColor = Themed(link, "ActiveLinkColor", link.ActiveLinkColor, Color.LightSkyBlue);
                // Its default is made once from the back color of the first link that asks for it
                link.DisabledLinkColor = Enabled ? Muted : Color.Empty;
            }
            if (control is TreeView tree) tree.LineColor = Themed(tree, "LineColor", tree.LineColor, Muted);
            if (control is FastColoredTextBox editor)
            {
                editor.IndentBackColor = Themed(editor, "IndentBackColor", editor.IndentBackColor, Surface);
                editor.LineNumberColor = Themed(editor, "LineNumberColor", editor.LineNumberColor, Muted);
                editor.PaddingBackColor = Themed(editor, "PaddingBackColor", editor.PaddingBackColor, Input);
                editor.CaretColor = Themed(editor, "CaretColor", editor.CaretColor, Text);
                editor.SelectionColor = Themed(editor, "SelectionColor", editor.SelectionColor, Color.FromArgb(110, Accent));
            }
            if (control is Button standard && ApplyStandardButton(standard)) return;
            if (control is Button button && button.FlatStyle == FlatStyle.Flat)
            {
                button.FlatAppearance.BorderColor = Themed(button, "BorderColor", button.FlatAppearance.BorderColor, Surface);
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
            if (control is TabPage tabPage && tabPage.UseVisualStyleBackColor) _visualStylePages.TryAdd(tabPage, null);
            if (control is TextBoxBase || control is ListControl || control is ListView || control is TreeView ||
                control is FastColoredTextBox || control is NumericUpDown || back == SystemColors.Window)
                SetBackColor(control, Input);
            else if (control is Form || control is TabPage || back == Color.White || back == SystemColors.Control ||
                     back == Color.WhiteSmoke || back == Color.Gainsboro)
                SetBackColor(control, Surface);
            // An editor makes the brush of its plain text when its own ForeColor is set, not when a parent changes
            if (control is FastColoredTextBox || control.ForeColor.IsSystemColor || control.ForeColor == Color.Black)
                SetForeColor(control, Text);
            if (control is ContainerControl || control is Panel || control is GroupBox || control is TabControl)
            {
                control.ControlAdded -= ChildAdded;
                control.ControlAdded += ChildAdded;
            }
            foreach (Control child in control.Controls) Apply(child);
        }
        private static void ApplyToolTips(Control owner)
        {
            // A tooltip is a component, so it is not among the controls of its form
            for (Type type = owner.GetType(); type != null && type != typeof(ContainerControl); type = type.BaseType)
            {
                foreach (FieldInfo field in type.GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public |
                                                           BindingFlags.DeclaredOnly))
                {
                    if (field.FieldType == typeof(ToolTip) && field.GetValue(owner) is ToolTip toolTip) ApplyToolTip(toolTip);
                }
            }
        }
        // Windows Forms gives its tooltips no dark theme. Their window can be made again, so the theme is set when they show.
        internal static void ApplyToolTip(ToolTip toolTip)
        {
            toolTip.Popup -= SetToolTipTheme;
            toolTip.Popup += SetToolTipTheme;
        }
        // A grid makes the tooltip of its cells when it is first needed and only with a handle, so it is made here
        private static void ApplyCellToolTip(object sender, EventArgs e)
        {
            object cellToolTip = typeof(DataGridView).GetField("_toolTipControl", BindingFlags.Instance | BindingFlags.NonPublic)
                                                     ?.GetValue(sender);
            if (cellToolTip == null) return;
            //
            PropertyInfo toolTipProperty = cellToolTip.GetType().GetProperty("ToolTip");
            if (toolTipProperty?.GetValue(cellToolTip) == null)
            {
                MethodInfo activate = cellToolTip.GetType().GetMethod("Activate");
                activate?.Invoke(cellToolTip, new object[] { true });
                activate?.Invoke(cellToolTip, new object[] { false });
            }
            if (toolTipProperty?.GetValue(cellToolTip) is ToolTip toolTip) ApplyToolTip(toolTip);
        }
        // The native tooltip of a tree or a list shows the names that are cut off. It is made with the handle of its control.
        private static void SetNativeToolTipTheme(object sender, EventArgs e)
        {
            Control control = (Control)sender;
            IntPtr toolTip = SendMessage(control.Handle, control is TreeView ? TVM_GETTOOLTIPS : LVM_GETTOOLTIPS,
                                         IntPtr.Zero, IntPtr.Zero);
            if (toolTip != IntPtr.Zero) SetWindowTheme(toolTip, Enabled ? "DarkMode_Explorer" : null, null);
        }
        private static void SetToolTipTheme(object sender, PopupEventArgs e)
        {
            ToolTip toolTip = (ToolTip)sender;
            StrongBox<(IntPtr Handle, bool Dark)> theme = _toolTipThemes.GetOrCreateValue(toolTip);
            IntPtr handle = GetHandle(toolTip);
            if (theme.Value.Dark == Enabled && (!Enabled || theme.Value.Handle == handle)) return;
            // A changed theme shows the tooltip once more, so the new state must be kept before
            theme.Value = (handle, Enabled);
            SetWindowTheme(handle, Enabled ? "DarkMode_Explorer" : null, null);
        }
        // Gives the dark color and keeps the color it replaces, or gives that color back when the dark mode is left.
        // A color that was changed after the theme had set it is left as it is.
        private static Color Themed(object owner, string name, Color current, Color dark)
        {
            Dictionary<string, Color[]> colors;
            if (Enabled)
            {
                colors = _replacedColors.GetOrCreateValue(owner);
                if (colors.TryGetValue(name, out Color[] kept)) kept[1] = dark;
                else colors.Add(name, new Color[] { current, dark });
                return dark;
            }
            if (!_replacedColors.TryGetValue(owner, out colors) || !colors.Remove(name, out Color[] replaced)) return current;
            //
            if (colors.Count == 0) _replacedColors.Remove(owner);
            return current == replaced[1] ? replaced[0] : current;
        }
        // A color the control takes from its parent is kept as an empty color, so it follows its parent again
        private static void SetBackColor(Control control, Color dark)
        {
            Color own = ShouldSerializeBackColor(control) ? control.BackColor : Color.Empty;
            // In dark mode Windows Forms gives this color to a read only text box that has none, when it makes its handle
            Color kept = control is TextBoxBase && own == SystemColors.ControlLight ? Color.Empty : own;
            Color color = Themed(control, "BackColor", kept, dark);
            if (!Enabled && (color == Surface || color == Input)) color = Color.Empty;
            if (color == own) return;
            //
            if (color.IsEmpty) control.ResetBackColor();
            else control.BackColor = color;
        }
        private static void SetForeColor(Control control, Color dark)
        {
            Color own = ShouldSerializeForeColor(control) ? control.ForeColor : Color.Empty;
            Color color = Themed(control, "ForeColor", own, dark);
            if (!Enabled && color == Text) color = Color.Empty;
            if (color == own) return;
            //
            if (color.IsEmpty) control.ResetForeColor();
            else control.ForeColor = color;
        }
        [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "ShouldSerializeBackColor")]
        private static extern bool ShouldSerializeBackColor(Control control);
        [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "ShouldSerializeForeColor")]
        private static extern bool ShouldSerializeForeColor(Control control);
        [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "ShouldSerializeForeColor")]
        private static extern bool ShouldSerializeForeColor(ToolStripItem item);
        [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_cachedAdapterType")]
        private static extern ref FlatStyle CachedAdapterType(ButtonBase button);
        [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "get_ShowKeyboardCues")]
        private static extern bool ShowKeyboardCues(Control control);
        [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "get_MouseIsDown")]
        private static extern bool IsMouseDown(ButtonBase button);
        [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "get_MouseIsOver")]
        private static extern bool IsMouseOver(ButtonBase button);
        [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "RecreateHandle")]
        private static extern void RecreateHandle(Control control);
        [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "get_ToolTip")]
        private static extern ToolTip GetToolTip(ToolStrip strip);
        [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "get_Handle")]
        private static extern IntPtr GetHandle(ToolTip toolTip);
        // Windows 11 takes a color for the title bar. The dark one of the system is darker than the menu below it.
        private static void ApplyTitleBar(Form form)
        {
            form.HandleCreated -= SetTitleBarColor;
            if (Enabled) form.HandleCreated += SetTitleBarColor;
            if (form.IsHandleCreated) SetTitleBarColor(form, EventArgs.Empty);
        }
        private static void SetTitleBarColor(object sender, EventArgs e)
        {
            // The color is 0x00BBGGRR, and -1 gives the color of the system back
            int color = Enabled ? ColorTranslator.ToWin32(Surface) : -1;
            DwmSetWindowAttribute(((Form)sender).Handle, 35, ref color, sizeof(int));
        }
        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr handle, int attribute, ref int value, int size);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SendMessage(IntPtr handle, int message, IntPtr wParam, IntPtr lParam);
        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        private static extern int SetWindowTheme(IntPtr handle, string theme, string classes);
        // The text box of the selected row takes the colors of the grid only when a row is selected. The previous colors
        // are the back color, the fore color and the disabled fore color the grid had.
        private static void RefreshGridChildren(PropertyGrid properties, Control parent, Color[] previous)
        {
            foreach (Control child in parent.Controls)
            {
                if (child is ScrollBar) Apply(child);
                else if (child is TextBoxBase)
                {
                    if (child.IsHandleCreated) SetWindowTheme(child.Handle, Enabled ? "DarkMode_Explorer" : null, null);
                    if (child.BackColor == previous[0]) child.BackColor = properties.ViewBackColor;
                    if (child.ForeColor == previous[1]) child.ForeColor = properties.ViewForeColor;
                    else if (child.ForeColor == previous[2]) child.ForeColor = properties.DisabledItemForeColor;
                }
                else if (child is Button button)
                {
                    ResetPainter(button);
                    // The brush of a system back color is kept until the color changes
                    Color backColor = button.BackColor;
                    button.BackColor = Color.Empty;
                    button.BackColor = backColor;
                    if (button.IsHandleCreated) SetWindowTheme(button.Handle, Enabled ? "DarkMode_Explorer" : null, null);
                }
                else RefreshGridChildren(properties, child, previous);
            }
        }
        // The drop down list of the grid and its window keep the brushes and the scroll bars of the mode they were first shown
        // in. The grid makes both when it needs them, so it makes new ones after they are discarded.
        private static void DiscardGridDropDown(PropertyGrid properties)
        {
            BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            object gridView = typeof(PropertyGrid).GetField(TabEnabledPropertyGrid.GridViewFieldName, flags)?.GetValue(properties);
            if (gridView == null) return;
            // The closed list still says that it is visible, only its window tells if it is open
            FieldInfo window = gridView.GetType().GetField("_dropDownHolder", flags);
            if (window?.GetValue(gridView) is Control open && open.Visible) return;
            //
            foreach (string name in new string[] { "_listBox", "_dropDownHolder" })
            {
                FieldInfo field = gridView.GetType().GetField(name, flags);
                if (!(field?.GetValue(gridView) is Control dropDown)) continue;
                //
                field.SetValue(gridView, null);
                dropDown.Dispose();
            }
        }
        // The grid asks only once, when it makes its drop down and dialog buttons, if they are drawn dark. The button itself
        // looks at the current mode, so the request is right in the light mode too.
        private static void RequestDarkGridButtons(Control parent)
        {
            foreach (Control child in parent.Controls)
            {
                if (child is Button) child.GetType().GetProperty("RequestDarkModeRendering")?.SetValue(child, true);
                else RequestDarkGridButtons(child);
            }
        }
        // A button keeps the painter of the mode it was first drawn in until its style changes. The mark is no real style,
        // or a button that takes the marked style right after would keep the old painter.
        private static void ResetPainter(ButtonBase button)
        {
            CachedAdapterType(button) = (FlatStyle)(-1);
        }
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
            SetBackColor(button, Input);
            // The dark button renderer uses ForeColor only after it has changed, and the parent already gave this color.
            SetForeColor(button, Muted);
            SetForeColor(button, Text);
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
            Color backColor = button.BackColor;
            if (button.Image == null && button.TextAlign == ContentAlignment.MiddleCenter)
            {
                backColor = GetCurrentBackColor(button);
                if (!button.Enabled || backColor != button.BackColor) PaintCenteredText(button, e.Graphics, backColor);
            }
            else if (button.Image != null && button.Text.Length == 0 && button.ImageAlign == ContentAlignment.MiddleCenter)
            {
                backColor = GetCurrentBackColor(button);
                PaintCenteredImage(button, e.Graphics, backColor);
            }
            using (Brush fill = new SolidBrush(backColor))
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
        private static Color GetCurrentBackColor(Button button)
        {
            if (button.Enabled && IsMouseDown(button)) return button.FlatAppearance.MouseDownBackColor;
            else if (button.Enabled && IsMouseOver(button)) return button.FlatAppearance.MouseOverBackColor;
            else return button.BackColor;
        }
        // The dark flat button of Windows Forms does not show the colors of the mouse and draws a disabled text almost black
        private static void PaintCenteredText(Button button, Graphics graphics, Color backColor)
        {
            using (Brush fill = new SolidBrush(backColor)) graphics.FillRectangle(fill, button.ClientRectangle);
            //
            TextFormatFlags flags = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak |
                                    TextFormatFlags.TextBoxControl;
            if (!button.UseMnemonic) flags |= TextFormatFlags.NoPrefix;
            else if (!ShowKeyboardCues(button)) flags |= TextFormatFlags.HidePrefix;
            Color textColor = button.Enabled ? button.ForeColor : Muted;
            TextRenderer.DrawText(graphics, button.Text, button.Font, button.ClientRectangle, textColor, flags);
        }
        // The dark flat button of Windows Forms draws its image up to two pixels to the right of and below the center
        private static void PaintCenteredImage(Button button, Graphics graphics, Color backColor)
        {
            Image image = button.Image;
            using (Brush fill = new SolidBrush(backColor)) graphics.FillRectangle(fill, button.ClientRectangle);
            //
            int x = (button.Width - image.Width) / 2;
            int y = (button.Height - image.Height) / 2;
            if (button.Enabled) graphics.DrawImage(image, x, y, image.Width, image.Height);
            else ControlPaint.DrawImageDisabled(graphics, image, x, y, backColor);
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
            // The handles of a control that was shown in the light mode, on no form since, keep the theme of that mode
            bool switching = _switching;
            if (e.Control.IsHandleCreated && !_replacedColors.TryGetValue(e.Control, out _)) _switching = true;
            try { Apply(e.Control); }
            finally { _switching = switching; }
        }
        private static void ApplyCells(DataGridView grid, string name, DataGridViewCellStyle style, Color background,
                                       Color selection, Color selectionText)
        {
            style.BackColor = Themed(grid, name + "BackColor", style.BackColor, background);
            style.ForeColor = Themed(grid, name + "ForeColor", style.ForeColor, Text);
            style.SelectionBackColor = Themed(grid, name + "SelectionBackColor", style.SelectionBackColor, selection);
            style.SelectionForeColor = Themed(grid, name + "SelectionForeColor", style.SelectionForeColor, selectionText);
        }
    }
}
