// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

using System.Runtime.Serialization;
using CaeGlobals;
using CaeMesh;

namespace CaeModel
{
    public partial class MaterialOrientation
    {
        // Constructor                                                                                                              
        public MaterialOrientation(SerializationInfo info, StreamingContext context)
            : base(info, context)
        {
            _symbolDensity = DefaultSymbolDensity;
            foreach (SerializationEntry entry in info)
            {
                switch (entry.Name)
                {
                    case "_regionName":
                        _regionName = (string)entry.Value; break;
                    case "_regionType":
                        _regionType = (RegionTypeEnum)entry.Value; break;
                    case "_creationIds":
                        _creationIds = (int[])entry.Value; break;
                    case "_creationData":
                        _creationData = (Selection)entry.Value; break;
                    case "_coordinateSystemName":
                        _coordinateSystemName = (string)entry.Value; break;
                    case "_referenceAxis":
                        _referenceAxis = (MaterialOrientationAxisEnum)entry.Value; break;
                    case "_rotationAngle":
                        SetRotationAngle((EquationContainer)entry.Value, false); break;
                    case "_symbolDensity":
                        _symbolDensity = (int)entry.Value; break;
                    default:
                        break;
                }
            }
        }
    }
}
