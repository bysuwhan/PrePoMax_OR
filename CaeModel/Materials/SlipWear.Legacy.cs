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
    public partial class SlipWear
    {
        // Constructor                                                                                                              
        public SlipWear(SerializationInfo info, StreamingContext context)
            : base(info, context)
        {
            foreach (SerializationEntry entry in info)
            {
                switch (entry.Name)
                {
                    case "_hardness":
                        // Compatibility for version v1.4.0
                        if (entry.Value is double valueH)
                            Hardness = new EquationContainer(typeof(StringPressureConverter), valueH);
                        else
                            SetHardness((EquationContainer)entry.Value, false);
                        break;
                    case "_wearCoefficient":
                        // Compatibility for version v1.4.0
                        if (entry.Value is double valueW)
                            WearCoefficient = new EquationContainer(typeof(StringDoubleConverter), valueW);
                        else
                            SetWearCoefficient((EquationContainer)entry.Value, false);
                        break;
                    default:
                        break;
                }
            }
        }
    }
}
