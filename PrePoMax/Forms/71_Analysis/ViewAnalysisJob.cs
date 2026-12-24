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
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Management;
using System.ComponentModel;
using CaeJob;
using CaeGlobals;
using System.Drawing.Design;
using DynamicTypeDescriptor;

namespace PrePoMax.Forms
{
    

    [PmxType(10495)]
    public class ViewAnalysisJob
    {
        // Variables                                                                                                                
        [PmxKey(0)] protected AnalysisJob _job;
        [PmxKey(1)] protected Dictionary<FEMSolverEnum, string[]> _solverSettings;
        [PmxKey(2)] protected DynamicCustomTypeDescriptor _dctd;


        // Properties                                                                                                               
        [CategoryAttribute("Data")]
        [OrderedDisplayName(0, 10, "Name")]
        [DescriptionAttribute("Name of the analysis.")]
        [Id(1, 1)]
        public string Name { get { return _job.Name; } set { _job.Name = value; } }
        //
        [CategoryAttribute("Data")]
        [OrderedDisplayName(1, 10, "FEM solver")]
        [DescriptionAttribute("FEM solver to be used for analysis.")]
        [Id(2, 1)]
        [RefreshProperties(RefreshProperties.All)]
        public FEMSolverEnum FEMSolver
        {
            get { return _job.FEMSolver; }
            set
            {
                _job.FEMSolver = value;
                UpdateSolverSettings();
            }
        }
        //
        [CategoryAttribute("Data")]
        [OrderedDisplayName(2, 10, "Executable")]
        [DescriptionAttribute("FEM solver executable file.")]
        [Id(3, 1)]
        public string Executable
        {
            get { return _job.Executable; }
        }
        //
        [CategoryAttribute("Data")]
        [OrderedDisplayName(3, 10, "Executable arguments")]
        [DescriptionAttribute("Additional CMD arguments. " + 
                              "Change this value only if you want to run the solver in a different way.")]
        [Id(4, 1)]
        public string Argument
        {
            get { return _job.Argument; }
            set { _job.Argument = value; }
        }
        //
        [CategoryAttribute("Data")]
        [OrderedDisplayName(4, 10, "Work directory")]
        [DescriptionAttribute("Work directory.")]
        [Id(5, 1)]
        public string WorkDirectory { get { return _job.WorkDirectory; } }
        //
        [CategoryAttribute("Advanced settings")]
        [OrderedDisplayName(0, 10, "Compatibility mode")]
        [DescriptionAttribute("Run executable in a simplified mode for improved compatibility.")]
        [Id(1, 2)]
        public bool CompatibilityMode { get { return _job.CompatibilityMode; } set { _job.CompatibilityMode = value; } }


        // OpenRadioss
        [Category("OpenRadioss"), Id(1, 3)]
        [OrderedDisplayName(0, 20, "CPU threads")]
        public int Threads
        {
            get { return _job.NumCPUs; }
            set { _job.NumCPUs = Math.Max(1, value); _job.NumCPUsOverridden = true; }
        }

        [Category("OpenRadioss"), Id(2, 3)]
        [OrderedDisplayName(1, 20, "RTCL material")]
        [Description("Leave blank to disable RTCL. Select a plastic material to enable it.")]
        public string FailureMaterial
        {
            get { return _job.Radioss.FailureMaterial; }
            set { _job.Radioss.FailureMaterial = value; }
        }

        [Category("OpenRadioss"), Id(3, 3)]
        [OrderedDisplayName(2, 20, "EPScal")]
        public double EpsCal
        {
            get { return _job.Radioss.EpsCal; }
            set { _job.Radioss.EpsCal = value; }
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

        [Category("OpenRadioss"), Id(12, 3)]
        [OrderedDisplayName(11, 20, "History time interval")]
        public double HistoryInterval
        {
            get { return _job.Radioss.HistoryInterval; }
            set { _job.Radioss.HistoryInterval = value; }
        }

        public void SetRadiossChoices(string[] materials, string[] bodies)
        {
            _dctd.PopulateProperty(nameof(FailureMaterial), materials.Prepend("").ToArray());
            _dctd.PopulateProperty(nameof(RigidBody), bodies.Prepend("").ToArray());
            UpdateVisibility();
        }

        private void UpdateVisibility()
        {
            bool radioss = FEMSolver == FEMSolverEnum.OpenRadioss;
            _dctd.GetProperty(nameof(Argument)).SetIsBrowsable(!radioss);
            _dctd.GetProperty(nameof(CompatibilityMode)).SetIsBrowsable(!radioss);
            foreach (var property in new[]
            {
                nameof(Threads), nameof(FailureMaterial), nameof(EpsCal), nameof(Idel),
                nameof(TargetStep), nameof(StepFactor), nameof(DeletionTime),
                nameof(RigidBody), nameof(Components), nameof(HistoryName), nameof(HistoryInterval)
            })
                _dctd.GetProperty(property).SetIsBrowsable(radioss);
        }

        public ViewAnalysisJob(AnalysisJob job)
        {
            _job = job;
            _solverSettings = new Dictionary<FEMSolverEnum, string[]>();
            _dctd = ProviderInstaller.Install(this);
            //
            _dctd.RenameBooleanPropertyToOnOff(nameof(CompatibilityMode));
            _dctd.RenameBooleanPropertyToOnOff(nameof(DeletionTime));
        }


        // Methods                                                                                                                  
        public AnalysisJob GetBase()
        {
            return _job;
        }
        public void PopulateSolverSettings(FEMSolverEnum[] solvers, string[] executables, string[] workDirectories)
        {
            _solverSettings.Clear();
            //
            if (solvers.Length == workDirectories.Length && workDirectories.Length == executables.Length)
            {
                for (int i = 0; i < solvers.Length; i++)
                {
                    _solverSettings.Add(solvers[i], new string[] { executables[i], workDirectories[i] });
                }
            }
            else throw new NotSupportedException();
            //
            UpdateSolverSettings();
        }
        private void UpdateSolverSettings()
        {
            string[] settings = _solverSettings[_job.FEMSolver];
            _job.Executable = settings[0];
            _job.WorkDirectory = settings[1];
            UpdateVisibility();
        }
    }
}
