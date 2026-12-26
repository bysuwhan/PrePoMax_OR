// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

using System.Runtime.Serialization;

namespace CaeGlobals
{
    public partial class SelectionNodeMouse
    {
        // Constructor                                                                                                              
        public SelectionNodeMouse(SerializationInfo info, StreamingContext context)
            : base(info, context)
        {
            _precision = -1;            // Compatibility for version v0.5.2
            _selectionDirection = null; // Compatibility for version v0.9.0
            _partOffsets = null;        // Compatibility for version v0.9.0
            _completelyInside = false;  // Compatibility for version v0.9.0
            // Compatibility for version v3.0.0: a results pick was recorded on the deformed display
            _pickedOnUndeformedGeometry = false;
            _partIdsGiven = false;      // Compatibility for version v3.0.0
            //
            foreach (SerializationEntry entry in info)
            {
                switch (entry.Name)
                {
                    case "_pickedPoint":
                        _pickedPoint = (double[])entry.Value; break;
                    case "_selectionDirection":
                        _selectionDirection = (double[])entry.Value; break;
                    case "_planeParameters":
                        _planeParameters = (double[][])entry.Value; break;
                    case "_completelyInside":
                        _completelyInside = (bool)entry.Value; break;
                    case "_selectBy":
                        _selectBy = (vtkSelectBy)entry.Value; break;
                    case "_angle":
                        _angle = (double)entry.Value; break;
                    case "_partOffsets":
                        _partOffsets = (double[][])entry.Value; break;
                    case "_precision":
                        _precision = (double)entry.Value; break;
                    case "_pickedOnUndeformedGeometry":
                        _pickedOnUndeformedGeometry = (bool)entry.Value; break;
                    case "_partIdsGiven":
                        _partIdsGiven = (bool)entry.Value; break;
                    default:
                        break;
                }
            }
        }
    }
}
