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
    public partial class STLoad
    {
        // Constructor                                                                                                              
        public STLoad(SerializationInfo info, StreamingContext context)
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
                    case "_f1":
                        // Compatibility for version v1.4.0
                        if (entry.Value is double valueF1)
                            F1 = new EquationContainer(typeof(StringForceConverter), valueF1);
                        else
                            SetF1((EquationContainer)entry.Value, false);
                        break;
                    case "_f2":
                        // Compatibility for version v1.4.0
                        if (entry.Value is double valueF2)
                            F2 = new EquationContainer(typeof(StringForceConverter), valueF2);
                        else
                            SetF2((EquationContainer)entry.Value, false);
                        break;
                    case "_f3":
                        // Compatibility for version v1.4.0
                        if (entry.Value is double valueF3)
                            F3 = new EquationContainer(typeof(StringForceConverter), valueF3);
                        else
                            SetF3((EquationContainer)entry.Value, false);
                        break;
                    case "_fMagnitude":
                    case "_magnitude":  // Compatibility for version v2.2.4
                        SetFMagnitude((EquationContainer)entry.Value, false); break;
                    case "_p1":
                        SetP1((EquationContainer)entry.Value, false);
                        break;
                    case "_p2":
                        SetP2((EquationContainer)entry.Value, false);
                        break;
                    case "_p3":
                        SetP3((EquationContainer)entry.Value, false);
                        break;
                    case "_pMagnitude":
                        SetPMagnitude((EquationContainer)entry.Value, false); break;
                    case "_distributionName":
                        _distributionName = (string)entry.Value; break;
                    default:
                        break;
                }
            }
            // Compatibility for version v1.4.0
            if (_fMagnitude == null)
            {
                double mag = Math.Sqrt(_f1.Value * _f1.Value + _f2.Value * _f2.Value + _f3.Value * _f3.Value);
                FMagnitude = new EquationContainer(typeof(StringForceConverter), mag);
            }
            // Compatibility for version v2.2.4
            if (_distributionName == null) _distributionName = Distribution.DefaultDistributionName;
            if (_p1 == null) P1 = new EquationContainer(typeof(StringPressureConverter), 0);
            if (_p2 == null) P2 = new EquationContainer(typeof(StringPressureConverter), 0);
            if (_p3 == null) P3 = new EquationContainer(typeof(StringPressureConverter), 0);
            if (_pMagnitude == null) PMagnitude = new EquationContainer(typeof(StringPressureConverter), 0);
        }
    }
}
