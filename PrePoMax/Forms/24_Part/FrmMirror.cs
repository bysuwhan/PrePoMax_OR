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
    class FrmMirror : FrmTransformParts
    {
        // Variables                                                                                                                
        private MirrorParameters _mirrorParameters;
        private double[] _startPoint;
        private double[] _endPoint;
        private ContextMenuStrip cmsPropertyGrid;
        private System.ComponentModel.IContainer components;
        private ToolStripMenuItem tsmiResetAll;


        // Callbacks
        public Func<string[], double[], double[], bool, Task> MirrorGeometryPartsAsync;


        // Constructors                                                                                                             
        public FrmMirror(Controller controller) 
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
            this.gbProperties.Size = new System.Drawing.Size(310, 479);
            // 
            // propertyGrid
            // 
            this.propertyGrid.ContextMenuStrip = this.cmsPropertyGrid;
            this.propertyGrid.Size = new System.Drawing.Size(298, 451);
            // 
            // btnOK
            // 
            this.btnOK.Location = new System.Drawing.Point(160, 491);
            // 
            // btnCancel
            // 
            this.btnCancel.Location = new System.Drawing.Point(241, 491);
            // 
            // btnOkAddNew
            // 
            this.btnOkAddNew.Location = new System.Drawing.Point(79, 491);
            // 
            // cmsPropertyGrid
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
            // FrmMirror
            // 
            this.ClientSize = new System.Drawing.Size(334, 526);
            this.Name = "FrmMirror";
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
            ResetParameters();
            //
            return true;
        }
        private void tsmiResetAll_Click(object sender, EventArgs e)
        {
            ResetParameters();
        }
        protected override void OnPropertyGridPropertyValueChanged()
        {
            base.OnPropertyGridPropertyValueChanged();
            //
            if (propertyGrid.SelectedGridItem?.PropertyDescriptor?.Name == nameof(_mirrorParameters.MirrorDirectionName) &&
                _mirrorParameters.IsTwoPointsChosen)
                propertyGrid.SelectProperty(nameof(_mirrorParameters.StartPointItemSet));
        }


        // Methods                                                                                                                   
        private void ResetParameters()
        {
            double[] box = _controller.GetBoundingBox();
            Vec3D diagonal = new Vec3D(box[1] - box[0], box[3] - box[2], box[5] - box[4]);
            //
            _mirrorParameters = new MirrorParameters(_controller.Model.Properties.ModelSpace);
            double length = Tools.RoundToSignificantDigits(diagonal.Len / 4, 1);
            if (length > 0) _mirrorParameters.DirectionLength = length;
            //
            PrepareParameters(_mirrorParameters);
        }
        protected override async Task TransformGeometryPartsAsync()
        {
            await MirrorGeometryPartsAsync(_partNames, _mirrorParameters.MirrorPoint, _mirrorParameters.MirrorDirection,
                                           _mirrorParameters.Copy);
        }
        protected override void TransformModelParts()
        {
            _controller.MirrorModelPartsCommand(_partNames, _mirrorParameters.MirrorPoint,
                                                _mirrorParameters.MirrorDirection, _mirrorParameters.Copy);
        }
        protected override PointSelectionMethodEnum GetPointSelectionMethod(string propertyName)
        {
            if (propertyName == nameof(_mirrorParameters.MirrorPointItemSet)) return _mirrorParameters.MirrorPointSelectionMethod;
            else if (propertyName == nameof(_mirrorParameters.StartPointItemSet)) return _mirrorParameters.StartPointSelectionMethod;
            else if (propertyName == nameof(_mirrorParameters.EndPointItemSet)) return _mirrorParameters.EndPointSelectionMethod;
            else throw new NotSupportedException();
        }
        protected override void SetPoint(string propertyName, Vec3D point)
        {
            if (propertyName == nameof(_mirrorParameters.MirrorPointItemSet))
            {
                _mirrorParameters.MirrorPointX = point.X;
                _mirrorParameters.MirrorPointY = point.Y;
                _mirrorParameters.MirrorPointZ = point.Z;
            }
            else if (propertyName == nameof(_mirrorParameters.StartPointItemSet))
            {
                _mirrorParameters.X1 = point.X;
                _mirrorParameters.Y1 = point.Y;
                _mirrorParameters.Z1 = point.Z;
            }
            else if (propertyName == nameof(_mirrorParameters.EndPointItemSet))
            {
                _mirrorParameters.X2 = point.X;
                _mirrorParameters.Y2 = point.Y;
                _mirrorParameters.Z2 = point.Z;
            }
        }
        protected override void HighlightTransform()
        {
            _startPoint[0] = _mirrorParameters.X1;
            _startPoint[1] = _mirrorParameters.Y1;
            _startPoint[2] = _mirrorParameters.Z1;
            //
            _endPoint[0] = _mirrorParameters.X2;
            _endPoint[1] = _mirrorParameters.Y2;
            _endPoint[2] = _mirrorParameters.Z2;
            //
            _controller.HighlightNodes(new double[][] { _mirrorParameters.MirrorPoint }, true);
            //
            double[] mirrorDirection = _mirrorParameters.MirrorDirection;
            if (mirrorDirection[0] != 0 || mirrorDirection[1] != 0 || mirrorDirection[2] != 0)
            {
                _controller.HighlightLineWithArrow(_startPoint, _endPoint, false, true, true);
                _controller.HighlightMirroredEdges(_partNames, _mirrorParameters.MirrorPoint,
                                                   _mirrorParameters.MirrorDirection, _mirrorParameters.MirrorOnly, true);
            }
        }
    }
}
