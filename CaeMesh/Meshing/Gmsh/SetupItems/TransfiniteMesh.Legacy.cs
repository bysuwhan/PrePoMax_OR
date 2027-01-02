// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

using System.Runtime.Serialization;

namespace CaeMesh
{
    public partial class TransfiniteMesh
    {
        // Constructor                                                                                                              
        public TransfiniteMesh(SerializationInfo info, StreamingContext context)
            : base(info, context)
        {
            foreach (SerializationEntry entry in info)
            {
                switch (entry.Name)
                {
                    case "_allowPyramidElements":
                        _allowPyramidElements = (bool)entry.Value; break;
                    default:
                        break;
                }
            }
            //
            ReplaceFreeThreeSided();
        }
    }
}
