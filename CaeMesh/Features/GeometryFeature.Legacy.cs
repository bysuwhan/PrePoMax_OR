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
    public abstract partial class GeometryFeature
    {
        // Constructor                                                                                                              
        public GeometryFeature(SerializationInfo info, StreamingContext context)
        {
            foreach (SerializationEntry entry in info)
            {
                switch (entry.Name)
                {
                    case "_regionType":
                        _regionType = (RegionTypeEnum)entry.Value; break;
                    case "_splitType":
                        _splitType = (SplitTypeEnum)entry.Value; break;
                    case "_partNames":
                        _partNames = (string[])entry.Value; break;
                    case "_creationIds":
                        _creationIds = (int[])entry.Value; break;
                    case "_creationData":
                        _creationData = (Selection)entry.Value; break;
                    case "_splitterIds":
                        _splitterIds = (int[])entry.Value; break;
                    case "_splitterData":
                        _splitterData = (Selection)entry.Value; break;
                    case "_fuzzyValue":
                        _fuzzyValue = (double)entry.Value; break;
                    case "_toolSymbol":
                        _toolSymbol = (SplitToolSymbol)entry.Value; break;
                    default:
                        break;
                }
            }
        }
    }
}
