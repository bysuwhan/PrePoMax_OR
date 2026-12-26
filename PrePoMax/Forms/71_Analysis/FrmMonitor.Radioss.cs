// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

using CaeJob;
using System.Windows.Forms;

namespace PrePoMax.Forms
{
    public partial class FrmMonitor
    {
        private void UpdateRadiossProgress()
        {
            if (_job.FEMSolver != FEMSolverEnum.OpenRadioss) return;
            int percent = _job.RadiossPercent;
            labAnalysisStatus.Text = percent < 0 ? "      Starter" : $"      Engine {percent}%";
            if (percent >= 0)
            {
                pbAnalysisStatus.Style = ProgressBarStyle.Blocks;
                pbAnalysisStatus.Value = percent;
            }
        }
    }
}
