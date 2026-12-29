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
        // Variables                                                                                                                
        private System.Media.SystemSound _sound;


        // Constructor                                                                                                              
        internal FrmDarkMessage(string text, string caption, DialogResult[] results, MessageBoxIcon icon, int timeout)
        {
            InitializeComponent();
            Font = SystemFonts.MessageBoxFont;
            Text = caption;
            message.UseMnemonic = false;
            message.Text = text;
            // The task dialog this stands in for plays the sound of its standard icons and none for a question
            if (icon == MessageBoxIcon.Error) _sound = System.Media.SystemSounds.Hand;
            else if (icon == MessageBoxIcon.Warning) _sound = System.Media.SystemSounds.Exclamation;
            else if (icon == MessageBoxIcon.Information) _sound = System.Media.SystemSounds.Asterisk;
            using (Icon image = GetStockIcon(icon))
            {
                symbol.Image = image?.ToBitmap();
                symbol.Visible = image != null;
            }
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


        // Methods                                                                                                                  
        private Icon GetStockIcon(MessageBoxIcon icon)
        {
            StockIconId id;
            if (icon == MessageBoxIcon.Error) id = StockIconId.Error;
            else if (icon == MessageBoxIcon.Warning) id = StockIconId.Warning;
            else if (icon == MessageBoxIcon.Question) id = StockIconId.Help;
            else if (icon == MessageBoxIcon.Information) id = StockIconId.Info;
            else return null;
            //
            return SystemIcons.GetStockIcon(id, LogicalToDeviceUnits(32));
        }


        // Overrides                                                                                                                
        protected override void SetVisibleCore(bool value)
        {
            bool cloaked = PaintedShow.Begin(this, value);
            try
            {
                base.SetVisibleCore(value);
            }
            finally
            {
                PaintedShow.End(this, cloaked);
            }
        }
        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            if (_sound != null) _sound.Play();
        }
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
