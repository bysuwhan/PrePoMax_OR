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

namespace CaeGlobals
{
    [PmxType(1027)]
    public partial class SelectionNodeIds : SelectionNode
    {
        // Variables                                                                                                                
        [PmxKey(0)] private bool _selectAll;
        [PmxKey(1)] private int[] _itemIds;
        [PmxKey(2)] private bool _isGeometryBased;
        [PmxKey(3)] private GeometrySelectModeEnum _geometrySelectMode;
        // Corresponding entities on the reloaded geometry, independent of mesh numbering.
        [PmxKey(100)] public int[] ReloadGeometryIds;


        // Properties                                                                                                               
        public bool SelectAll { get { return _selectAll; } set { _selectAll = value; } }
        public int[] ItemIds { get { return _itemIds; } set { _itemIds = value; } }
        public bool IsGeometryBased { get { return _isGeometryBased; } set { _isGeometryBased = value; } }
        public GeometrySelectModeEnum GeometrySelectMode { get { return _geometrySelectMode; } }


        // Constructors                                                                                                             
        public SelectionNodeIds(vtkSelectOperation selectOperation, bool selectAll)
            : this(selectOperation, selectAll, null)
        {
        }
        public SelectionNodeIds(vtkSelectOperation selectOperation, bool selectAll, int[] itemIds)
           : this(selectOperation, selectAll, itemIds, false)
        {
        }
        public SelectionNodeIds(vtkSelectOperation selectOperation, bool selectAll, int[] itemIds, bool geometryBased)
           : this(selectOperation, selectAll, itemIds, geometryBased, GeometrySelectModeEnum.SelectLocation)
        {
        }
        public SelectionNodeIds(vtkSelectOperation selectOperation, bool selectAll, int[] itemIds, bool geometryBased,
                                GeometrySelectModeEnum geometrySelectMode)
            : base(selectOperation, null)
        {
            _selectAll = selectAll;
            if (itemIds != null) _itemIds = itemIds.ToArray(); // copy
            else _itemIds = null;
            _isGeometryBased = geometryBased;
            _geometrySelectMode = geometrySelectMode;
        }


        // Methods                                                                                                                  
        public void SetPartId(int partId)
        {
            _partIds = new int[] { partId };
        }
        public void SetPartIds(int[] partIds)
        {
            _partIds = partIds;
        }
        public bool Equals(SelectionNodeIds selectionNode)
        {
            if (selectionNode != null && selectionNode.SelectAll == _selectAll)
            {
                if (_itemIds == null && selectionNode.ItemIds == null)
                    return true;

                if (_itemIds != null && selectionNode.ItemIds != null && _itemIds.Length == selectionNode.ItemIds.Length)
                {
                    bool equal = true;
                    for (int i = 0; i < _itemIds.Length; i++)
                    {
                        if (_itemIds[i] != selectionNode.ItemIds[i])
                        {
                            equal = false;
                            break;
                        }
                    }
                    if (equal) return true;
                }
            }
            return false;
        }
    }
}
