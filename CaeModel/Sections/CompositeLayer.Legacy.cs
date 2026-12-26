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
    public partial class CompositeLayer
    {
        // Constructor                                                                                                              
        public CompositeLayer(SerializationInfo info, StreamingContext context)
        {
            foreach (SerializationEntry entry in info)
            {
                switch (entry.Name)
                {
                    case "_materialName":
                        _materialName = (string)entry.Value; break;
                    case "_thickness":
                        SetThickness((EquationContainer)entry.Value, false); break;
                    case "_angle":
                        SetAngle((EquationContainer)entry.Value, false); break;
                    default:
                        break;
                }
            }
        }
    }
}
