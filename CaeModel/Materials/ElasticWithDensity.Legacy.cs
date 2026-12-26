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
    public partial class ElasticWithDensity
    {
        // Constructor                                                                                                              
        public ElasticWithDensity(SerializationInfo info, StreamingContext context)
            : base(info, context)
        {
            foreach (SerializationEntry entry in info)
            {
                switch (entry.Name)
                {
                    case "_youngsModulus":
                        // Compatibility for version v1.4.0
                        if (entry.Value is double valueE)
                            YoungsModulus = new EquationContainer(typeof(StringPressureConverter), valueE);
                        else
                            SetYoungsModulus((EquationContainer)entry.Value, false);
                        break;
                    case "_poissonsRatio":
                        // Compatibility for version v1.4.0
                        if (entry.Value is double valueV)
                            SetPoissonsRatio(new EquationContainer(typeof(StringDoubleConverter), valueV), false);
                        else
                            SetPoissonsRatio((EquationContainer)entry.Value, false);
                        break;
                    case "_density":
                        // Compatibility for version v1.4.0
                        if (entry.Value is double valueRho)
                            Density = new EquationContainer(typeof(StringDensityConverter), valueRho);
                        else
                            SetDensity((EquationContainer)entry.Value, false);
                        break;
                    default:
                        break;
                }
            }
        }
    }
}
