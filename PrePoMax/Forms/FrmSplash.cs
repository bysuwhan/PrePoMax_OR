// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

using PrePoMax.Properties;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace PrePoMax.Forms
{
    public partial class FrmSplash : Form
    {
        private Size _collapsedSize = new Size(600, 280);
        private Size _expandedSize = new Size(600, 420);
        private bool _topMostWhileApplicationIsInForeground;
        private volatile bool _closeRequested;
        //
        // The startup splash stays above the main form, which is shown beneath it on another thread, but it must not
        // stay above an application the user has switched to meanwhile
        public bool TopMostWhileApplicationIsInForeground
        {
            get { return _topMostWhileApplicationIsInForeground; }
            set { _topMostWhileApplicationIsInForeground = value; }
        }
        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            if (_closeRequested) Close();
        }
        protected override void OnActivated(EventArgs e)
        {
            base.OnActivated(e);
            if (_topMostWhileApplicationIsInForeground) TopMost = true;
        }
        protected override void OnDeactivate(EventArgs e)
        {
            base.OnDeactivate(e);
            // The foreground window is known only after the activation change is completed
            if (_topMostWhileApplicationIsInForeground && IsHandleCreated) BeginInvoke((MethodInvoker)LeaveTopMost);
        }
        private void LeaveTopMost()
        {
            if (IsDisposed || !IsHandleCreated) return;
            //
            IntPtr foregroundWindow = ForegroundWindowTools.GetForegroundWindowOfAnotherApplication();
            if (foregroundWindow == IntPtr.Zero) return;
            // Leaving the top most band places the window above all other windows, so it is moved behind the active one
            TopMost = false;
            ForegroundWindowTools.PlaceBehind(Handle, foregroundWindow);
        }
        // The splash is shown on a thread of its own, so it may be asked to close before its window exists
        public void CloseThreadSafe()
        {
            _closeRequested = true;
            try
            {
                if (IsHandleCreated) BeginInvoke((MethodInvoker)Close);
            }
            catch (InvalidOperationException)
            {
                // Already closed
            }
        }
        public FrmSplash()
        {
            InitializeComponent();
            //
            Text = Globals.DisplayTitle;
            labProgramName.Text = Globals.ProgramName;
            // Select the image
            Random rand = new Random(DateTime.Now.Millisecond);
            int splashId = rand.Next(2) + 1;
            //
            if (splashId == 1) BackgroundImage = Resources.Splash_01;
            else if (splashId == 2) BackgroundImage = Resources.Splash_02;
            //
            if (UserControls.DarkTheme.Enabled) UserControls.DarkTheme.Apply(this);
            ScaleImages();
            InitializeForkControls();
            ShowHelp = false;
        }
        private SizeF GetScaleFactor()
        {
            return new SizeF(CurrentAutoScaleDimensions.Width / 6F, CurrentAutoScaleDimensions.Height / 13F);
        }
        private void ScaleImages()
        {
            SizeF factor = GetScaleFactor();
            if (factor.Width == 1 && factor.Height == 1 && !UserControls.DarkTheme.Enabled) return;
            //
            using Bitmap darkImage = UserControls.DarkTheme.Enabled ? CreateDarkBackground((Bitmap)BackgroundImage) : null;
            Image image = darkImage ?? BackgroundImage;
            Bitmap scaledImage = new Bitmap((int)Math.Round(image.Width * factor.Width),
                                            (int)Math.Round(image.Height * factor.Height));
            using (Graphics graphics = Graphics.FromImage(scaledImage))
            {
                graphics.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                graphics.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
                using (System.Drawing.Imaging.ImageAttributes attributes = new System.Drawing.Imaging.ImageAttributes())
                {
                    attributes.SetWrapMode(System.Drawing.Drawing2D.WrapMode.TileFlipXY);
                    graphics.DrawImage(image, new Rectangle(0, 0, scaledImage.Width, scaledImage.Height), 0, 0, image.Width,
                                       image.Height, GraphicsUnit.Pixel, attributes);
                }
            }
            BackgroundImage = scaledImage;
            panel1.BackgroundImageLayout = ImageLayout.Stretch;
            // The text of a larger font is not wider by the same ratio
            if (factor.Width != 1 || factor.Height != 1) lHelp.Width += lHelp.Width / 8;
        }
        private static Bitmap CreateDarkBackground(Bitmap source)
        {
            // The two PNGs have a solid blue header and a white canvas baked into the antialiased edges.
            Rectangle bounds = new Rectangle(Point.Empty, source.Size);
            Bitmap result = source.Clone(bounds, PixelFormat.Format32bppArgb);
            BitmapData data = result.LockBits(bounds, ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
            try
            {
                int width = result.Width;
                int[] pixels = new int[width * result.Height];
                Marshal.Copy(data.Scan0, pixels, 0, pixels.Length);
                // The spring image has partially transparent blue pixels along the top of the header.
                const int rgbMask = 0x00FFFFFF;
                int header = Color.FromArgb(117, 156, 215).ToArgb() & rgbMask;
                Color canvas = UserControls.DarkTheme.Surface;
                byte[] contrast = new byte[pixels.Length];
                for (int i = 0; i < pixels.Length; i++)
                {
                    int pixel = pixels[i];
                    contrast[i] = (byte)(255 - Math.Min(pixel & 255, Math.Min((pixel >> 8) & 255, (pixel >> 16) & 255)));
                }
                for (int i = 0; i < pixels.Length; i++)
                {
                    if ((pixels[i] & rgbMask) == header) pixels[i] = UserControls.DarkTheme.Input.ToArgb();
                    else if (contrast[i] == 0) pixels[i] = canvas.ToArgb();
                    else if (i >= width && i < pixels.Length - width && i % width != 0 && i % width != width - 1)
                    {
                        // Estimate coverage from the contrast against white just inside the silhouette.
                        int maximum = contrast[i];
                        bool edge = false;
                        for (int row = i - width; row <= i + width; row += width)
                        {
                            for (int j = row - 1; j <= row + 1; j++)
                            {
                                int neighbor = contrast[j];
                                if (neighbor <= 12) edge = true;
                                maximum = Math.Max(maximum, neighbor);
                            }
                        }
                        if (!edge || maximum == contrast[i]) continue;
                        // Replace only the white contribution, preserving the original foreground detail.
                        Color color = Color.FromArgb(pixels[i]);
                        double white = 1 - (double)contrast[i] / maximum;
                        pixels[i] = Color.FromArgb(color.R - (int)Math.Round(white * (255 - canvas.R)),
                                                   color.G - (int)Math.Round(white * (255 - canvas.G)),
                                                   color.B - (int)Math.Round(white * (255 - canvas.B))).ToArgb();
                    }
                }
                Marshal.Copy(pixels, 0, data.Scan0, pixels.Length);
            }
            finally { result.UnlockBits(data); }
            return result;
        }
        public bool ShowHelp
        {
            set
            {
                llHomePage.Visible = value;
                llClose.Visible = value;
                //progressBar.Visible = !value;
                if (value) progressBar.Style = ProgressBarStyle.Continuous;
                else progressBar.Style = ProgressBarStyle.Marquee;
                //
                Size size;
                if (value) size = _expandedSize;
                else size = _collapsedSize;
                //
                SizeF factor = GetScaleFactor();
                size = new Size((int)Math.Round(size.Width * factor.Width), (int)Math.Round(size.Height * factor.Height));
                size.Height += _forkHeader.Height;
                this.MinimumSize = Size.Empty;
                this.MaximumSize = Size.Empty;
                this.Size = size;
                this.MinimumSize = size;
                this.MaximumSize = size;
            }
        }
        public void Close(int milliseconds)
        {
            System.Threading.Thread.Sleep(milliseconds);
            this.Close();
        }
        private void llClose_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            this.Close();
        }
        private void llHomePage_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            OpenProject(Globals.HomePage);
        }

        private void llKimm_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            CaeGlobals.Tools.OpenLink("https://www.kimm.re.kr/eng");
        }

        private void llSmartDo_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            CaeGlobals.Tools.OpenLink("https://www.smartdo.co/");
        }

        private void llCapgemini_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            CaeGlobals.Tools.OpenLink("https://www.capgemini.com/");
        }
    }
}

