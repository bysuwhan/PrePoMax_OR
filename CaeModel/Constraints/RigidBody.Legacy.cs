// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

using CaeGlobals;
using System.Runtime.Serialization;

namespace CaeModel
{
    public partial class RigidBody
    {
        // Constructor                                                                                                              
        public RigidBody(SerializationInfo info, StreamingContext context)
            : base(info, context)
        {
            foreach (SerializationEntry entry in info)
            {
                switch (entry.Name)
                {
                    // Compatibility for version v1.1.1
                    case "_referencePointName":
                        MasterRegionName = (string)entry.Value; break;
                    // Compatibility for version v1.1.1
                    case "_regionName":
                        RegionName = (string)entry.Value; break;
                    // Compatibility for version v1.1.1
                    case "_regionType":
                        RegionType = (RegionTypeEnum)entry.Value; break;
                    // Compatibility for version v1.1.1
                    case "_creationIds":
                        CreationIds = (int[])entry.Value; break;
                    // Compatibility for version v1.1.1
                    case "_creationData":
                        CreationData = (Selection)entry.Value; break;
                    //
                    default:
                        break;
                }
            }
        }
    }
}
