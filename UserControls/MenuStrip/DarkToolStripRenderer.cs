// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace UserControls
{
    internal sealed class DarkToolStripRenderer : ToolStripProfessionalRenderer
    {
        // Overrides                                                                                                                
        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            if (e.Item.Enabled && e.TextColor.IsSystemColor) e.TextColor = DarkTheme.Text;
            base.OnRenderItemText(e);
        }
        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
        {
            if (e.Item != null && e.Item.Enabled) e.ArrowColor = DarkTheme.Text;
            base.OnRenderArrow(e);
        }
        protected override void OnRenderItemImage(ToolStripItemImageRenderEventArgs e)
        {
            // WinForms darkens disabled images almost to black. Fade the original drawing so its details stay visible.
            Image image = e.Item.Image;
            if (e.Item.Enabled || image == null || !SvgIcons.HasDrawing(image))
            {
                base.OnRenderItemImage(e);
                return;
            }
            Color ink = DarkTheme.Muted;
            ColorMatrix tint = new ColorMatrix
            {
                Matrix00 = 0.6f,
                Matrix11 = 0.6f,
                Matrix22 = 0.6f,
                Matrix40 = 0.18f * ink.R / 255f,
                Matrix41 = 0.18f * ink.G / 255f,
                Matrix42 = 0.18f * ink.B / 255f
            };
            using (ImageAttributes attributes = new ImageAttributes())
            {
                attributes.SetColorMatrix(tint);
                e.Graphics.DrawImage(image, e.ImageRectangle, 0, 0, image.Width, image.Height, GraphicsUnit.Pixel, attributes);
            }
        }
    }
}
