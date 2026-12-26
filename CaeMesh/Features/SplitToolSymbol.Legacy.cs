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

namespace CaeMesh
{
    public partial class SplitToolSymbol
    {
        // Constructor                                                                                                              
        public SplitToolSymbol(SerializationInfo info, StreamingContext context)
            : this()
        {
            foreach (SerializationEntry entry in info)
            {
                switch (entry.Name)
                {
                    case "_surfaceNodeCoor":
                        _surfaceNodeCoor = (List<double[][]>)entry.Value; break;
                    case "_surfaceCells":
                        _surfaceCells = (List<int[][]>)entry.Value; break;
                    case "_borderNodeCoor":
                        _borderNodeCoor = (List<double[][]>)entry.Value; break;
                    case "_borderCells":
                        _borderCells = (List<int[][]>)entry.Value; break;
                    case "_points":
                        _points = (List<double[]>)entry.Value; break;
                    default:
                        break;
                }
            }
        }
    }
}
