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
using CaeResults;

namespace CaeModel
{
    public abstract partial class MappedDistribution
    {
        // Constructor                                                                                                              
        public MappedDistribution(SerializationInfo info, StreamingContext context)
            : base(info, context)
        {
            foreach (SerializationEntry entry in info)
            {
                switch (entry.Name)
                {
                    case "_interpolatorType":
                        _interpolatorType = (CloudInterpolatorEnum)entry.Value; break;
                    case "_interpolatorRadius":
                        SetInterpolatorRadius((EquationContainer)entry.Value, false); break;
                    case "_scaleX":
                        SetScaleX((EquationContainer)entry.Value, false); break;
                    case "_scaleY":
                        SetScaleY((EquationContainer)entry.Value, false); break;
                    case "_scaleZ":
                        SetScaleZ((EquationContainer)entry.Value, false); break;
                    case "_translateX":
                        SetTranslateX((EquationContainer)entry.Value, false); break;
                    case "_translateY":
                        SetTranslateY((EquationContainer)entry.Value, false); break;
                    case "_translateZ":
                        SetTranslateZ((EquationContainer)entry.Value, false); break;
                    case "_coorValues":
                        _coorValues = (double[][])entry.Value; break;
                    default:
                        break;
                }
            }
        }
    }
}
