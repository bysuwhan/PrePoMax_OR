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

namespace PrePoMax.Forms
{
    public partial class FrmSplash
    {
        private void llRepository_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Globals.ForkRepository)
            {
                UseShellExecute = true
            });
        }

        private readonly LinkLabel llRepository = new LinkLabel();

        private void InitializeForkControls()
        {
            SizeF scale = GetScaleFactor();
            var version = new Label
            {
                Name = "labBaseVersion",
                Text = Globals.BaseTitle,
                BackColor = Color.Transparent,
                Font = new Font("Segoe UI", 11.25F),
                Location = new Point((int)(46 * scale.Width), (int)(48 * scale.Height)),
                Size = new Size((int)(260 * scale.Width), (int)(24 * scale.Height)),
                TextAlign = ContentAlignment.MiddleLeft
            };
            llClose.Top = (int)((_expandedSize.Height - 30) * scale.Height);
            llRepository.Name = "llRepository";
            llRepository.Text = Globals.ForkRepository;
            llRepository.Font = version.Font;
            llRepository.AutoSize = true;
            llRepository.Location = new Point((int)(12 * scale.Width), llClose.Top);
            llRepository.TabIndex = 13;
            llRepository.LinkClicked += llRepository_LinkClicked;
            Controls.Add(version);
            Controls.Add(llRepository);
            version.BringToFront();
            llRepository.BringToFront();
        }
    }
}
