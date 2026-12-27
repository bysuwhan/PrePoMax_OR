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
            control.HandleCreated += (sender, e) => AssignHandle(control.Handle);
            control.HandleDestroyed += (sender, e) => ReleaseHandle();
            if (control.IsHandleCreated) AssignHandle(control.Handle);
        }


        // Static methods                                                                                                           
        internal static void Attach(Control control)
        {
            if (control is TextBoxBase || control is ListBox || control is ListView || control is TreeView ||
                control is DataGridView || control is Panel || control is FastColoredTextBox || control is UserControl)
                _frames.GetValue(control, c => new DarkBorder(c));
        }
        [DllImport("user32.dll")]
        private static extern IntPtr GetWindowDC(IntPtr window);
        [DllImport("user32.dll")]
        private static extern int ReleaseDC(IntPtr window, IntPtr dc);


        // Overrides                                                                                                                
        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            const int WM_NCPAINT = 0x85;
            const int WM_PRINT = 0x317;
            if (!DarkTheme.Enabled || Handle == IntPtr.Zero || (m.Msg != WM_NCPAINT && m.Msg != WM_PRINT)) return;
            if (m.Msg == WM_PRINT && (m.LParam.ToInt64() & 2) == 0) return;
            BorderStyle border = _control switch
            {
                TextBoxBase text => text.BorderStyle,
                ListBox list => list.BorderStyle,
                ListView view => view.BorderStyle,
                TreeView tree => tree.BorderStyle,
                DataGridView grid => grid.BorderStyle,
                Panel panel => panel.BorderStyle,
                FastColoredTextBox editor => editor.BorderStyle,
                UserControl user => user.BorderStyle,
                _ => BorderStyle.None
            };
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
    }
}
