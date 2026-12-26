// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

using System.Runtime.Serialization;

namespace CaeMesh
{
    public partial class SplitByPlaneThreePoints
    {
        // Constructor                                                                                                              
        public SplitByPlaneThreePoints(SerializationInfo info, StreamingContext context)
            : base(info, context)
        {
            foreach (SerializationEntry entry in info)
            {
                switch (entry.Name)
                {
                    case "_points":
                        _points = (double[][])entry.Value; break;
                    case "_numberOfPoints":
                        _numberOfPoints = (int)entry.Value; break;
                    case "_offset":
                        _offset = (double)entry.Value; break;
                    default:
                        break;
                }
            }
        }
    }
}
