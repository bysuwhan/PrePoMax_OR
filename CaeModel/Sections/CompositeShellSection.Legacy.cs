// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

using System.Collections.Generic;
using System.Runtime.Serialization;

namespace CaeModel
{
    public partial class CompositeShellSection
    {
        // Constructor                                                                                                              
        public CompositeShellSection(SerializationInfo info, StreamingContext context)
            : base(info, context)
        {
            foreach (SerializationEntry entry in info)
            {
                switch (entry.Name)
                {
                    case "_layers":
                        _layers = (List<CompositeLayer>)entry.Value; break;
                    case "_symmetric":
                        _symmetric = (bool)entry.Value; break;
                    default:
                        break;
                }
            }
        }
    }
}
