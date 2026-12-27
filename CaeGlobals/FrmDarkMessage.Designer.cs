// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

using System.Drawing;
using System.Windows.Forms;

namespace CaeGlobals
{
    internal partial class FrmDarkMessage
    {
        private Label message;
        private Panel body;
        private PictureBox symbol;
        private FlowLayoutPanel actions;
        private Button first;
        private Button second;
        private Button third;
        private Timer timer;

        private void InitializeComponent()
        {
            message = new Label();
            body = new Panel();
            symbol = new PictureBox();
            actions = new FlowLayoutPanel();
            first = new Button();
            second = new Button();
            third = new Button();
            timer = new Timer();
            SuspendLayout();
            message.AutoSize = true;
            message.Location = new Point(0, 0);
            body.AutoScroll = true;
            body.Controls.Add(message);
            body.Dock = DockStyle.Fill;
            symbol.Dock = DockStyle.Left;
            symbol.SizeMode = PictureBoxSizeMode.Zoom;
            symbol.Width = 46;
            symbol.Padding = new Padding(0, 0, 14, 0);
            actions.Dock = DockStyle.Bottom;
            actions.Height = 45;
            actions.FlowDirection = FlowDirection.RightToLeft;
            actions.Padding = new Padding(0, 10, 0, 0);
            actions.Controls.Add(third);
            actions.Controls.Add(second);
            actions.Controls.Add(first);
            first.Size = new Size(86, 28);
            second.Size = new Size(86, 28);
            third.Size = new Size(86, 28);
            AcceptButton = first;
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoScaleDimensions = new SizeF(96, 96);
            Controls.Add(body);
            Controls.Add(symbol);
            Controls.Add(actions);
            Padding = new Padding(16, 16, 16, 10);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            ShowIcon = false;
            StartPosition = FormStartPosition.CenterParent;
            ResumeLayout(false);
        }
    }
}
