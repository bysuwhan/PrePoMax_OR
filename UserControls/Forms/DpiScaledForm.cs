// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

using System;
using System.ComponentModel;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace UserControls
{
    public class DpiScaledForm : Form
    {
        [DllImport("user32.dll")]
        private static extern bool AdjustWindowRectExForDpi(ref RECT rectangle, int style, bool menu, int exStyle, uint dpi);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
        private static extern IntPtr GetWindowLongPtr(IntPtr hWnd, int index);
        //
        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }


        // Variables                                                                                                        
        private SizeF _designedAutoScaleDimensions;
        private bool _scaled;
        private int _scaledDpi;
        private Size _createdClientSize;
        private int _createdDpi;


        // Properties                                                                                                       
        public static Icon ApplicationIcon { get; set; }
        public new SizeF AutoScaleDimensions
        {
            get { return base.AutoScaleDimensions; }
            set
            {
                _designedAutoScaleDimensions = value;
                base.AutoScaleDimensions = value;
            }
        }
        public override Font Font
        {
            get { return base.Font; }
            set
            {
                if (_scaled || base.AutoScaleMode != AutoScaleMode.Font || _designedAutoScaleDimensions.Width <= 0 ||
                    LicenseManager.UsageMode == LicenseUsageMode.Designtime) base.Font = value;
                else
                {
                    // The font is set in the mode that does not scale, so the form is scaled once with the set width
                    base.AutoScaleMode = AutoScaleMode.None;
                    base.Font = value;
                    base.AutoScaleMode = AutoScaleMode.Font;
                    SetWidthScale();
                }
            }
        }
        protected float WidthScaleFactor { get { return GetWidthFactor(CurrentAutoScaleDimensions.Width, DeviceDpi); } }


        // Constructors                                                                                                     
        public DpiScaledForm()
        {
            _scaledDpi = DeviceDpi;
            if (ApplicationIcon != null) Icon = ApplicationIcon;
        }


        // Methods                                                                                                          
        // The text is wider by the ratio of the DPI, which is more than the ratio of the font widths
        public static float GetWidthFactor(float fontWidth, int deviceDpi)
        {
            return Math.Max(fontWidth / 7F, deviceDpi / 96F);
        }
        private void SetWidthScale()
        {
            float fontWidth = CurrentAutoScaleDimensions.Width;
            float fontFactor = fontWidth / _designedAutoScaleDimensions.Width;
            float widthFactor = Math.Max(fontFactor, DeviceDpi / 96F);
            if (widthFactor > fontFactor)
                base.AutoScaleDimensions = new SizeF(fontWidth / widthFactor, _designedAutoScaleDimensions.Height);
            else base.AutoScaleDimensions = _designedAutoScaleDimensions;
        }
        // The frame of a window follows its DPI, so a window that changed its DPI lost a part of its client area
        public static Size GetClientSizeAtDpi(Form form, Size size, int deviceDpi)
        {
            if (!form.IsHandleCreated) return form.ClientSize;
            //
            RECT frame = new RECT();
            int style = (int)(long)GetWindowLongPtr(form.Handle, -16);
            int exStyle = (int)(long)GetWindowLongPtr(form.Handle, -20);
            if (!AdjustWindowRectExForDpi(ref frame, style, false, exStyle, (uint)deviceDpi))
                return form.ClientSize;
            return new Size(size.Width - (frame.Right - frame.Left), size.Height - (frame.Bottom - frame.Top));
        }
        protected override void SetVisibleCore(bool value)
        {
            bool cloaked = CaeGlobals.PaintedShow.Begin(this, value);
            try
            {
                base.SetVisibleCore(value);
            }
            finally
            {
                CaeGlobals.PaintedShow.End(this, cloaked);
            }
        }
        protected override void OnLoad(EventArgs e)
        {
            DarkTheme.Apply(this);
            base.OnLoad(e);
        }
        // The frame of a window created on a monitor of another DPI is taken off the client area, so the client area
        // is set again from the size it had before
        protected override void OnHandleCreated(EventArgs e)
        {
            _createdDpi = DeviceDpi;
            _createdClientSize = GetClientSizeAtDpi(this, Size, _createdDpi);
            SizeF dimensions = base.AutoScaleDimensions;
            bool scaled = base.AutoScaleMode == AutoScaleMode.Font;
            //
            base.OnHandleCreated(e);
            //
            if (scaled && DeviceDpi != _createdDpi) SetClientSizeOfCreation(dimensions);
        }
        private void LayoutAfterCreation()
        {
            if (IsDisposed) return;
            // Controls that size themselves to their text keep the scaled size until their next layout
            LayoutControls(this);
            FormDpiScaler.LayoutPropertyGrids(this);
        }
        internal static void LayoutControls(Control control)
        {
            foreach (Control child in control.Controls) LayoutControls(child);
            if (control.Controls.Count > 0) control.PerformLayout();
            else if (control.AutoSize && (control is ButtonBase || control is Label))
            {
                control.AutoSize = false;
                control.AutoSize = true;
            }
        }
        protected void SetClientSizeOfCreation(SizeF dimensions)
        {
            if (_createdDpi == 0 || DeviceDpi == _createdDpi || dimensions.Width <= 0 || dimensions.Height <= 0) return;
            //
            SizeF newDimensions = CurrentAutoScaleDimensions;
            float widthFactor = GetWidthFactor(newDimensions.Width, DeviceDpi) / GetWidthFactor(dimensions.Width, _createdDpi);
            float heightFactor = newDimensions.Height / dimensions.Height;
            Size oldSize = Size;
            Size oldMinimumSize = MinimumSize;
            Size oldMaximumSize = MaximumSize;
            MinimumSize = Size.Empty;
            MaximumSize = Size.Empty;
            ClientSize = new Size((int)Math.Round(_createdClientSize.Width * widthFactor),
                                  (int)Math.Round(_createdClientSize.Height * heightFactor));
            MinimumSize = FormDpiScaler.ScaleSize(oldMinimumSize, oldSize, Size);
            MaximumSize = FormDpiScaler.ScaleSize(oldMaximumSize, oldSize, Size);
            _createdDpi = 0;
            BeginInvoke(new Action(LayoutAfterCreation));
        }
        // Called on a change of the DPI when the form has the layout of the old DPI again, before it is scaled
        internal void RaiseDpiScaling()
        {
            OnDpiScaling();
        }
        protected virtual void OnDpiScaling()
        {
        }
        protected override void OnFontChanged(EventArgs e)
        {
            SetWidthScaleOfDpiChange();
            base.OnFontChanged(e);
        }
        // A form whose window is created on a monitor of another DPI is scaled by its font as it is created
        private void SetWidthScaleOfDpiChange()
        {
            int oldDpi = _scaledDpi;
            _scaledDpi = DeviceDpi;
            SizeF oldDimensions = base.AutoScaleDimensions;
            if (oldDpi == DeviceDpi || !IsHandleCreated || base.AutoScaleMode != AutoScaleMode.Font ||
                oldDimensions.Width <= 0) return;
            //
            base.AutoScaleMode = AutoScaleMode.None;
            base.AutoScaleMode = AutoScaleMode.Font;
            float fontWidth = CurrentAutoScaleDimensions.Width;
            float factor = GetWidthFactor(fontWidth, DeviceDpi) / GetWidthFactor(oldDimensions.Width, oldDpi);
            base.AutoScaleDimensions = new SizeF(fontWidth / factor, oldDimensions.Height);
        }
        protected override void ScaleControl(SizeF factor, BoundsSpecified specified)
        {
            _scaled = true;
            base.ScaleControl(factor, specified);
        }
    }
}
