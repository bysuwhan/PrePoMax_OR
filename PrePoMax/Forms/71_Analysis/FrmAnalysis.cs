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
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using CaeJob;
using System.Reflection;
using System.IO;
using CaeGlobals;

namespace PrePoMax.Forms
{
    public partial class FrmAnalysis : UserControls.PrePoMaxChildForm, IFormBase
    {
        // Variables                                                                                                                
        private string[] _jobNames;
        private string _jobToEditName;
        private ViewAnalysisJob _viewJob;
        private Controller _controller;
        private double _labelRatio = 3;


        // Properties                                                                                                               
        public AnalysisJob Job 
        {
            get { return _viewJob.GetBase(); }
            set { _viewJob = new ViewAnalysisJob(value.DeepClone()); }
        }


        // Constructors                                                                                                             
        public FrmAnalysis(Controller controller)
        {
            InitializeComponent();
            //
            _controller = controller;
            _viewJob = null;
            //
            propertyGrid.SetLabelColumnWidth(_labelRatio);
        }


        // Event handlers                                                                                                           
        private void FrmAnalysis_VisibleChanged(object sender, EventArgs e)
        {
            // This must be here and not in PrepareForm since PrepareForm is called by GetDefaultJob
            if (Visible) _controller.SetSelectByToOff();
        }
        private void propertyGrid_PropertyValueChanged(object s, PropertyValueChangedEventArgs e)
        {
            propertyGrid.Refresh();
            _propertyItemChanged = true;
        }
        private void btnOK_Click(object sender, EventArgs e)
        {
            try
            {
                _viewJob = (ViewAnalysisJob)propertyGrid.SelectedObject;
                // Check if the name exists
                UserControls.FrmProperties.CheckName(_jobToEditName, _viewJob.Name, _jobNames, "analysis");
                //
                if (_jobToEditName == null)
                {
                    // Create
                    _controller.AddJobCommand(Job);
                }
                else
                {
                    // Replace
                    if (_propertyItemChanged) _controller.ReplaceJobCommand(_jobToEditName, Job);
                }
                Hide();
            }
            catch (Exception ex)
            {
                ExceptionTools.Show(this, ex);
            }
        }
        private void btnCancel_Click(object sender, EventArgs e)
        {
            Hide();
        }
        private void FrmAnalysis_FormClosing(object sender, FormClosingEventArgs e)
        {
            if (e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Hide();
            }
        }


        // Methods                                                                                                                  
        public bool PrepareForm(string stepName, string jobToEditName)
        {
            _propertyItemChanged = false;
            _jobNames = null;
            _jobToEditName = null;
            _viewJob = null;
            propertyGrid.SelectedObject = null;
            //
            _jobNames = _controller.GetJobNames();
            _jobToEditName = jobToEditName;
            //
            if (_jobToEditName == null)
            {
                Job = new AnalysisJob(GetJobName(), _controller.Settings.Solver.CalculixExe, GetJobName(),
                                      _controller.Settings.GetWorkDirectory());
                if (_controller.GetAllSteps().Where(s => s.Active).ToArray() is [CaeModel.DynamicStep { OpenRadioss: true }])
                    Job.FEMSolver = FEMSolverEnum.OpenRadioss;
            }
            else
            {
                Job = _controller.GetJob(_jobToEditName); // to clone
            }
            if (Job.FEMSolver == FEMSolverEnum.OpenRadioss) Job.NumCPUs = _controller.Settings.Solver.RadiossCount;
            else if (!Job.NumCPUsOverridden) Job.NumCPUs = _controller.Settings.Solver.NumCPUs;
            _viewJob.PopulateSolverSettings(new FEMSolverEnum[] { FEMSolverEnum.Calculix,
                                                                  FEMSolverEnum.Abaqus,
                                                                  FEMSolverEnum.FEMaster, FEMSolverEnum.OpenRadioss },
                                            new string[] { _controller.Settings.Solver.CalculixExe,
                                                           _controller.Settings.Solver.AbaqusExe,
                                                           _controller.Settings.Solver.FEMasterExe, _controller.Settings.Solver.RadiossExe },
                                            new string[] { _controller.Settings.GetWorkDirectory(),
                                                           _controller.Settings.GetWorkDirectory(),
                                                           _controller.Settings.GetWorkDirectory(),
                                                           _controller.Settings.GetWorkDirectory()});
            _viewJob.SetRadiossChoices(
                _controller.Model.Constraints.Values.OfType<CaeModel.RigidBody>().Where(r => r.Active).Select(r => r.Name).ToArray(),
                _controller.GetAllSteps().Any(s => s.Active && s is CaeModel.DynamicStep { HasStepTimeControl: true }));
            //
            propertyGrid.SelectedObject = _viewJob;
            //
            return true;
        }
        private string GetJobName()
        {
            int max = 0;
            int tmp;
            string[] parts;
            foreach (var jobName in _jobNames)
            {
                parts = jobName.Split('-');
                if (int.TryParse(parts.Last(), out tmp))
                {
                    if (tmp > max) max = tmp;
                }
            }
            max++;
            //
            return "Analysis-" + max.ToString();
        }

     
    }
}
