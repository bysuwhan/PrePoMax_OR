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
using System.Windows.Forms;
using CaeMesh;
using CaeGlobals;

namespace PrePoMax.Forms
{
    class FrmTransformParts : UserControls.FrmProperties, IFormBase, IFormItemSetDataParent, IFormHighlight
    {
        // Variables                                                                                                                 
        private const string PartsPropertyName = "Parts";
        //
        protected Controller _controller;
        protected string[] _partNames;
        private Selection _partSelection;
        private string _armedPropertyName;
        private bool _pickingParts;
        private bool _preparing;


        // Properties                                                                                                                
        public string[] PartNames { get { return _partNames; } set { _partNames = value; } }


        // Constructors                                                                                                              
        public FrmTransformParts()
            : this(null)
        {
        }
        public FrmTransformParts(Controller controller)
            : base(1.7)
        {
            _controller = controller;
            _partNames = new string[0];
            //
            VisibleChanged += FrmTransformParts_VisibleChanged;
        }


        // Event handlers                                                                                                            
        private void FrmTransformParts_VisibleChanged(object sender, EventArgs e)
        {
            if (Visible) ArmSelectedRow(true);  // accounts for minimizing/maximizing the main form
        }
        protected override void OnPropertyGridSelectedGridItemChanged()
        {
            ArmSelectedRow(false);
            //
            base.OnPropertyGridSelectedGridItemChanged();
        }
        protected override void OnPropertyGridPropertyValueChanged()
        {
            Highlight();
            //
            base.OnPropertyGridPropertyValueChanged();
        }
        protected override async Task OnApplyAsync(bool onOkAddNew)
        {
            if (_partNames == null || _partNames.Length == 0) throw new CaeException("Select at least one part.");
            //
            if (_controller.CurrentView == ViewGeometryModelResults.Geometry)
            {
                try
                {
                    Enabled = false;
                    await TransformGeometryPartsAsync();
                }
                finally
                {
                    Enabled = true;
                }
            }
            else if (_controller.CurrentView == ViewGeometryModelResults.Model) TransformModelParts();
            else throw new NotSupportedException();
        }
        protected override void OnHideOrClose()
        {
            ItemSetDataEditor.SelectionForm.Hide();
            //
            base.OnHideOrClose();
        }


        // Methods                                                                                                                   
        public static string GetPartsText(string[] partNames)
        {
            if (partNames == null || partNames.Length == 0) return "Select parts";
            else if (partNames.Length == 1) return partNames[0];
            else return partNames.Length + " parts";
        }
        //
        protected virtual Task TransformGeometryPartsAsync() { return Task.FromResult(true); }
        protected virtual void TransformModelParts() { }
        protected virtual void HighlightTransform() { }
        protected virtual PointSelectionMethodEnum GetPointSelectionMethod(string propertyName)
        {
            throw new NotSupportedException();
        }
        protected virtual void SetPoint(string propertyName, Vec3D point) { }
        //
        protected void PrepareParameters(ITransformPartsParameters parameters)
        {
            _preparing = true;
            try
            {
                _controller.ClearAllSelection();
                // The picks name the parts where they were before the last transformation
                _partSelection = GetSelectionFromPartNames();
                parameters.SetPartNames(_partNames);
                //
                if (propertyGrid.SelectedObject != parameters) propertyGrid.SelectedObject = parameters;
                propertyGrid.Refresh();
                propertyGrid.BuildAutocompleteMenu(_controller.GetAllParameterNames());
            }
            finally
            {
                _preparing = false;
            }
            //
            if (Visible) ArmSelectedRow(true);
        }
        private void ArmSelectedRow(bool forceArm)
        {
            if (_controller == null || _preparing || _closing || !Visible) return;
            //
            string propertyName = null;
            if (propertyGrid.SelectedGridItem != null && propertyGrid.SelectedGridItem.PropertyDescriptor != null)
                propertyName = propertyGrid.SelectedGridItem.PropertyDescriptor.Name;
            if (!forceArm && propertyName == _armedPropertyName) return;
            //
            _armedPropertyName = propertyName;
            _pickingParts = propertyName == PartsPropertyName;
            //
            if (_pickingParts)
            {
                ItemSetDataEditor.SelectionForm.ItemSetData = new ItemSetData(GetSelectedPartIds());
                ItemSetDataEditor.SelectionForm.ShowIfHidden(Owner);
                _controller.SetSelectItemToPart();
            }
            else
            {
                ItemSetDataEditor.SelectionForm.Hide();
                //
                if (SinglePointDataEditor.IsPointRowSelected(propertyGrid)) SinglePointDataEditor.StartPicking();
                else _controller.SetSelectByToOff();
            }
            Highlight();
        }
        private int[] GetSelectedPartIds()
        {
            HashSet<int> partIds = new HashSet<int>();
            FeMesh mesh = _controller.DisplayedMesh;
            BasePart part;
            if (mesh != null && _partNames != null)
            {
                foreach (string partName in _partNames)
                {
                    if (!mesh.Parts.TryGetValue(partName, out part)) continue;
                    //
                    if (part is CompoundGeometryPart cgp)
                    {
                        foreach (string subPartName in cgp.SubPartNames) partIds.Add(mesh.Parts[subPartName].PartId);
                    }
                    else partIds.Add(part.PartId);
                }
            }
            return partIds.ToArray();
        }
        private Selection GetSelectionFromPartNames()
        {
            Selection selection = new Selection();
            selection.SelectItem = vtkSelectItem.Part;
            selection.CurrentView = (int)_controller.CurrentView;
            //
            int[] partIds = GetSelectedPartIds();
            if (partIds.Length > 0) selection.Add(new SelectionNodeIds(vtkSelectOperation.None, false, partIds));
            return selection;
        }
        private string[] GetPartNamesFromIds(int[] ids)
        {
            HashSet<int> partIds = new HashSet<int>(ids);
            FeMesh mesh = _controller.DisplayedMesh;
            List<string> partNames = new List<string>();
            //
            IEnumerable<BasePart> parts;
            if (_controller.CurrentView == ViewGeometryModelResults.Geometry)
                parts = _controller.GetGeometryPartsWithoutSubParts();
            else parts = mesh.Parts.Values;
            //
            foreach (BasePart part in parts)
            {
                if (part is CompoundGeometryPart cgp)
                {
                    if (cgp.SubPartNames.Any(name => partIds.Contains(mesh.Parts[name].PartId))) partNames.Add(part.Name);
                }
                else if (partIds.Contains(part.PartId)) partNames.Add(part.Name);
            }
            return partNames.ToArray();
        }
        private bool TryGetPickedPoint(int[] ids, PointSelectionMethodEnum selectionMethod, out Vec3D point)
        {
            FeMesh mesh = _controller.DisplayedMesh;
            point = null;
            //
            if (selectionMethod == PointSelectionMethodEnum.OnPoint && ids.Length == 1)
            {
                point = new Vec3D(mesh.Nodes[ids[0]].Coor);
            }
            else if (selectionMethod == PointSelectionMethodEnum.BetweenTwoPoints && ids.Length == 2)
            {
                Vec3D v1 = new Vec3D(mesh.Nodes[ids[0]].Coor);
                Vec3D v2 = new Vec3D(mesh.Nodes[ids[1]].Coor);
                point = (v1 + v2) * 0.5;
            }
            else if (selectionMethod == PointSelectionMethodEnum.CircleCenter && ids.Length == 3)
            {
                Vec3D v1 = new Vec3D(mesh.Nodes[ids[0]].Coor);
                Vec3D v2 = new Vec3D(mesh.Nodes[ids[1]].Coor);
                Vec3D v3 = new Vec3D(mesh.Nodes[ids[2]].Coor);
                Vec3D.GetCircle(v1, v2, v3, out double r, out point, out Vec3D axis);
            }
            return point != null;
        }
        //
        public void PickedIds(int[] ids)
        {
            if (ids == null || !SinglePointDataEditor.IsPointRowSelected(propertyGrid)) return;
            //
            string propertyName = propertyGrid.SelectedGridItem.PropertyDescriptor.Name;
            if (!TryGetPickedPoint(ids, GetPointSelectionMethod(propertyName), out Vec3D point)) return;
            //
            SetPoint(propertyName, point);
            propertyGrid.Refresh();
            _propertyItemChanged = true;
            // The row stays armed, so that another pick can correct this one
            Highlight();
        }
        public void SelectionChanged(int[] ids)
        {
            if (!_pickingParts || _preparing || _closing) return;
            //
            _partNames = GetPartNamesFromIds(ids);
            _partSelection = _controller.Selection.DeepCopy(true, false);
            //
            ((ITransformPartsParameters)propertyGrid.SelectedObject).SetPartNames(_partNames);
            propertyGrid.Refresh();
            _propertyItemChanged = true;
            //
            Highlight();
        }

        // IFormHighlight
        public void Highlight()
        {
            if (_closing || _preparing || _partNames == null) return;
            //
            _controller.ClearSelectionHistory();
            // The menu of a part can delete or rename it while the dialog is open
            FeMesh mesh = _controller.DisplayedMesh;
            if (mesh == null) return;
            if (_partNames.Any(name => !mesh.Parts.ContainsKey(name)))
            {
                _partNames = _partNames.Where(name => mesh.Parts.ContainsKey(name)).ToArray();
                _partSelection = GetSelectionFromPartNames();
                ((ITransformPartsParameters)propertyGrid.SelectedObject).SetPartNames(_partNames);
                propertyGrid.Refresh();
            }
            //
            if (_partNames.Length > 0)
            {
                if (_controller.CurrentView == ViewGeometryModelResults.Geometry)
                    _controller.HighlightGeometryParts(_partNames);
                else if (_controller.CurrentView == ViewGeometryModelResults.Model)
                    _controller.HighlightModelParts(_partNames, false, false);
            }
            HighlightTransform();
            // The next pick continues the selection of the parts
            if (_pickingParts && _partSelection != null) _controller.Selection = _partSelection.DeepCopy(true, false);
        }

        // IFormItemSetDataParent
        public bool IsSelectionGeometryBased()
        {
            return true;
        }
        public bool IsGeometrySelectionIdBased()
        {
            return _controller.Settings.Pre.GeometrySelectMode == GeometrySelectModeEnum.SelectId;
        }
    }
}
