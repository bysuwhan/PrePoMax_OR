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

namespace PrePoMax.Forms
{
    class FrmRotate : FrmTransformParts
    {
        // Variables                                                                                                                
        private RotateParameters _rotateParameters;
        private double[] _startPoint;
        private double[] _endPoint;
        private ContextMenuStrip cmsPropertyGrid;
        private System.ComponentModel.IContainer components;
        private ToolStripMenuItem tsmiResetAll;


        // Callbacks
        public Func<string[], double[], double[], double, int, Task> RotateGeometryPartsAsync;


        // Constructors                                                                                                             
        public FrmRotate(Controller controller) 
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
            this.gbProperties.Size = new System.Drawing.Size(310, 399);
            // 
            // propertyGrid
            // 
            this.propertyGrid.ContextMenuStrip = this.cmsPropertyGrid;
            this.propertyGrid.Size = new System.Drawing.Size(298, 371);
            // 
            // btnOK
            // 
            this.btnOK.Location = new System.Drawing.Point(160, 411);
            // 
            // btnCancel
            // 
            this.btnCancel.Location = new System.Drawing.Point(241, 411);
            // 
            // btnOkAddNew
            // 
            this.btnOkAddNew.Location = new System.Drawing.Point(79, 411);
            // 
            // cmsProperyGrid
            // 
            this.cmsPropertyGrid.Items.AddRange(new System.Windows.Forms.ToolStripItem[] {
            this.tsmiResetAll});
            this.cmsPropertyGrid.Name = "cmsProperyGrid";
            this.cmsPropertyGrid.Size = new System.Drawing.Size(118, 26);
            // 
            // tsmiResetAll
            // 
            this.tsmiResetAll.Name = "tsmiResetAll";
            this.tsmiResetAll.Size = new System.Drawing.Size(117, 22);
            this.tsmiResetAll.Text = "Reset all";
            this.tsmiResetAll.Click += new System.EventHandler(this.tsmiResetAll_Click);
            // 
            // FrmRotate
            // 
            this.ClientSize = new System.Drawing.Size(334, 446);
            this.Name = "FrmRotate";
            this.Text = "Rotate Parameters";
            this.Controls.SetChildIndex(this.gbProperties, 0);
            this.Controls.SetChildIndex(this.btnCancel, 0);
            this.Controls.SetChildIndex(this.btnOK, 0);
            this.Controls.SetChildIndex(this.btnOkAddNew, 0);
            this.gbProperties.ResumeLayout(false);
            this.cmsPropertyGrid.ResumeLayout(false);
            this.ResumeLayout(false);

        }


        // Event handlers                                                                                                            
        protected override bool OnPrepareForm(string stepName, string itemToEditName)
        {
            _rotateParameters = new RotateParameters(_controller.Model.Properties.ModelSpace);
            PrepareParameters(_rotateParameters);
            //
            return true;
        }
        private void tsmiResetAll_Click(object sender, EventArgs e)
        {
            _rotateParameters = new RotateParameters(_controller.Model.Properties.ModelSpace);
            PrepareParameters(_rotateParameters);
        }


        // Methods                                                                                                                   
        protected override async Task TransformGeometryPartsAsync()
        {
            await RotateGeometryPartsAsync(_partNames, _rotateParameters.RotateCenter, _rotateParameters.RotateAxis,
                                           _rotateParameters.AngleDeg * Math.PI / 180,
                                           _rotateParameters.NumberOfCopies);
        }
        protected override void TransformModelParts()
        {
            _controller.RotateModelPartsCommand(_partNames, _rotateParameters.RotateCenter, _rotateParameters.RotateAxis,
                                                _rotateParameters.AngleDeg * Math.PI / 180,
                                                _rotateParameters.NumberOfCopies);
        }
        protected override PointSelectionMethodEnum GetPointSelectionMethod(string propertyName)
        {
            if (propertyName == nameof(_rotateParameters.StartPointItemSet)) return _rotateParameters.StartPointSelectionMethod;
            else if (propertyName == nameof(_rotateParameters.EndPointItemSet)) return _rotateParameters.EndPointSelectionMethod;
            else throw new NotSupportedException();
        }
        protected override void SetPoint(string propertyName, Vec3D point)
        {
            if (propertyName == nameof(_rotateParameters.StartPointItemSet))
            {
                _rotateParameters.X1 = point.X;
                _rotateParameters.Y1 = point.Y;
                _rotateParameters.Z1 = point.Z;
            }
            else if (propertyName == nameof(_rotateParameters.EndPointItemSet))
            {
                _rotateParameters.X2 = point.X;
                _rotateParameters.Y2 = point.Y;
                _rotateParameters.Z2 = point.Z;
            }
        }
        protected override void HighlightTransform()
        {
            _startPoint[0] = _rotateParameters.X1;
            _startPoint[1] = _rotateParameters.Y1;
            _startPoint[2] = _rotateParameters.Z1;
            //
            _endPoint[0] = _rotateParameters.X2;
            _endPoint[1] = _rotateParameters.Y2;
            _endPoint[2] = _rotateParameters.Z2;
            //
            double[] rotateAxis = _rotateParameters.RotateAxis;
            if (rotateAxis[0] != 0 || rotateAxis[1] != 0 || rotateAxis[2] != 0)
            {
                _controller.HighlightLineWithArrow(_startPoint, _endPoint, false, true, true);
                _controller.HighlightRotatedEdges(_partNames, _rotateParameters.RotateCenter, _rotateParameters.RotateAxis,
                                                  _rotateParameters.AngleRad, _rotateParameters.NumberOfCopies, true);
            }
        }
    }
}
