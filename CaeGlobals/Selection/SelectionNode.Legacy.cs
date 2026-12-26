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
    public abstract partial class SelectionNode
    {
        // Constructor                                                                                                              
        public SelectionNode(SerializationInfo info, StreamingContext context)
        {
            _hash = -1;                 // initialize
            _partIds = null;            // Compatibility for version v0.9.0
            //
            foreach (SerializationEntry entry in info)
            {
                switch (entry.Name)
                {
                    case "_selectOpreation":    // compatibility version 2.2.2
                    case "_selectOperation":
                        _selectOperation = (vtkSelectOperation)entry.Value;
                        break;
                    case "_partIds":
                        _partIds = (int[])entry.Value; break;
                    default:
                        break;
                }
            }
        }
    }
}
