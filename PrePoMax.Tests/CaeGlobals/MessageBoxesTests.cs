// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

using System.Collections.Generic;
using System.Windows.Forms;
using CaeGlobals;
using Xunit;

namespace PrePoMax.Tests
{
    public class MessageBoxesTests
    {
        // Methods                                                                                                                  
        [Fact]
        public void AutoAnswer_WritesTheTextAndAgrees()
        {
            using (UnattendedMessageBoxes boxes = new UnattendedMessageBoxes())
            {
                MessageBoxes.ShowWarning("Text");
                Assert.Equal(new List<string> { "Warning", "Text" }, boxes.Messages);
                Assert.Equal(DialogResult.Yes, MessageBoxes.ShowQuestionYesNo("Caption", "Question?"));
                Assert.Equal(DialogResult.OK, MessageBoxes.ShowWarningQuestionOKCancel("Question?"));
            }
        }
        [Fact]
        public void Strict_RefusesADecisionButNotAReport()
        {
            using (UnattendedMessageBoxes boxes = new UnattendedMessageBoxes())
            {
                MessageBoxes.Mode = MessageBoxModeEnum.Strict;
                MessageBoxes.ShowError("Report");
                Assert.Contains("Report", boxes.Messages);
                Assert.Throws<PromptRefusedException>(() => MessageBoxes.ShowWarningQuestionYesNo("Question?"));
            }
        }
    }
}
