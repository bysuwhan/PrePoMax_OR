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
    public partial class LocalMeshSize
    {
        // Constructor                                                                                                              
        public LocalMeshSize(SerializationInfo info, StreamingContext context)
            : base(info, context)
        {
            Reset();    // Compatibility v2.4.4
            //
            foreach (SerializationEntry entry in info)
            {
                switch (entry.Name)
                {
                    case "_type":
                        _type = (LocalMeshSizeTypeEnum)entry.Value; break;
                    case "_meshSize":
                        _meshSize = (double)entry.Value; break;
                    case "_numOfElements":
                        _numOfElements = (int)entry.Value; break;
                    default:
                        break;
                }
            }
        }
    }
}
