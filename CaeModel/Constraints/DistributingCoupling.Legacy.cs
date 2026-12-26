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
    public partial class DistributingCoupling
    {
        // Constructor                                                                                                              
        public DistributingCoupling(SerializationInfo info, StreamingContext context)
            : base(info, context)
        {
            foreach (SerializationEntry entry in info)
            {
                switch (entry.Name)
                {
                    case "_u1":
                        _u1 = (bool)entry.Value; break;
                    case "_u2":
                        _u2 = (bool)entry.Value; break;
                    case "_u3":
                        _u3 = (bool)entry.Value; break;
                    case "_ur1":
                        _ur1 = (bool)entry.Value; break;
                    case "_ur2":
                        _ur2 = (bool)entry.Value; break;
                    case "_ur3":
                        _ur3 = (bool)entry.Value; break;
                    //
                    default:
                        break;
                }
            }
        }
    }
}
