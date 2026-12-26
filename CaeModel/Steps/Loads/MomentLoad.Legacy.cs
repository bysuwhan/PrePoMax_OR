// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

using System;
using CaeGlobals;
using System.Runtime.Serialization;

namespace CaeModel
{
    public partial class MomentLoad
    {
        // Constructor                                                                                                              
        public MomentLoad(SerializationInfo info, StreamingContext context)
            : base(info, context)
        {
            foreach (SerializationEntry entry in info)
            {
                switch (entry.Name)
                {
                    case "_regionName":
                        _regionName = (string)entry.Value; break;
                    case "_regionType":
                        _regionType = (RegionTypeEnum)entry.Value; break;
                    case "_nodeId":
                        _nodeId = (int)entry.Value; break;
                    case "_m1":
                        // Compatibility for version v1.4.0
                        if (entry.Value is double valueM1)
                            M1 = new EquationContainer(typeof(StringMomentConverter), valueM1);
                        else
                            SetM1((EquationContainer)entry.Value, false);
                        break;
                    case "_m2":
                        // Compatibility for version v1.4.0
                        if (entry.Value is double valueM2)
                            M2 = new EquationContainer(typeof(StringMomentConverter), valueM2);
                        else
                            SetM2((EquationContainer)entry.Value, false);
                        break;
                    case "_m3":
                        // Compatibility for version v1.4.0
                        if (entry.Value is double valueM3)
                            M3 = new EquationContainer(typeof(StringMomentConverter), valueM3);
                        else
                            SetM3((EquationContainer)entry.Value, false);
                        break;
                    case "_magnitude":
                        SetMagnitude((EquationContainer)entry.Value, false); break;
                    default:
                        break;
                }
            }
            // Compatibility for version v1.4.0
            if (_magnitude == null)
            {
                double mag = Math.Sqrt(_m1.Value * _m1.Value + _m2.Value * _m2.Value + _m3.Value * _m3.Value);
                Magnitude = new EquationContainer(typeof(StringMomentConverter), mag);
            }
        }
    }
}
