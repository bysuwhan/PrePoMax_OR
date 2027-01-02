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
using CaeMesh;
using CaeGlobals;


namespace PrePoMax.Forms
{
    public partial class FrmSectionView : UserControls.PrePoMaxChildForm, IFormBase
    {
        // Variables                                                                                                                
        private Controller _controller;
        private SectionViewParameters _sectionViewParameters;
        private bool _pause;
        private bool _scrolling;
        private string _armedPropertyName;
        private Vec3D _projHalfSize;
        private Octree.Plane _plane;
        private Form _companionForm;


        // Properties                                                                                                               
        // The dialog this one is open beside. It keeps the selection, which is only lent to pick a point here
        public Form CompanionForm
        {
            get { return _companionForm; }
            set
            {
                if (_companionForm != null) _companionForm.EnabledChanged -= CompanionForm_EnabledChanged;
                _companionForm = value;
                if (_companionForm != null) _companionForm.EnabledChanged += CompanionForm_EnabledChanged;
                Enabled = _companionForm == null || _companionForm.Enabled;
            }
        }


        // Constructors                                                                                                             
        public FrmSectionView(Controller controller)
        {
            InitializeComponent();
            //
            _controller = controller;
            _sectionViewParameters = new SectionViewParameters();
            propertyGrid.SelectedObject = _sectionViewParameters;
            _pause = false;
            //
            propertyGrid.SetLabelColumnWidth(1.75);
            //
            groupBox1.Layout += groupBox1_Layout;
            groupBox1.PerformLayout();
        }


        // Event handlers                                                                                                           
        private void groupBox1_Layout(object sender, LayoutEventArgs e)
        {
            hsbPosition.Bounds = System.Drawing.Rectangle.Inflate(panel1.Bounds, -1, -1);
        }
        private void FrmSectionView_FormClosing(object sender, FormClosingEventArgs e)
        {
            if (e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                btnCancel_Click(null, null);
            }
        }
        private void CompanionForm_EnabledChanged(object sender, EventArgs e)
        {
            Enabled = _companionForm.Enabled;
        }
        private void FrmSectionView_VisibleChanged(object sender, EventArgs e)
        {
            try
            {
                if (this.Visible)
                {
                    _pause = true;
                    _plane = _controller.GetSectionViewPlane();
                    if (_plane == null)
                    {
                        _sectionViewParameters.Point = _controller.GetSectionViewBBCenter().Coor;
                        _sectionViewParameters.Normal = _controller.GetDefaultSectionViewNormal();
                        //
                        PointOrNormalChanged();
                    }
                    else
                    {
                        _sectionViewParameters.Point = _plane.Point.Coor.ToArray();      // keep plane data for Cancel
                        _sectionViewParameters.Normal = _plane.Normal.Coor.ToArray();    // keep plane data for Cancel
                        SetScrollBarPositionFromPoint();
                    }
                    //
                    _controller.CreateSectionView(_sectionViewParameters.Point, _sectionViewParameters.Normal,
                                                  _sectionViewParameters.LightenColors, _sectionViewParameters.SectionColor,
                                                  _sectionViewParameters.ElementWise, _sectionViewParameters.Hatch);
                    //
                    _armedPropertyName = null;
                    if (_companionForm == null) ArmSelectedRow();
                    else _controller.RefreshSelectionHighlight();
                }
                else
                {
                    if (DialogResult == DialogResult.Abort) _controller.RemoveSectionView();
                    else if (DialogResult == DialogResult.Cancel || DialogResult == DialogResult.None)
                    {
                        if (_plane == null)
                        {
                            _controller.RemoveSectionView();
                        }
                        else
                        {
                            _sectionViewParameters.Point = _plane.Point.Coor;
                            _sectionViewParameters.Normal = _plane.Normal.Coor;
                            UpdateSectionView();
                        }
                    }
                    //
                    if (_companionForm != null) ReturnSelectionToCompanionForm();
                }
            }
            catch
            { }
            finally
            {
                _pause = false;
            }
        }

        private void propertyGrid_PropertyValueChanged(object s, PropertyValueChangedEventArgs e)
        {
            string propertyName = e.ChangedItem?.PropertyDescriptor?.Name;
            // A single point picked before the direction was chosen from the list
            if (propertyName == nameof(_sectionViewParameters.NormalDirection))
            {
                if (_companionForm == null) _controller.ClearSelectionHistory();
                else if (_sectionViewParameters.NormalDirection == DirectionNames.TwoPoints) PickBesideCompanionForm();
                else _controller.ReturnSelection();
            }
            //
            PointOrNormalChanged();
        }

        private void propertyGrid_SelectedGridItemChanged(object sender, SelectedGridItemChangedEventArgs e)
        {
            if (!Visible) return;
            //
            if (_companionForm == null) ArmSelectedRow();
            else if (_controller.IsSelectionLent)
            {
                if (SinglePointDataEditor.IsPointRowSelected(propertyGrid)) PickBesideCompanionForm();
                else _controller.ReturnSelection();
            }
        }
        private void propertyGrid_RowMouseDown(object sender, EventArgs e)
        {
            if (_companionForm == null) return;
            // The row under the mouse is selected after the click
            BeginInvoke(new Action(() =>
            {
                if (Visible && _companionForm != null && !_controller.IsSelectionLent &&
                    SinglePointDataEditor.IsPointRowSelected(propertyGrid)) PickBesideCompanionForm();
            }));
        }
        private void resetToolStripMenuItem_Click(object sender, EventArgs e)
        {
            _sectionViewParameters.Clear();
            _sectionViewParameters.Point = _controller.GetSectionViewBBCenter().Coor;
            //
            PointOrNormalChanged();
        }

        private void hsbPosition_Scroll(object sender, ScrollEventArgs e)
        {
            _scrolling = e.Type == ScrollEventType.ThumbTrack;
            if (e.Type == ScrollEventType.EndScroll)
            {
                if (_companionForm != null) timerUpdate.Start();
                return;
            }
            //
            UpdateProjHalfSize();
            //
            double ratio = (double)(hsbPosition.Value - hsbPosition.Minimum) / (hsbPosition.Maximum - hsbPosition.Minimum);
            ratio = 2 * ratio - 1;
            Vec3D point = _controller.GetSectionViewBBCenter() + _projHalfSize * ratio;
            point.X = Tools.RoundToSignificantDigits(point.X, 6);
            point.Y = Tools.RoundToSignificantDigits(point.Y, 6);
            point.Z = Tools.RoundToSignificantDigits(point.Z, 6);
            _sectionViewParameters.Point = point.Coor;
            //
            timerUpdate.Start();    // use timer to speed things up
        }
        private void btnOK_Click(object sender, EventArgs e)
        {
            this.DialogResult = DialogResult.OK;
            Hide();
        }
        private void btnDisable_Click(object sender, EventArgs e)
        {
            this.DialogResult = DialogResult.Abort;
            Hide();
        }
        private void btnCancel_Click(object sender, EventArgs e)
        {
            this.DialogResult = DialogResult.Cancel;
            Hide();
        }

        private void timerUpdate_Tick(object sender, EventArgs e)
        {
            timerUpdate.Stop();
            UpdateSectionView();
        }

        // Methods                                                                                                                  

        // IFormBase
        public bool PrepareForm(string stepName, string partToEditName)
        {
            this.DialogResult = DialogResult.None;
            //
            if (_companionForm == null)
            {
                // Clear selection
                _controller.ClearSelectionHistoryAndCallSelectionChanged();
                // Disable selection
                _controller.SetSelectByToOff();
            }
            //
            _sectionViewParameters.Clear();
            //
            propertyGrid.Refresh();
            //
            propertyGrid.BuildAutocompleteMenu(_controller.GetAllParameterNames());
            //
            return true;
        }
        //
        public void PickedIds(int[] ids)
        {
            bool selectionFinished = false;
            if (ids != null && SinglePointDataEditor.IsPointRowSelected(propertyGrid))
            {
                string propertyName = propertyGrid.SelectedGridItem.PropertyDescriptor.Name;
                if (propertyName == nameof(_sectionViewParameters.PointItemSet))
                {
                    if (ids.Length == 0)
                    {
                        selectionFinished = true;
                    }
                    else if (ids.Length == 1)
                    {
                        FeNode node = _controller.DisplayedMesh.Nodes[ids[0]];
                        //
                        _sectionViewParameters.X = CaeGlobals.Tools.RoundToSignificantDigits(node.X, 6);
                        _sectionViewParameters.Y = CaeGlobals.Tools.RoundToSignificantDigits(node.Y, 6);
                        _sectionViewParameters.Z = CaeGlobals.Tools.RoundToSignificantDigits(node.Z, 6);
                        //
                        selectionFinished = true;
                    }
                }
                else if (propertyName == nameof(_sectionViewParameters.NormalDirection)) 
                {
                    if (ids.Length == 2)
                    {
                        FeNode start = _controller.DisplayedMesh.Nodes[ids[0]];
                        FeNode end = _controller.DisplayedMesh.Nodes[ids[1]];
                        //
                        _sectionViewParameters.Nx = CaeGlobals.Tools.RoundToSignificantDigits(end.X - start.X, 6);
                        _sectionViewParameters.Ny = CaeGlobals.Tools.RoundToSignificantDigits(end.Y - start.Y, 6);
                        _sectionViewParameters.Nz = CaeGlobals.Tools.RoundToSignificantDigits(end.Z - start.Z, 6);
                        //
                        selectionFinished = true;
                    }
                }
            }
            //
            if (selectionFinished)
            {
                // The row stays armed, so that another pick can correct this one
                _controller.ClearSelectionHistory();
                //
                PointOrNormalChanged();
                //
                UpdateSectionView();
                // The other dialog goes on with its selection
                if (_companionForm != null && ids.Length > 0) _controller.ReturnSelection();
            }
        }
        //
        public void CloseWithCompanionForm()
        {
            this.DialogResult = DialogResult.OK;
            Hide();
        }
        private void ReturnSelectionToCompanionForm()
        {
            if (_controller.IsSelectionLent) _controller.ReturnSelection();
            else if (_companionForm.Visible) _controller.RefreshSelectionHighlight();
        }
        private void PickBesideCompanionForm()
        {
            _controller.LendSelection();
            _controller.ClearSelectionHistory();
            SinglePointDataEditor.StartPicking();
        }
        private void ArmSelectedRow()
        {
            string propertyName = null;
            if (propertyGrid.SelectedGridItem != null && propertyGrid.SelectedGridItem.PropertyDescriptor != null)
                propertyName = propertyGrid.SelectedGridItem.PropertyDescriptor.Name;
            if (propertyName == _armedPropertyName) return;
            _armedPropertyName = propertyName;
            // Nodes picked for the previous row
            _controller.ClearSelectionHistory();
            //
            if (SinglePointDataEditor.IsPointRowSelected(propertyGrid)) SinglePointDataEditor.StartPicking();
            else _controller.SetSelectByToOff();
        }
        private void PointOrNormalChanged()
        {
            SetScrollBarPositionFromPoint();
            timerUpdate.Start();
        }
        private void UpdateProjHalfSize()
        {
            double[] box = _controller.GetBoundingBox();
            //
            Vec3D v = new Vec3D(); // half box diagonal
            v.X = (box[1] - box[0]) / 2;
            v.Y = (box[3] - box[2]) / 2;
            v.Z = (box[5] - box[4]) / 2;
            //
            Vec3D n = new Vec3D(_sectionViewParameters.Normal);
            n.Abs();
            n.Normalize();
            // Project 1/2 diagonal on the positive normal
            double l = Vec3D.DotProduct(v, n) * 1.05;
            if (l == 0) l = 1;  // 2D
            //
            _projHalfSize = new Vec3D(_sectionViewParameters.Normal);
            _projHalfSize.Normalize();
            _projHalfSize = l * _projHalfSize;
        }
        private void SetScrollBarPositionFromPoint()
        {
            try
            {
                UpdateProjHalfSize();
                //
                Vec3D c = _controller.GetSectionViewBBCenter();
                Vec3D n = new Vec3D(_sectionViewParameters.Normal);
                n.Normalize();
                //
                Vec3D p = new Vec3D(_sectionViewParameters.Point);
                Vec3D v = p - c;
                //
                double l = Vec3D.DotProduct(v, n);
                double ratio = l / _projHalfSize.Len;
                //
                if (ratio > 1) ratio = 1;
                else if (ratio < -1) ratio = -1;
                //
                ratio = (ratio + 1) / 2;        // to interval from 0 to 1;
                //
                hsbPosition.Value = (int)Math.Round((hsbPosition.Maximum - hsbPosition.Minimum) * ratio,
                                                    MidpointRounding.AwayFromZero);
            }
            catch
            { }
        }
        private void UpdateSectionView()
        {
            try
            {
                if (_pause) return;
                //
                propertyGrid.Refresh();     // must be here to update values
                //
                //System.Diagnostics.Stopwatch watch = new System.Diagnostics.Stopwatch();
                //watch.Start();
                //
                UpdateProjHalfSize();
                //
                _sectionViewParameters = (SectionViewParameters)propertyGrid.SelectedObject;
                //
                _controller.UpdateSectionView(_sectionViewParameters.Point, _sectionViewParameters.Normal,
                                              _sectionViewParameters.LightenColors, _sectionViewParameters.SectionColor,
                                              _sectionViewParameters.ElementWise, _sectionViewParameters.Hatch);
                //
                if (Visible && _companionForm != null && !_scrolling && !_controller.IsSelectionLent)
                    _controller.RefreshSelectionHighlight();
                //
                //System.Diagnostics.Debug.WriteLine("Section cut time: " + DateTime.Now.ToLongTimeString() + "   Duration: " + watch.ElapsedMilliseconds);
            }
            catch
            { }
        }
       
    }
}
