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
    public partial class DisplacementRotation
    {
        // Constructor                                                                                                              
        public DisplacementRotation(SerializationInfo info, StreamingContext context)
            : base(info, context)
        {
            foreach (SerializationEntry entry in info)
            {
                switch (entry.Name)
                {
                    case "_u1":
                    case "<U1>k__BackingField":
                        // Compatibility for version v1.4.0
                        if (entry.Value is double valueU1)
                            U1 = new EquationContainer(typeof(StringLengthDOFConverter), valueU1);
                        else
                            SetU1((EquationContainer)entry.Value, false);
                        break;
                    case "_u2":
                    case "<U2>k__BackingField":
                        // Compatibility for version v1.4.0
                        if (entry.Value is double valueU2)
                            U2 = new EquationContainer(typeof(StringLengthDOFConverter), valueU2);
                        else
                            SetU2((EquationContainer)entry.Value, false);
                        break;
                    case "_u3":
                    case "<U3>k__BackingField":
                        // Compatibility for version v1.4.0
                        if (entry.Value is double valueU3)
                            U3 = new EquationContainer(typeof(StringLengthDOFConverter), valueU3);
                        else
                            SetU3((EquationContainer)entry.Value, false);
                        break;
                    case "_ur1":
                    case "<UR1>k__BackingField":
                        // Compatibility for version v1.4.0
                        if (entry.Value is double valueUR1)
                            UR1 = new EquationContainer(typeof(StringAngleDOFConverter), valueUR1);
                        else
                            SetUR1((EquationContainer)entry.Value, false);
                        break;
                    case "_ur2":
                    case "<UR2>k__BackingField":
                        // Compatibility for version v1.4.0
                        if (entry.Value is double valueUR2)
                            UR2 = new EquationContainer(typeof(StringAngleDOFConverter), valueUR2);
                        else
                            SetUR2((EquationContainer)entry.Value, false);
                        break;
                    case "_ur3":
                    case "<UR3>k__BackingField":
                        // Compatibility for version v1.4.0
                        if (entry.Value is double valueUR3)
                            UR3 = new EquationContainer(typeof(StringAngleDOFConverter), valueUR3);
                        else
                            SetUR3((EquationContainer)entry.Value, false);
                        break;
                    case "_distributionName":
                        _distributionName = (string)entry.Value; break;
                    default:
                        break;
                }
            }
            // Compatibility for version v2.6.4
            if (_distributionName == null) _distributionName = Distribution.DefaultDistributionName;
        }
    }
}
