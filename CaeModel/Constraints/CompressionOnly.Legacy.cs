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
    public partial class CompressionOnly
    {
        // Constructor                                                                                                              
        public CompressionOnly(SerializationInfo info, StreamingContext context)
           : base(info, context)
        {
            foreach (SerializationEntry entry in info)
            {
                switch (entry.Name)
                {
                    case "_clearance":
                        SetClearance((EquationContainer)entry.Value, false);
                        break;
                    case "_springStiffness":
                        SetSpringStiffness((EquationContainer)entry.Value, false);
                        break;
                    case "_tensileForceAtNegInfinity":
                        SetTensileForceAtNegativeInfinity((EquationContainer)entry.Value, false);
                        break;
                    case "_offset":
                        SetOffset((EquationContainer)entry.Value, false);
                        break;
                    case "_nonLinear":
                        _nonLinear = (bool)entry.Value;
                        break;
                    default:
                        break;
                }
            }
            // Compatibility for version v1.5.3
            if (_offset == null) Offset = new EquationContainer(typeof(StringLengthConverter), 0);
            // Compatibility for version v2.2.11
            if (_clearance == null) Clearance = new EquationContainer(typeof(StringLengthConverter), 0);
        }
    }
}
