// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

using CaeGlobals;
using System.Drawing;
using System.Runtime.Serialization;

namespace CaeModel
{
    public abstract partial class Constraint
    {
        // Constructor                                                                                                              
        public Constraint(SerializationInfo info, StreamingContext context)
            : base (info, context)
        {
            foreach (SerializationEntry entry in info)
            {
                switch (entry.Name)
                {
                    case "_masterRegionName":
                        _masterRegionName = (string)entry.Value; break;
                    case "_masterRegionType":
                        _masterRegionType = (RegionTypeEnum)entry.Value; break;
                    case "_slaveRegionName":
                        _slaveRegionName = (string)entry.Value; break;
                    case "_slaveRegionType":
                        _slaveRegionType = (RegionTypeEnum)entry.Value; break;
                    //
                    case "_masterCreationIds":
                        _masterCreationIds = (int[])entry.Value; break;
                    case "_masterCreationData":
                        _masterCreationData = (Selection)entry.Value; break;
                    case "_slaveCreationIds":
                        _slaveCreationIds = (int[])entry.Value; break;
                    case "_slaveCreationData":
                        _slaveCreationData = (Selection)entry.Value; break;
                    //
                    case "_masterColor":
                        _masterColor = (Color)entry.Value; break;
                    case "_slaveColor":
                        _slaveColor = (Color)entry.Value; break;
                    //
                    case "_twoD":
                        _twoD = (bool)entry.Value; break;
                    //
                    default:
                        break;
                }
            }
        }
    }
}
