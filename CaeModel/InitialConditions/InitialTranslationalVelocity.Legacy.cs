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
    public partial class InitialTranslationalVelocity
    {
        // Constructor                                                                                                              
        public InitialTranslationalVelocity(SerializationInfo info, StreamingContext context)
            : base(info, context)
        {
            foreach (SerializationEntry entry in info)
            {
                switch (entry.Name)
                {
                    case "_nodeId":
                        _nodeId = (int)entry.Value; break;
                    case "_v1":
                        SetV1((EquationContainer)entry.Value, false); break;
                    case "_v2":
                        SetV2((EquationContainer)entry.Value, false); break;
                    case "_v3":
                        SetV3((EquationContainer)entry.Value, false); break;
                    case "_magnitude":
                        SetMagnitude((EquationContainer)entry.Value, false); break;
                    default:
                        break;
                }
            }
        }
    }
}
