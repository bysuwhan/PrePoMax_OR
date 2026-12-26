// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

using System.Runtime.Serialization;

namespace CaeModel
{
    public partial class DistributionFromEquation
    {
        // Constructor                                                                                                              
        public DistributionFromEquation(SerializationInfo info, StreamingContext context)
            : base(info, context)
        {
            foreach (SerializationEntry entry in info)
            {
                switch (entry.Name)
                {
                    case "_equationMagnitude":
                        _equationMagnitude = (string)entry.Value; break;
                    case "_equationD1":
                        _equationD1 = (string)entry.Value; break;
                    case "_equationD2":
                        _equationD2 = (string)entry.Value; break;
                    case "_equationD3":
                        _equationD3 = (string)entry.Value; break;
                    default:
                        break;
                }
            }
        }
    }
}
