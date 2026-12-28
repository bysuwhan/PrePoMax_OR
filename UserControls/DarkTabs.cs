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
using System.Runtime.CompilerServices;
using System.Windows.Forms;

namespace UserControls
{
    // The native tab control takes no colors and draws a bright frame in dark mode, so its tabs and its frame are drawn here.
    internal static class DarkTabs
    {
        // Variables                                                                                                                
        private static readonly ConditionalWeakTable<TabControl, StrongBox<int>> _hoveredTabs =
            new ConditionalWeakTable<TabControl, StrongBox<int>>();


        // Static methods                                                                                                           
        internal static void Apply(TabControl tabs)
        {
            bool draw = DarkTheme.Enabled && tabs.Alignment == TabAlignment.Top && !tabs.Multiline &&
                        tabs.Appearance == TabAppearance.Normal;
            //
            tabs.Paint -= Paint;
            tabs.MouseMove -= MouseMove;
            tabs.MouseLeave -= Invalidate;
            tabs.Enter -= Invalidate;
            tabs.Leave -= Invalidate;
            tabs.ChangeUICues -= Invalidate;
            tabs.HandleCreated -= SetNativeFont;
            tabs.FontChanged -= SetNativeFont;
            SetStyle(tabs, ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, draw);
            if (draw)
            {
                tabs.HandleCreated += SetNativeFont;
                tabs.FontChanged += SetNativeFont;
                SetNativeFont(tabs, EventArgs.Empty);
                tabs.Paint += Paint;
                tabs.MouseMove += MouseMove;
                tabs.MouseLeave += Invalidate;
                tabs.Enter += Invalidate;
                tabs.Leave += Invalidate;
                tabs.ChangeUICues += Invalidate;
            }
            tabs.Invalidate();
        }
        // Windows Forms gives no font to a control that paints itself, and the native control sizes its tabs with it
        private static void SetNativeFont(object sender, EventArgs e)
        {
            Control tabs = (Control)sender;
            if (tabs.IsHandleCreated) SetWindowFont(tabs);
        }
        private static void Paint(object sender, PaintEventArgs e)
        {
            TabControl tabs = (TabControl)sender;
            Graphics graphics = e.Graphics;
            graphics.Clear(tabs.Parent != null ? tabs.Parent.BackColor : DarkTheme.Surface);
            if (tabs.TabCount == 0) return;
            //
            int selected = tabs.SelectedIndex;
            int hovered = GetTabAt(tabs, tabs.PointToClient(Control.MousePosition));
            int bottom = 0;
            for (int i = 0; i < tabs.TabCount; i++) bottom = Math.Max(bottom, tabs.GetTabRect(i).Bottom);
            Rectangle pages = new Rectangle(0, bottom, tabs.Width - 1, tabs.Height - bottom - 1);
            Color pageColor = tabs.SelectedTab != null ? tabs.SelectedTab.BackColor : DarkTheme.Surface;
            bool focused = tabs.Focused && ShowFocusCues(tabs);
            TextFormatFlags flags = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                                    TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis;
            using (Pen border = new Pen(DarkTheme.Border))
            using (Pen focus = new Pen(DarkTheme.Accent))
            using (Brush page = new SolidBrush(pageColor))
            using (Brush other = new SolidBrush(DarkTheme.Input))
            {
                graphics.FillRectangle(page, pages);
                graphics.DrawRectangle(border, pages);
                for (int i = 0; i < tabs.TabCount; i++)
                {
                    if (i == selected) continue;
                    //
                    Rectangle tab = tabs.GetTabRect(i);
                    tab.Height = bottom - tab.Top;
                    graphics.FillRectangle(other, tab);
                    graphics.DrawLines(border, GetOutline(tab));
                    Color ink = tabs.Enabled && i == hovered ? DarkTheme.Text : DarkTheme.Muted;
                    TextRenderer.DrawText(graphics, tabs.TabPages[i].Text, tabs.Font, tab, ink, flags);
                }
                if (selected >= 0)
                {
                    // The selected tab is larger than the others and it has no line to its page, as the native one
                    int grow = tabs.LogicalToDeviceUnits(2);
                    Rectangle tab = tabs.GetTabRect(selected);
                    tab = Rectangle.FromLTRB(Math.Max(0, tab.Left - grow), Math.Max(0, tab.Top - grow),
                                             Math.Min(tabs.Width - 1, tab.Right + grow), bottom + 1);
                    graphics.FillRectangle(page, tab);
                    graphics.DrawLines(focused ? focus : border, GetOutline(tab));
                    tab.Height -= grow;
                    TextRenderer.DrawText(graphics, tabs.TabPages[selected].Text, tabs.Font, tab,
                                          tabs.Enabled ? DarkTheme.Text : DarkTheme.Muted, flags);
                }
            }
        }
        private static Point[] GetOutline(Rectangle tab)
        {
            return new Point[] { new Point(tab.Left, tab.Bottom - 1), new Point(tab.Left, tab.Top),
                                 new Point(tab.Right, tab.Top), new Point(tab.Right, tab.Bottom - 1) };
        }
        private static int GetTabAt(TabControl tabs, Point point)
        {
            for (int i = 0; i < tabs.TabCount; i++)
            {
                if (tabs.GetTabRect(i).Contains(point)) return i;
            }
            return -1;
        }
        private static void MouseMove(object sender, MouseEventArgs e)
        {
            TabControl tabs = (TabControl)sender;
            StrongBox<int> hovered = _hoveredTabs.GetValue(tabs, key => new StrongBox<int>(-1));
            int index = GetTabAt(tabs, e.Location);
            if (index == hovered.Value) return;
            //
            hovered.Value = index;
            tabs.Invalidate();
        }
        private static void Invalidate(object sender, EventArgs e)
        {
            TabControl tabs = (TabControl)sender;
            if (_hoveredTabs.TryGetValue(tabs, out StrongBox<int> hovered)) hovered.Value = -1;
            tabs.Invalidate();
        }
        [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "SetStyle")]
        private static extern void SetStyle(Control control, ControlStyles styles, bool value);
        [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "SetWindowFont")]
        private static extern void SetWindowFont(Control control);
        [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "get_ShowFocusCues")]
        private static extern bool ShowFocusCues(Control control);
    }
}
