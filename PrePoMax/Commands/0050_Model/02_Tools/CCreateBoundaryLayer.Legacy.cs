// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

using CaeMesh;
using System.Runtime.Serialization;

namespace PrePoMax.Commands
{
    partial class CCreateBoundaryLayer
    {
        // Constructor                                                                                                              
        public CCreateBoundaryLayer(SerializationInfo info, StreamingContext context)
            : base(info, context)
        {
            int[] geometryIds = null;
            foreach (SerializationEntry entry in info)
            {
                switch (entry.Name)
                {
                    case "_geometryIds":            // Compatibility for version v2.6.2 and older
                        geometryIds = (int[])entry.Value; break;
                    case "_geometrySelection":
                        _geometrySelection = (GeometrySelection)entry.Value; break;
                    case "_thickness":
                        _thickness = (double)entry.Value; break;
                }
            }
            // An older command stored the resolved ids only; it keeps replaying from them
            if (_geometrySelection == null)
                _geometrySelection = new GeometrySelection("Selection", geometryIds, null);
        }
    }
}
