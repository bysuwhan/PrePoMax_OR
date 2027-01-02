// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace CaeGlobals
{
    // A form that is shown appears before its controls are painted, as a white rectangle in the dark mode. Cloaked by
    // the desktop composition it still paints and appears at once when painted. A form that is cloaked already is
    // uncloaked by the code that cloaked it
    public static class PaintedShow
    {
        [DllImport("user32.dll")]
        private static extern bool RedrawWindow(IntPtr hWnd, IntPtr lprcUpdate, IntPtr hrgnUpdate, uint flags);
        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hWnd, int attribute, ref int value, int size);
        [DllImport("dwmapi.dll")]
        private static extern int DwmGetWindowAttribute(IntPtr hWnd, int attribute, out int value, int size);
        private const uint RDW_INVALIDATE = 0x0001;
        private const uint RDW_ALLCHILDREN = 0x0080;
        private const uint RDW_UPDATENOW = 0x0100;
        private const int DWMWA_CLOAK = 13;
        private const int DWMWA_CLOAKED = 14;


        // Methods                                                                                                                  
        public static bool Begin(Form form, bool visible)
        {
            if (!visible || form.Visible || !form.TopLevel || form.IsDisposed) return false;
            //
            IntPtr handle = form.Handle;
            int cloak = 1;
            if (DwmGetWindowAttribute(handle, DWMWA_CLOAKED, out int cloakedBy, sizeof(int)) != 0 || cloakedBy != 0) return false;
            return DwmSetWindowAttribute(handle, DWMWA_CLOAK, ref cloak, sizeof(int)) == 0;
        }
        public static void End(Form form, bool cloaked)
        {
            if (!cloaked || form.IsDisposed || !form.IsHandleCreated) return;
            //
            if (form.Visible)
                RedrawWindow(form.Handle, IntPtr.Zero, IntPtr.Zero, RDW_INVALIDATE | RDW_ALLCHILDREN | RDW_UPDATENOW);
            int cloak = 0;
            DwmSetWindowAttribute(form.Handle, DWMWA_CLOAK, ref cloak, sizeof(int));
        }
    }
}
