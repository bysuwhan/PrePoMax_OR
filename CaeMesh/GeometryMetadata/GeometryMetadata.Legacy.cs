// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

using System;
using System.Collections.Generic;
using System.Runtime.Serialization;

namespace CaeMesh
{
    public partial class GeometryMetadata
    {
        // Constructor                                                                                                              
        // The entities are saved as one block of bytes. Saved one object at a time, the faces and edges of an assembly
        // are hundreds of thousands of objects, and the binary formatter takes seconds to copy or save them
        protected GeometryMetadata(SerializationInfo info, StreamingContext context)
        {
            foreach (SerializationEntry entry in info)
            {
                switch (entry.Name)
                {
                    case "_formatVersion":
                        _formatVersion = (int)entry.Value; break;
                    case "_coordinateSystem":
                        _coordinateSystem = (string)entry.Value; break;
                    case "_lengthUnit":
                        _lengthUnit = (string)entry.Value; break;
                    case "_entityData":
                        _entities = ReadEntities((byte[])entry.Value);
                        _kindIdEntity = CreateKindIdEntity(_entities);
                        break;
                    case "_entities":
                        // Compatibility for version v2.6.0
                        _entities = (Dictionary<string, List<GeometryMetadataEntity>>)entry.Value; break;
                    default:
                        throw new NotSupportedException();
                }
            }
        }
    }
}
