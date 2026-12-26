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
    public partial class ShellGmsh
    {
        // Constructor                                                                                                              
        public ShellGmsh(SerializationInfo info, StreamingContext context)
            : base(info, context)
        {
            _boundaryLayer = GmshBoundaryLayerEnum.None;
            foreach (SerializationEntry entry in info)
            {
                switch (entry.Name)
                {
                    case "_boundaryLayer":
                        _boundaryLayer = (GmshBoundaryLayerEnum)entry.Value; break;
                    default:
                        break;
                }
            }
        }
    }
}
