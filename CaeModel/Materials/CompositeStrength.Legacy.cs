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
    public partial class CompositeStrength
    {
        // Constructor                                                                                                              
        public CompositeStrength(SerializationInfo info, StreamingContext context)
            : base(info, context)
        {
            foreach (SerializationEntry entry in info)
            {
                switch (entry.Name)
                {
                    case "_tensileStrength1":
                        SetTensileStrength1((EquationContainer)entry.Value, false); break;
                    case "_compressiveStrength1":
                        SetCompressiveStrength1((EquationContainer)entry.Value, false); break;
                    case "_tensileStrength2":
                        SetTensileStrength2((EquationContainer)entry.Value, false); break;
                    case "_compressiveStrength2":
                        SetCompressiveStrength2((EquationContainer)entry.Value, false); break;
                    case "_shearStrength12":
                        SetShearStrength12((EquationContainer)entry.Value, false); break;
                    case "_shearStrength23":
                        SetShearStrength23((EquationContainer)entry.Value, false); break;
                    case "_tsaiWuCoefficient":
                        SetTsaiWuCoefficient((EquationContainer)entry.Value, false); break;
                    default:
                        break;
                }
            }
        }
    }
}
