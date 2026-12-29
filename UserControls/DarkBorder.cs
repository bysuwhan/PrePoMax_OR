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
using System.Runtime.InteropServices;
using System.Windows.Forms;
using FastColoredTextBoxNS;

namespace UserControls
{
    // FixedSingle and Fixed3D frames are outside the client area and ignore the control's BackColor.
    internal sealed class DarkBorder : NativeWindow
    {
        // Variables                                                                                                                
        private static readonly ConditionalWeakTable<Control, DarkBorder> _frames = new ConditionalWeakTable<Control, DarkBorder>();
        private readonly Control _control;


        // Constructor                                                                                                              
        private DarkBorder(Control control)
        {
            _control = control;
            if (control is NumericUpDown) foreach (Control child in control.Controls) BufferSpinner(child);
            control.HandleCreated += (sender, e) => AssignHandle(control.Handle);
            control.HandleDestroyed += (sender, e) => ReleaseHandle();
            if (control.IsHandleCreated) AssignHandle(control.Handle);
        }


        // Static methods                                                                                                           
        internal static void Attach(Control control)
        {
            if (control is TextBoxBase || control is ListBox || control is ListView || control is TreeView ||
                control is Panel || control is FastColoredTextBox || control is UserControl ||
                control is NumericUpDown || (control is ComboBox && control.Parent is ToolStrip))
                _frames.GetValue(control, c => new DarkBorder(c));
        }
        [DllImport("user32.dll")]
        private static extern IntPtr GetWindowDC(IntPtr window);
        [DllImport("user32.dll")]
        private static extern int ReleaseDC(IntPtr window, IntPtr dc);
        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr window, out NativeRectangle rectangle);
        [DllImport("gdi32.dll")]
        private static extern IntPtr CreateRectRgn(int left, int top, int right, int bottom);
        [DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr handle);
        [DllImport("user32.dll")]
        private static extern bool InvalidateRect(IntPtr window, IntPtr rectangle, bool erase);
        [DllImport("user32.dll")]
        private static extern bool ValidateRect(IntPtr window, IntPtr rectangle);
        [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "SetStyle")]
        private static extern void SetStyle(Control control, ControlStyles styles, bool value);
        // The buttons of a spinner are painted by Windows Forms first and by the theme afterwards
        private static void BufferSpinner(Control child)
        {
            if (child is TextBoxBase) return;
            SetStyle(child, ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
        }
        [StructLayout(LayoutKind.Sequential)]
        private struct NativeRectangle
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }


        // Overrides                                                                                                                
        protected override void WndProc(ref Message m)
        {
            const int WM_PAINT = 0x0F;
            const int WM_NCPAINT = 0x85;
            if (m.Msg == WM_PAINT && m.WParam == IntPtr.Zero && DarkTheme.Enabled && _control is ComboBox)
            {
                PaintBuffered(ref m);
                return;
            }
            if (m.Msg == WM_NCPAINT && DarkTheme.Enabled && GetBorderStyle() != BorderStyle.None) PaintInsideFrame(ref m);
            else base.WndProc(ref m);
            if (!DarkTheme.Enabled || Handle == IntPtr.Zero) return;
            const int WM_PRINT = 0x317;
            const int WM_PRINTCLIENT = 0x318;
            // Spinners and toolbar combos paint their frames inside the client rectangle.
            if (_control is NumericUpDown || _control is ComboBox)
            {
                if (m.Msg == WM_PAINT || m.Msg == WM_PRINTCLIENT || m.Msg == WM_PRINT)
                {
                    using (Graphics graphics = m.WParam == IntPtr.Zero ? Graphics.FromHwnd(Handle) : Graphics.FromHdc(m.WParam))
                        PaintInputFrame(graphics);
                }
                return;
            }
            if (m.Msg != WM_NCPAINT && m.Msg != WM_PRINT) return;
            if (m.Msg == WM_PRINT && (m.LParam.ToInt64() & 2) == 0) return;
            BorderStyle border = GetBorderStyle();
            if (border == BorderStyle.None) return;
            IntPtr dc = m.Msg == WM_PRINT ? m.WParam : GetWindowDC(Handle);
            if (dc == IntPtr.Zero) return;
            try
            {
                using (Graphics graphics = Graphics.FromHdc(dc))
                using (Pen pen = new Pen(DarkTheme.Border))
                {
                    graphics.DrawRectangle(pen, 0, 0, _control.Width - 1, _control.Height - 1);
                    if (border == BorderStyle.Fixed3D)
                        graphics.DrawRectangle(pen, 1, 1, _control.Width - 3, _control.Height - 3);
                }
            }
            finally { if (m.Msg == WM_NCPAINT) ReleaseDC(Handle, dc); }
        }
        private BorderStyle GetBorderStyle()
        {
            return _control switch
            {
                TextBoxBase text => text.BorderStyle,
                ListBox list => list.BorderStyle,
                ListView view => view.BorderStyle,
                TreeView tree => tree.BorderStyle,
                Panel panel => panel.BorderStyle,
                FastColoredTextBox editor => editor.BorderStyle,
                UserControl user => user.BorderStyle,
                _ => BorderStyle.None
            };
        }
        // The native frame is light and is painted again at each step of the hover animation, which flashes white. Only the
        // scroll bars are left to the native painting.
        private void PaintInsideFrame(ref Message m)
        {
            int width = GetBorderStyle() == BorderStyle.Fixed3D ? 2 : 1;
            GetWindowRect(Handle, out NativeRectangle window);
            IntPtr region = CreateRectRgn(window.Left + width, window.Top + width, window.Right - width, window.Bottom - width);
            IntPtr updateRegion = m.WParam;
            m.WParam = region;
            try { base.WndProc(ref m); }
            finally
            {
                m.WParam = updateRegion;
                DeleteObject(region);
            }
        }
        // Windows Forms paints a light frame and arrow before the dark ones. It paints only the update region, so the whole
        // combo box is invalid until the buffer is on the screen.
        private void PaintBuffered(ref Message m)
        {
            Rectangle bounds = _control.ClientRectangle;
            if (bounds.IsEmpty)
            {
                base.WndProc(ref m);
                return;
            }
            InvalidateRect(Handle, IntPtr.Zero, false);
            using (Graphics graphics = Graphics.FromHwnd(Handle))
            using (BufferedGraphics buffer = BufferedGraphicsManager.Current.Allocate(graphics, bounds))
            {
                buffer.Graphics.Clear(DarkTheme.Input);
                m.WParam = buffer.Graphics.GetHdc();
                try { base.WndProc(ref m); }
                finally
                {
                    buffer.Graphics.ReleaseHdc();
                    m.WParam = IntPtr.Zero;
                    ValidateRect(Handle, IntPtr.Zero);
                }
                PaintInputFrame(buffer.Graphics);
                buffer.Render(graphics);
            }
        }
        private void PaintInputFrame(Graphics graphics)
        {
            if (_control is NumericUpDown number && number.BorderStyle == BorderStyle.None) return;
            int width = _control.Width;
            int height = _control.Height;
            if (_control is ComboBox combo)
            {
                int button = combo.LogicalToDeviceUnits(17);
                Rectangle bounds = new Rectangle(width - button - 2, 1, button + 1, height - 2);
                bool hover = combo.Enabled && bounds.Contains(combo.PointToClient(Control.MousePosition));
                using (Brush brush = new SolidBrush(hover ? DarkTheme.Hover : DarkTheme.Input))
                    graphics.FillRectangle(brush, bounds);
                int x = bounds.Left + bounds.Width / 2;
                int y = height / 2 - 1;
                int size = combo.LogicalToDeviceUnits(3);
                using (Pen pen = new Pen(combo.Enabled ? DarkTheme.Text : DarkTheme.Muted, combo.LogicalToDeviceUnits(1)))
                    graphics.DrawLines(pen, new Point[] { new Point(x - size, y), new Point(x, y + size), new Point(x + size, y) });
                using (Pen pen = new Pen(DarkTheme.Input)) graphics.DrawRectangle(pen, 1, 1, width - 3, height - 3);
            }
            using (Pen pen = new Pen(_control.ContainsFocus ? DarkTheme.Accent : DarkTheme.Border))
                graphics.DrawRectangle(pen, 0, 0, width - 1, height - 1);
        }
    }
}
