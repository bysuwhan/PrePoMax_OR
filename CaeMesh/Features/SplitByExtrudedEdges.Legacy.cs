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
    public partial class SplitByExtrudedEdges
    {
        // Constructor                                                                                                              
        public SplitByExtrudedEdges(SerializationInfo info, StreamingContext context)
            : base(info, context)
        {
            foreach (SerializationEntry entry in info)
            {
                switch (entry.Name)
                {
                    case "_directionType":
                        _directionType = (SplitExtrusionDirectionTypeEnum)entry.Value; break;
                    case "_direction":
                        _direction = (double[])entry.Value; break;
                    case "_lengthType":
                        _lengthType = (SplitExtrusionLengthTypeEnum)entry.Value; break;
                    case "_length":
                        _length = (double)entry.Value; break;
                    case "_bothDirections":
                        _bothDirections = (bool)entry.Value; break;
                    case "_directionIds":
                        _directionIds = (int[])entry.Value; break;
                    case "_directionData":
                        _directionData = (Selection)entry.Value; break;
                    default:
                        break;
                }
            }
        }
    }
}
