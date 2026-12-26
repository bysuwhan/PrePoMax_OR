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
    public partial class GapSectionData
    {
        // Constructor                                                                                                              
        public GapSectionData(SerializationInfo info, StreamingContext context)
            : base(info, context)
        {
            foreach (SerializationEntry entry in info)
            {
                switch (entry.Name)
                {
                    case "_clearance":
                        _clearance = (double)entry.Value;
                        break;
                    case "_direction":
                        _direction = (double[])entry.Value;
                        break;
                    case "_springStiffness":
                        _springStiffness = (double)entry.Value;
                        break;
                    case "_tensileForceAtNegativeInfinity":
                        _tensileForceAtNegativeInfinity = (double)entry.Value;
                        break;
                    default:
                        break;
                }
            }
        }
    }
}
