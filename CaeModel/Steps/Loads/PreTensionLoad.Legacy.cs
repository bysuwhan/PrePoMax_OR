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

namespace CaeModel
{
    public partial class PreTensionLoad
    {
        // Constructor                                                                                                              
        public PreTensionLoad(SerializationInfo info, StreamingContext context)
            : base(info, context)
        {
            foreach (SerializationEntry entry in info)
            {
                switch (entry.Name)
                {
                    case "_surfaceName":
                        _surfaceName = (string)entry.Value; break;
                    case "_regionType":
                        _regionType = (RegionTypeEnum)entry.Value; break;
                    case "_autoComputeDirection":
                        _autoComputeDirection = (bool)entry.Value; break;
                    case "_x":
                        // Compatibility for version v1.4.0
                        if (entry.Value is double valueX)
                            X = new EquationContainer(typeof(StringLengthConverter), valueX);
                        else
                            SetX((EquationContainer)entry.Value, false);
                        break;
                    case "_y":
                        // Compatibility for version v1.4.0
                        if (entry.Value is double valueY)
                            Y = new EquationContainer(typeof(StringLengthConverter), valueY);
                        else
                            SetY((EquationContainer)entry.Value, false);
                        break;
                    case "_z":
                        // Compatibility for version v1.4.0
                        if (entry.Value is double valueZ)
                            Z = new EquationContainer(typeof(StringLengthConverter), valueZ);
                        else
                            SetZ((EquationContainer)entry.Value, false);
                        break;
                    case "_type":
                        _type = (PreTensionLoadType)entry.Value; break;
                    case "_magnitude":
                        // Compatibility for version v1.4.0
                        double valueMag = (double)entry.Value;
                        ForceMagnitude = new EquationContainer(typeof(StringForceConverter), valueMag);
                        DisplacementMagnitude = new EquationContainer(typeof(StringLengthFixedDOFConverter), valueMag);
                        break;
                    case "_forceMagnitude":
                        SetForceMagnitude((EquationContainer)entry.Value, false); break;
                    case "_dispMagnitude":
                        SetDisplacementMagnitude((EquationContainer)entry.Value, false); break;
                    default:
                        break;
                }
            }
        }
    }
}
