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
using CaeMesh;
using CaeGlobals;
using System.Windows.Forms;
using System.Drawing;
using System.Threading;

namespace PrePoMax.Forms
{
    class FrmTranslate : FrmTransformParts
    {
        // Variables                                                                                                                
        private TranslateParameters _translateParameters;
        private double[] _startPoint;
        private double[] _endPoint;
        private ContextMenuStrip cmsPropertyGrid;
        private System.ComponentModel.IContainer components;
        private ToolStripMenuItem tsmiResetAll;


        // Callbacks
        public Func<string[], double[], int, Task> TranslateGeometryPartsAsync;


        // Constructors
        public FrmTranslate(Controller controller) 
            : base(controller)
        {
            InitializeComponent();
            //
            _startPoint = new double[3];
            _endPoint = new double[3];
            //
            btnOK.Visible = false;
            btnOkAddNew.Width = btnOK.Width;
            btnOkAddNew.Left = btnOK.Left;
            btnOkAddNew.Text = "Apply";
            btnCancel.Text = "Close";
        }
        private void InitializeComponent()
        {
            this.components = new System.ComponentModel.Container();
            this.cmsPropertyGrid = new System.Windows.Forms.ContextMenuStrip(this.components);
            this.tsmiResetAll = new System.Windows.Forms.ToolStripMenuItem();
            this.gbProperties.SuspendLayout();
            this.cmsPropertyGrid.SuspendLayout();
            this.SuspendLayout();
            // 
            // gbProperties
            // 
            this.gbProperties.Size = new System.Drawing.Size(310, 384);
            // 
            // propertyGrid
            // 
            this.propertyGrid.ContextMenuStrip = this.cmsPropertyGrid;
            this.propertyGrid.Size = new System.Drawing.Size(298, 356);
            // 
            // btnOK
            // 
            this.btnOK.Location = new System.Drawing.Point(160, 396);
            // 
            // btnCancel
            // 
            this.btnCancel.Location = new System.Drawing.Point(241, 396);
            // 
            // btnOkAddNew
            // 
            this.btnOkAddNew.Location = new System.Drawing.Point(79, 396);
            // 
            // cmsPropertyGrid
            // 
            this.cmsPropertyGrid.Items.AddRange(new System.Windows.Forms.ToolStripItem[] {
            this.tsmiResetAll});
            this.cmsPropertyGrid.Name = "cmsPropertyGrid";
            this.cmsPropertyGrid.Size = new System.Drawing.Size(118, 26);
            // 
            // tsmiResetAll
            // 
            this.tsmiResetAll.Name = "tsmiResetAll";
            this.tsmiResetAll.Size = new System.Drawing.Size(117, 22);
            this.tsmiResetAll.Text = "Reset all";
            this.tsmiResetAll.Click += new System.EventHandler(this.tsmiResetAll_Click);
            // 
            // FrmTranslate
            // 
            this.ClientSize = new System.Drawing.Size(334, 431);
            this.Name = "FrmTranslate";
            this.Text = "Translate Parameters";
            this.VisibleChanged += new System.EventHandler(this.FrmTranslate_VisibleChanged);
            this.Controls.SetChildIndex(this.gbProperties, 0);
            this.Controls.SetChildIndex(this.btnCancel, 0);
            this.Controls.SetChildIndex(this.btnOK, 0);
            this.Controls.SetChildIndex(this.btnOkAddNew, 0);
            this.gbProperties.ResumeLayout(false);
            this.cmsPropertyGrid.ResumeLayout(false);
            this.ResumeLayout(false);

        }


        // Event handlers                                                                                                            
        private void FrmTranslate_VisibleChanged(object sender, EventArgs e)
        {
            if (!Visible) _translateParameters = null;
        }
        protected override bool OnPrepareForm(string stepName, string itemToEditName)
        {
            if (_translateParameters == null)
                _translateParameters = new TranslateParameters(_controller.Model.Properties.ModelSpace);
            _translateParameters.ClearTranslate();    // called on OkAddNew
            PrepareParameters(_translateParameters);
            //
            return true;
        }
        private void tsmiResetAll_Click(object sender, EventArgs e)
        {
            _translateParameters = new TranslateParameters(_controller.Model.Properties.ModelSpace);
            PrepareParameters(_translateParameters);
        }


        // Methods                                                                                                                   
        protected override async Task TransformGeometryPartsAsync()
        {
            await TranslateGeometryPartsAsync(_partNames, _translateParameters.TranslateVector,
                                              _translateParameters.NumberOfCopies);
        }
        protected override void TransformModelParts()
        {
            _controller.TranslateModelPartsCommand(_partNames, _translateParameters.TranslateVector,
                                                   _translateParameters.NumberOfCopies);
        }
        protected override PointSelectionMethodEnum GetPointSelectionMethod(string propertyName)
        {
            if (propertyName == nameof(_translateParameters.StartPointItemSet)) return _translateParameters.StartPointSelectionMethod;
            else if (propertyName == nameof(_translateParameters.EndPointItemSet)) return _translateParameters.EndPointSelectionMethod;
            else throw new NotSupportedException();
        }
        protected override void SetPoint(string propertyName, Vec3D point)
        {
            if (propertyName == nameof(_translateParameters.StartPointItemSet))
            {
                _translateParameters.X1 = point.X;
                _translateParameters.Y1 = point.Y;
                _translateParameters.Z1 = point.Z;
            }
            else if (propertyName == nameof(_translateParameters.EndPointItemSet))
            {
                _translateParameters.X2 = point.X;
                _translateParameters.Y2 = point.Y;
                _translateParameters.Z2 = point.Z;
            }
        }
        protected override void HighlightTransform()
        {
            _startPoint[0] = _translateParameters.X1;
            _startPoint[1] = _translateParameters.Y1;
            _startPoint[2] = _translateParameters.Z1;
            //
            _endPoint[0] = _translateParameters.X2;
            _endPoint[1] = _translateParameters.Y2;
            _endPoint[2] = _translateParameters.Z2;
            //
            double[] translateVector = _translateParameters.TranslateVector;
            if (translateVector[0] != 0 || translateVector[1] != 0 || translateVector[2] != 0)
            {
                _controller.HighlightLineWithArrow(_startPoint, _endPoint, false, true, true);
                _controller.HighlightTranslatedEdges(_partNames, translateVector, _translateParameters.NumberOfCopies, true);
            }
        }
    }
}
