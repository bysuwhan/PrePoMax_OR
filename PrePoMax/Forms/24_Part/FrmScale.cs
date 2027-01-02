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
    class FrmScale : FrmTransformParts
    {
        // Variables                                                                                                                
        private ScaleParameters _scaleParameters;
        private double[] _scaleCenter;
        private ContextMenuStrip cmsPropertyGrid;
        private System.ComponentModel.IContainer components;
        private ToolStripMenuItem tsmiResetAll;
        
        
        // Callbacks                                                                                                                
        public Func<string[], double[], double[], bool, Task> ScaleGeometryPartsAsync;


        // Constructors                                                                                                             
        public FrmScale(Controller controller) 
            : base(controller)
        {
            InitializeComponent();
            //
            _scaleCenter = new double[3];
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
            // propertyGrid
            // 
            this.propertyGrid.ContextMenuStrip = this.cmsPropertyGrid;
            // 
            // cmsPropertyGrid
            // 
            this.cmsPropertyGrid.Items.AddRange(new System.Windows.Forms.ToolStripItem[] {
            this.tsmiResetAll});
            this.cmsPropertyGrid.Name = "cmsPropertyGrid";
            this.cmsPropertyGrid.Size = new System.Drawing.Size(181, 48);
            // 
            // tsmiResetAll
            // 
            this.tsmiResetAll.Name = "tsmiResetAll";
            this.tsmiResetAll.Size = new System.Drawing.Size(180, 22);
            this.tsmiResetAll.Text = "Reset all";
            this.tsmiResetAll.Click += new System.EventHandler(this.tsmiResetAll_Click);
            // 
            // FrmScale
            // 
            this.ClientSize = new System.Drawing.Size(334, 411);
            this.Name = "FrmScale";
            this.Text = "Scale Parameters";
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
            _scaleParameters = new ScaleParameters(_controller.Model.Properties.ModelSpace);
            PrepareParameters(_scaleParameters);
            //
            return true;
        }
        private void tsmiResetAll_Click(object sender, EventArgs e)
        {
            _scaleParameters = new ScaleParameters(_controller.Model.Properties.ModelSpace);
            PrepareParameters(_scaleParameters);
        }


        // Methods                                                                                                                   
        protected override async Task TransformGeometryPartsAsync()
        {
            await ScaleGeometryPartsAsync(_partNames, _scaleParameters.ScaleCenter, _scaleParameters.ScaleFactors,
                                          _scaleParameters.Copy);
        }
        protected override void TransformModelParts()
        {
            _controller.ScaleModelPartsCommand(_partNames, _scaleParameters.ScaleCenter, _scaleParameters.ScaleFactors,
                                               _scaleParameters.Copy);
        }
        protected override PointSelectionMethodEnum GetPointSelectionMethod(string propertyName)
        {
            if (propertyName == nameof(_scaleParameters.ScaleCenterItemSet)) return _scaleParameters.ScaleCenterSelectionMethod;
            else throw new NotSupportedException();
        }
        protected override void SetPoint(string propertyName, Vec3D point)
        {
            if (propertyName == nameof(_scaleParameters.ScaleCenterItemSet))
            {
                _scaleParameters.CenterX = point.X;
                _scaleParameters.CenterY = point.Y;
                _scaleParameters.CenterZ = point.Z;
            }
        }
        protected override void HighlightTransform()
        {
            _scaleCenter[0] = _scaleParameters.CenterX;
            _scaleCenter[1] = _scaleParameters.CenterY;
            _scaleCenter[2] = _scaleParameters.CenterZ;
            //
            if (_scaleParameters.FactorX != 0 && _scaleParameters.FactorY != 0 && _scaleParameters.FactorZ != 0)
            {
                _controller.HighlightNodes(new double[][] { _scaleCenter }, true);
                _controller.HighlightScaledEdges(_partNames, _scaleCenter, _scaleParameters.ScaleFactors, true);
            }
        }
    }
}
