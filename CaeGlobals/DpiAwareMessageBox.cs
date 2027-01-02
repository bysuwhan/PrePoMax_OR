// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace CaeGlobals
{
    // A message box of Windows takes the scale of the primary display and is stretched on a display of another scale,
    // which blurs it. A task dialog is drawn at the scale of the display it is shown on
    public static class DpiAwareMessageBox
    {
        // Methods                                                                                                                  
        public static Action<Form> ApplyDarkTheme { get; set; }
        public static DialogResult Show(IWin32Window owner, string text, string caption, MessageBoxButtons buttons,
                                        MessageBoxIcon icon)
        {
            return Show(owner, text, caption, buttons, icon, 0);
        }
        public static DialogResult Show(IWin32Window owner, string text, string caption, MessageBoxButtons buttons,
                                        MessageBoxIcon icon, int timeout)
        {
            if (ApplyDarkTheme != null)
            {
                using (FrmDarkMessage dialog = new FrmDarkMessage(text, caption, GetResults(buttons), icon, timeout))
                {
                    ApplyDarkTheme(dialog);
                    if (owner == null) dialog.StartPosition = FormStartPosition.CenterScreen;
                    return dialog.ShowDialog(owner);
                }
            }
            Dictionary<TaskDialogButton, DialogResult> results = new Dictionary<TaskDialogButton, DialogResult>();
            TaskDialogPage page = new TaskDialogPage();
            page.Caption = string.IsNullOrEmpty(caption) ? " " : caption;
            page.Text = text;
            page.SizeToContent = true;
            page.AllowCancel = buttons == MessageBoxButtons.OK || buttons == MessageBoxButtons.OKCancel ||
                               buttons == MessageBoxButtons.YesNoCancel || buttons == MessageBoxButtons.RetryCancel;
            foreach (DialogResult result in GetResults(buttons))
            {
                TaskDialogButton button = new TaskDialogButton(result.ToString());
                page.Buttons.Add(button);
                results.Add(button, result);
            }
            //
            Control ownerControl = owner as Control;
            using (Icon questionIcon = icon == MessageBoxIcon.Question ? GetQuestionIcon(ownerControl) : null)
            {
                if (questionIcon != null) page.Icon = new TaskDialogIcon(questionIcon);
                else if (icon == MessageBoxIcon.Error) page.Icon = TaskDialogIcon.Error;
                else if (icon == MessageBoxIcon.Warning) page.Icon = TaskDialogIcon.Warning;
                else if (icon == MessageBoxIcon.Information) page.Icon = TaskDialogIcon.Information;
                //
                TaskDialogButton pressedButton;
                if (owner != null) pressedButton = TaskDialog.ShowDialog(owner, page, TaskDialogStartupLocation.CenterOwner);
                else pressedButton = TaskDialog.ShowDialog(page);
                //
                DialogResult pressedResult;
                if (results.TryGetValue(pressedButton, out pressedResult)) return pressedResult;
                else if (buttons == MessageBoxButtons.OK) return DialogResult.OK;
                else return DialogResult.Cancel;
            }
        }
        private static DialogResult[] GetResults(MessageBoxButtons buttons)
        {
            if (buttons == MessageBoxButtons.OKCancel) return new DialogResult[] { DialogResult.OK, DialogResult.Cancel };
            else if (buttons == MessageBoxButtons.YesNo) return new DialogResult[] { DialogResult.Yes, DialogResult.No };
            else if (buttons == MessageBoxButtons.YesNoCancel)
                return new DialogResult[] { DialogResult.Yes, DialogResult.No, DialogResult.Cancel };
            else if (buttons == MessageBoxButtons.RetryCancel)
                return new DialogResult[] { DialogResult.Retry, DialogResult.Cancel };
            else if (buttons == MessageBoxButtons.AbortRetryIgnore)
                return new DialogResult[] { DialogResult.Abort, DialogResult.Retry, DialogResult.Ignore };
            else return new DialogResult[] { DialogResult.OK };
        }
        private static Icon GetQuestionIcon(Control owner)
        {
            int deviceDpi = owner != null ? owner.DeviceDpi : 96;
            return SystemIcons.GetStockIcon(StockIconId.Help, (int)Math.Round(32 * deviceDpi / 96.0));
        }
    }
}
