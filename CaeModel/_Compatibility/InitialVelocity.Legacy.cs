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
    public partial class InitialVelocity
    {
        // Constructor                                                                                                              
        public InitialVelocity(SerializationInfo info, StreamingContext context)
            : base(info, context)
        {
            foreach (SerializationEntry entry in info)
            {
                switch (entry.Name)
                {
                    case "InitialCondition+_regionName":
                        RegionName = (string)entry.Value; break;
                    case "InitialCondition+_regionType":
                        RegionType = (RegionTypeEnum)entry.Value; break;
                    case "InitialCondition+_creationIds":
                        CreationIds = (int[])entry.Value; break;
                    case "InitialCondition+_creationData":
                        CreationData = (Selection)entry.Value; break;
                    case "_twoD":
                        _twoD = (bool)entry.Value; break;
                    case "_color":
                        _color = (Color)entry.Value; break;
                    //
                    case "_v1":
                        _v1 = (double)entry.Value; break;
                    case "_v2":
                        _v2 = (double)entry.Value; break;
                    case "_v3":
                        _v3 = (double)entry.Value; break;
                    default:
                        break;
                }
            }
        }
    }
}
