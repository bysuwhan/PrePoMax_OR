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
    public partial class Plastic
    {
        // Constructor                                                                                                              
        public Plastic(SerializationInfo info, StreamingContext context)
            : base(info, context)
        {
            foreach (SerializationEntry entry in info)
            {
                switch (entry.Name)
                {
                    case "_stressStrainTemp":
                    case "<StressStrainTemp>k__BackingField":       // Compatibility for version v1.4.0
                        // Compatibility for version v1.4.0
                        if (entry.Value is double[][] values)
                            SetStressStrainTemp(values, false);
                        else
                            SetStressStrainTemp((EquationContainer[][])entry.Value, false);
                        break;
                    case "_hardening":
                    case "<Hardening>k__BackingField":              // Compatibility for version v1.4.0
                        _hardening = (PlasticHardening)entry.Value; break;
                    default:
                        break;
                }
            }
        }
    }
}
