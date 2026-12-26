// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

using CaeGlobals;
using System.Runtime.Serialization;

namespace CaeMesh
{
    public partial class GeometryRepair
    {
        // Constructor                                                                                                              
        public GeometryRepair(SerializationInfo info, StreamingContext context)
            : this()
        {
            foreach (SerializationEntry entry in info)
            {
                switch (entry.Name)
                {
                    case "_creationIds":
                        _creationIds = (int[])entry.Value; break;
                    case "_creationData":
                        _creationData = (Selection)entry.Value; break;
                    case "_fixShape":
                        _fixShape = (bool)entry.Value; break;
                    case "_removeSmallEdges":
                        _removeSmallEdges = (bool)entry.Value; break;
                    case "_removeSmallFaces":
                        _removeSmallFaces = (bool)entry.Value; break;
                    case "_sewFaces":
                        _sewFaces = (bool)entry.Value; break;
                    case "_fuseFaces":
                        _fuseFaces = (bool)entry.Value; break;
                    case "_joinEdges":
                        _joinEdges = (bool)entry.Value; break;
                    case "_tolerance":
                        _tolerance = (double)entry.Value; break;
                    default:
                        break;
                }
            }
        }
    }
}
