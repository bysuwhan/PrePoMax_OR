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
    public partial class CentrifLoad
    {
        // Constructor                                                                                                              
        public CentrifLoad(SerializationInfo info, StreamingContext context)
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
                    case "_x":
                        // Compatibility for version v1.4.0
                        if (entry.Value is double valX)
                            X = new EquationContainer(typeof(StringLengthConverter), valX);
                        else
                            SetX((EquationContainer)entry.Value, false);
                        break;
                    case "_y":
                        // Compatibility for version v1.4.0
                        if (entry.Value is double valY)
                            Y = new EquationContainer(typeof(StringLengthConverter), valY);
                        else
                            SetY((EquationContainer)entry.Value, false);
                        break;
                    case "_z":
                        // Compatibility for version v1.4.0
                        if (entry.Value is double valZ)
                            Z = new EquationContainer(typeof(StringLengthConverter), valZ);
                        else
                            SetZ((EquationContainer)entry.Value, false);
                        break;
                    case "_n1":
                        // Compatibility for version v1.4.0
                        if (entry.Value is double valN1)
                            N1 = new EquationContainer(typeof(StringLengthConverter), valN1);
                        else
                            SetN1((EquationContainer)entry.Value, false);
                        break;
                    case "_n2":
                        // Compatibility for version v1.4.0
                        if (entry.Value is double valN2)
                            N2 = new EquationContainer(typeof(StringLengthConverter), valN2);
                        else
                            SetN2((EquationContainer)entry.Value, false);
                        break;
                    case "_n3":
                        // Compatibility for version v1.4.0
                        if (entry.Value is double valN3)
                            N3 = new EquationContainer(typeof(StringLengthConverter), valN3);
                        else
                            SetN3((EquationContainer)entry.Value, false);
                        break;
                    case "_rotationalSpeed":
                    case "<RotationalSpeed2>k__BackingField":
                        // Compatibility for version v1.4.0
                        if (entry.Value is double valRot)
                            RotationalSpeed = new EquationContainer(typeof(StringRotationalSpeedConverter),
                                                                    Math.Sqrt(Math.Abs(valRot)));
                        else
                            SetRotationalSpeed((EquationContainer)entry.Value, false);
                        break;
                    case "_axisymmetric":
                        _axisymmetric = (bool)entry.Value; break;
                    default:
                        break;
                }
            }
        }
    }
}
