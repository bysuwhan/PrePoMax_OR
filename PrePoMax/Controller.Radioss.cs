// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

using CaeGlobals;
using CaeJob;
using CaeModel;
using FileInOut.Output;
using System.IO;
using System.Linq;

namespace PrePoMax
{
    public partial class Controller
    {
        private void ValidateRadiossSolver(AnalysisJob job)
        {
            if (job.FEMSolver != FEMSolverEnum.OpenRadioss &&
                _model.StepCollection.StepsList.Any(s => s.Active && s is DynamicStep { OpenRadioss: true }))
                throw new CaeException(UiText.Get("Select OpenRadioss in Edit Analysis for the active OpenRadioss step."));
        }

        private bool RunRadiossJob(string inputFileName, AnalysisJob job, bool useBackgroundWorker, int timeoutMilliseconds)
        {
            if (!File.Exists(job.Executable))
                throw new CaeException(UiText.Get("Select starter_win64.exe (DP) or starter_win64_sp.exe (SP) in solver settings."));
            if (_model.Properties.ModelType != ModelType.GeneralModel)
                throw new CaeException("OpenRadioss: use a general model.");
            if (!CheckModelBeforeJobRun(job.FEMSolver)) return false;
            return RunJob(inputFileName, job, useBackgroundWorker, timeoutMilliseconds);
        }

        private void ExportToRadioss(AnalysisJob job)
        {
            var step = _model.StepCollection.StepsList.OfType<DynamicStep>().FirstOrDefault(s => s.Active);
            string prefix = job.PrepareRadiossRun(step?.TimePeriod ?? 0, step?.HasStepTimeControl == true ? step.TargetStep : null,
                _settings.Solver.RadiossPlan);
            RadiossFileWriter.Write(prefix, _model, job.Radioss);
        }

        private void MigrateRadiossTimeControl()
        {
            if (_model == null) return;
            var settings = _jobs.Values.Where(j => j.FEMSolver == FEMSolverEnum.OpenRadioss)
                .Select(j => (j.Radioss.TargetStep, j.Radioss.StepFactor)).Distinct().ToArray();
            // Keep conflicting legacy job settings separate until the user edits the step controls.
            if (settings.Length != 1) return;
            var (target, factor) = settings[0];
            if (!double.IsFinite(target) || target < 0 || !(factor > 0 && factor <= 1)) return;
            foreach (var step in _model.StepCollection.StepsList.OfType<DynamicStep>())
            {
                if (!step.OpenRadioss || step.HasStepTimeControl) continue;
                step.StepFactor = target > 0 ? factor : 0.9;
                step.TargetStep = target;
            }
        }

        private void MigrateRadiossFailure()
        {
            // Different legacy jobs can prescribe different failures for the same model.
            // Keep those job-specific settings intact when a single material cannot represent them.
            var options = _jobs.Values.Where(j => j.FEMSolver == FEMSolverEnum.OpenRadioss)
                                      .Select(j => j.Radioss).ToArray();
            if (options.Length == 0 || _model == null) return;
            var first = options[0];
            if (string.IsNullOrEmpty(first.FailureMaterial) || !double.IsFinite(first.EpsCal) || first.EpsCal <= 0 ||
                options.Any(o => o.FailureMaterial != first.FailureMaterial || o.EpsCal != first.EpsCal) ||
                !_model.Materials.TryGetValue(first.FailureMaterial, out var material) ||
                material.GetProperty<Plastic>() is not Plastic plastic) return;
            if (!plastic.Rtcl)
            {
                plastic.Rtcl = true;
                plastic.EpsCal = first.EpsCal;
            }
            foreach (var option in options) option.FailureMaterial = "";
        }
    }
}
