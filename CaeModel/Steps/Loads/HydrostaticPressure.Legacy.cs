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
    public partial class HydrostaticPressure
    {
        // Constructor                                                                                                              
        public HydrostaticPressure(SerializationInfo info, StreamingContext context)
            : base(info, context)
        {
            // Compatibility for version v1.4.0
            if (_regionType == RegionTypeEnum.PartName) _regionType = RegionTypeEnum.Selection;
            _hydrostaticPressureCutoff = HydrostaticPressureCutoffEnum.None;
            //
            foreach (SerializationEntry entry in info)
            {
                switch (entry.Name)
                {
                    // Compatibility for version v1.4.0
                    case "_firstPointCoor":
                        double[] coor1 = (double[])entry.Value;
                        X1 = new EquationContainer(typeof(StringLengthConverter), coor1[0]);
                        Y1 = new EquationContainer(typeof(StringLengthConverter), coor1[1]);
                        Z1 = new EquationContainer(typeof(StringLengthConverter), coor1[2]);
                        break;
                    // Compatibility for version v1.4.0
                    case "_secondPointCoor":
                        double[] coor2 = (double[])entry.Value;
                        X2 = new EquationContainer(typeof(StringLengthConverter), coor2[0]);
                        Y2 = new EquationContainer(typeof(StringLengthConverter), coor2[1]);
                        Z2 = new EquationContainer(typeof(StringLengthConverter), coor2[2]);
                        break;
                    case "_x1":
                        SetX1((EquationContainer)entry.Value, false); break;
                    case "_y1":
                        SetY1((EquationContainer)entry.Value, false); break;
                    case "_z1":
                        SetZ1((EquationContainer)entry.Value, false); break;
                    case "_x2":
                        SetX2((EquationContainer)entry.Value, false); break;
                    case "_y2":
                        SetY2((EquationContainer)entry.Value, false); break;
                    case "_z2":
                        SetZ2((EquationContainer)entry.Value, false); break;
                    case "_n1":
                        // Compatibility for version v1.4.0
                        if (entry.Value is double valueN1)
                            N1 = new EquationContainer(typeof(StringLengthConverter), valueN1);
                        else
                            SetN1((EquationContainer)entry.Value, false);
                        break;
                    case "_n2":
                        // Compatibility for version v1.4.0
                        if (entry.Value is double valueN2)
                            N2 = new EquationContainer(typeof(StringLengthConverter), valueN2);
                        else
                            SetN2((EquationContainer)entry.Value, false);
                        break;
                    case "_n3":
                        // Compatibility for version v1.4.0
                        if (entry.Value is double valueN3)
                            N3 = new EquationContainer(typeof(StringLengthConverter), valueN3);
                        else
                            SetN3((EquationContainer)entry.Value, false);
                        break;
                    case "_firstPointPressure":
                        // Compatibility for version v1.4.0
                        if (entry.Value is double valueP1)
                            FirstPointPressure = new EquationContainer(typeof(StringPressureConverter), valueP1);
                        else
                            SetFirstPointPressure((EquationContainer)entry.Value, false);
                        break;
                    case "_secondPointPressure":
                        // Compatibility for version v1.4.0
                        if (entry.Value is double valueP2)
                            SecondPointPressure = new EquationContainer(typeof(StringPressureConverter), valueP2);
                        else
                            SetSecondPointPressure((EquationContainer)entry.Value, false);
                        break;
                    case "_hydrostaticPressureCutoff":
                        _hydrostaticPressureCutoff = (HydrostaticPressureCutoffEnum)entry.Value; break;
                    default:
                        break;
                }
            }
        }
    }
}
