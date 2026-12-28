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

namespace CaeGlobals
{
    internal partial class FrmDarkMessage : Form
    {
        // Constructor                                                                                                              
        internal FrmDarkMessage(string text, string caption, DialogResult[] results, MessageBoxIcon icon, int timeout)
        {
            InitializeComponent();
            Font = SystemFonts.MessageBoxFont;
            Text = caption;
            message.UseMnemonic = false;
            message.Text = text;
            Icon image = icon == MessageBoxIcon.Error ? SystemIcons.Error :
                         icon == MessageBoxIcon.Warning ? SystemIcons.Warning :
                         icon == MessageBoxIcon.Question ? SystemIcons.Question :
                         icon == MessageBoxIcon.Information ? SystemIcons.Information : null;
            symbol.Image = image?.ToBitmap();
            symbol.Visible = image != null;
            Button[] buttons = { first, second, third };
            for (int i = 0; i < buttons.Length; i++)
            {
                buttons[i].Visible = i < results.Length;
                if (i >= results.Length) continue;
                buttons[i].Text = results[i].ToString();
                buttons[i].DialogResult = results[i];
                if (results[i] == DialogResult.Cancel || results[i] == DialogResult.OK && results.Length == 1)
                    CancelButton = buttons[i];
            }
            ControlBox = CancelButton != null;
            if (timeout > 0)
            {
                timer.Interval = timeout;
                timer.Tick += (sender, e) => first.PerformClick();
                timer.Start();
            }
        }


        // Overrides                                                                                                                
        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            Rectangle area = Screen.FromControl(this).WorkingArea;
            int iconWidth = symbol.Image == null ? 0 : symbol.Width;
            int scroll = SystemInformation.VerticalScrollBarWidth;
            int width = Math.Min(LogicalToDeviceUnits(560), area.Width * 3 / 4 - iconWidth - scroll);
            message.MaximumSize = new Size(width, 0);
            int height = Math.Min(message.PreferredHeight + 4, area.Height * 2 / 3);
            int contentWidth = Math.Max(LogicalToDeviceUnits(320), message.PreferredWidth + iconWidth + scroll);
            int contentHeight = Math.Max(LogicalToDeviceUnits(42), height);
            ClientSize = new Size(contentWidth + Padding.Horizontal, contentHeight + actions.Height + Padding.Vertical);
            if (TopLevel && StartPosition == FormStartPosition.CenterParent) CenterToParent();
        }
        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (DialogResult == DialogResult.Cancel && CancelButton == first) DialogResult = DialogResult.OK;
            base.OnFormClosing(e);
        }
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData != (Keys.Control | Keys.C)) return base.ProcessCmdKey(ref msg, keyData);
            Clipboard.SetText(Text + Environment.NewLine + message.Text);
            return true;
        }
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                timer?.Dispose();
                symbol?.Image?.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
