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
    public partial class Elastic
    {
        // Constructor                                                                                                              
        public Elastic(SerializationInfo info, StreamingContext context)
            : base(info, context)
        {
            // Compatibility for version v1.0.0
            double youngsModulus = double.NaN;
            double poissonsRatio = double.NaN;
            //
            foreach (SerializationEntry entry in info)
            {
                switch (entry.Name)
                {
                    case "_youngsPoissonsTemp":
                        // Compatibility for version v1.4.0
                        if (entry.Value is double[][] values)
                            SetYoungsPoissonsTemp(values, false);
                        else
                            SetYoungsPoissonsTemp((EquationContainer[][])entry.Value, false);
                        break;
                    case "_youngsModulus":
                        youngsModulus = (double)entry.Value;
                        break;
                    case "_poissonsRatio":
                        poissonsRatio = (double)entry.Value;
                        break;
                    default:
                        break;
                }
            }
            //
            if (!double.IsNaN(youngsModulus) && !double.IsNaN(poissonsRatio))
            {
                double[][] values = new double[][] { new double[] { youngsModulus, poissonsRatio, 0 } };
                SetYoungsPoissonsTemp(values, false);
            }
        }
    }
}
