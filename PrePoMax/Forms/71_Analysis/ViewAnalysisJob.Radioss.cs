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
using DynamicTypeDescriptor;
using System;
using System.ComponentModel;
using System.Linq;

namespace PrePoMax.Forms
{
    public partial class ViewAnalysisJob
    {
        // OpenRadioss
        [Category("OpenRadioss"), Id(1, 3)]
        [OrderedDisplayName(0, 20, "CPU threads")]
        public int Threads
        {
            get { return _job.NumCPUs; }
            set { _job.NumCPUs = Math.Max(1, value); _job.NumCPUsOverridden = true; }
        }

        [Category("OpenRadioss"), Id(4, 3)]
        [OrderedDisplayName(3, 20, "TYPE24 Idel")]
        public int Idel
        {
            get { return _job.Radioss.Idel; }
            set { _job.Radioss.Idel = value; }
        }

        [Category("OpenRadioss"), Id(5, 3)]
        [OrderedDisplayName(4, 20, "Mass scaling time step (0 disables)")]
        [Description("A positive value enables mass scaling. Check the added mass after running.")]
        public double TargetStep
        {
            get { return _job.Radioss.TargetStep; }
            set { _job.Radioss.TargetStep = value; }
        }

        [Category("OpenRadioss"), Id(6, 3)]
        [OrderedDisplayName(5, 20, "Time step scale factor")]
        public double StepFactor
        {
            get { return _job.Radioss.StepFactor; }
            set { _job.Radioss.StepFactor = value; }
        }

        [Category("OpenRadioss"), Id(8, 3)]
        [OrderedDisplayName(7, 20, "Element deletion time")]
        public bool DeletionTime
        {
            get { return _job.Radioss.DeletionTime; }
            set { _job.Radioss.DeletionTime = value; }
        }

        [Category("OpenRadioss"), Id(9, 3)]
        [OrderedDisplayName(8, 20, "Reaction rigid body")]
        [Description("Leave blank to disable rigid body history output.")]
        public string RigidBody
        {
            get { return _job.Radioss.RigidBody; }
            set { _job.Radioss.RigidBody = value; }
        }

        [Category("OpenRadioss"), Id(10, 3)]
        [OrderedDisplayName(9, 20, "Force and moment components")]
        [Description("Select components separated by commas (FX, FY, FZ, MX, MY, MZ).")]
        public string Components
        {
            get { return _job.Radioss.Components; }
            set { _job.Radioss.Components = value; }
        }

        [Category("OpenRadioss"), Id(11, 3)]
        [OrderedDisplayName(10, 20, "Rigid body history name")]
        public string HistoryName
        {
            get { return _job.Radioss.HistoryName; }
            set { _job.Radioss.HistoryName = value; }
        }

        [NonSerialized] private bool _stepControlsTime;

        public void SetRadiossChoices(string[] bodies, bool stepControlsTime = false)
        {
            _stepControlsTime = stepControlsTime;
            _dctd.PopulateProperty(nameof(RigidBody), bodies.Prepend("").ToArray());
            UpdateVisibility();
        }

        private void UpdateVisibility()
        {
            bool radioss = FEMSolver == FEMSolverEnum.OpenRadioss;
            _dctd.GetProperty(nameof(TargetStep)).SetIsBrowsable(radioss && !_stepControlsTime);
            _dctd.GetProperty(nameof(StepFactor)).SetIsBrowsable(radioss && !_stepControlsTime);
            _dctd.GetProperty(nameof(Argument)).SetIsBrowsable(!radioss);
            _dctd.GetProperty(nameof(CompatibilityMode)).SetIsBrowsable(!radioss);
            foreach (var property in new[]
            {
                nameof(Threads), nameof(Idel),
                nameof(DeletionTime),
                nameof(RigidBody), nameof(Components), nameof(HistoryName)
            })
                _dctd.GetProperty(property).SetIsBrowsable(radioss);
        }
    }
}
