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

namespace CaeModel
{
    public partial class ThermalConductivity
    {
        // Constructor                                                                                                              
        public ThermalConductivity(SerializationInfo info, StreamingContext context)
            : base(info, context)
        {
            foreach (SerializationEntry entry in info)
            {
                switch (entry.Name)
                {
                    case "_thermalConductivityTemp":
                        // Compatibility for version v1.4.0
                        if (entry.Value is double[][] values)
                            SetThermalConductivityTemp(values, false);
                        else
                            SetThermalConductivityTemp((EquationContainer[][])entry.Value, false);
                        break;
                    default:
                        break;
                }
            }
        }
    }
}
