// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

using System.Collections.Generic;
using System.Runtime.Serialization;

namespace CaeGlobals
{
    public partial class Selection
    {
        // Constructor                                                                                                              
        public Selection(SerializationInfo info, StreamingContext context)
        {
            _currentView = -1;                          // Compatibility for version v0.5.2
            _maxNumberOfGeometryIds = -1;               // Compatibility for version v0.8.0
            _limitSelectionToFirstPart = false;         // Compatibility for version v0.9.0
            _limitSelectionToFirstGeometryType = false; // Compatibility for version v0.9.0
            _enableShellEdgeFaceSelection = false;      // Compatibility for version v0.9.0
            //
            foreach (SerializationEntry entry in info)
            {
                switch (entry.Name)
                {
                    case "_nodes":
                        _nodes = (List<SelectionNode>)entry.Value; 
                        break;
                    case "_selectItem":
                        _selectItem = (vtkSelectItem)entry.Value; break;
                    case "_currentView":
                        _currentView = (int)entry.Value; break;
                    case "_maxNumberOfIds":
                    case "_maxNumberOfGeometryIds":
                        _maxNumberOfGeometryIds = (int)entry.Value; break;
                    case "_maxNumberOfItemIds":
                        _maxNumberOfItemIds = (int)entry.Value; break;
                    case "_limitSelectionToFirstPart":
                        _limitSelectionToFirstPart = (bool)entry.Value; break;
                    case "_limitSelectionToFirstGeometryType":
                        _limitSelectionToFirstGeometryType = (bool)entry.Value; break;
                    case "_limitSelectionToFirstMesherType":
                        _limitSelectionToFirstMesherType = (bool)entry.Value; break;
                    case "_limitSelectionToShellEdges":
                        _limitSelectionToShellEdges = (bool)entry.Value; break;
                    case "_enableShellEdgeFaceSelection":
                        _enableShellEdgeFaceSelection = (bool)entry.Value; break;
                    default:
                        break;
                }
            }
        }
    }
}
