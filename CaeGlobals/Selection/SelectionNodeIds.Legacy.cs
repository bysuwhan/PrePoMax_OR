// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

using System.Runtime.Serialization;

namespace CaeGlobals
{
    public partial class SelectionNodeIds
    {
        // Constructor                                                                                                              
        public SelectionNodeIds(SerializationInfo info, StreamingContext context)
            : base(info, context)
        {
            foreach (SerializationEntry entry in info)
            {
                switch (entry.Name)
                {
                    case "_selectAll":
                        _selectAll = (bool)entry.Value; break;
                    case "_itemIds":
                        _itemIds = (int[])entry.Value; break;
                    case "_geometryIds":    // compatibility version v2.1.2
                    case "_isGeometryBased":
                        _isGeometryBased = (bool)entry.Value; break;
                    case "_geometrySelectMode":
                        _geometrySelectMode = (GeometrySelectModeEnum)entry.Value; break;
                    default:
                        break;
                }
            }
        }
    }
}
