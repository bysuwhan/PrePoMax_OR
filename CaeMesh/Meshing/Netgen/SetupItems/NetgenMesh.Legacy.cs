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
    public partial class NetgenMesh
    {
        // Constructor                                                                                                              
        public NetgenMesh(SerializationInfo info, StreamingContext context)
            : base(info, context)
        {
            // Compatibility for the Tetrahedral Netgen item, which carried no values
            SetDefaultValues();
            //
            foreach (SerializationEntry entry in info)
            {
                switch (entry.Name)
                {
                    case "_optimizeSteps2D":
                        _optimizeSteps2D = (int)entry.Value; break;
                    case "_optimizeSteps3D":
                        _optimizeSteps3D = (int)entry.Value; break;
                    case "_quadDominated":
                        _quadDominated = (bool)entry.Value; break;
                    case "_transfiniteFaces":
                        // The 4-sided faces of an earlier version, which had no 3-sided ones
                        _transfiniteFourSided = (NetgenTransfiniteFacesEnum)entry.Value != NetgenTransfiniteFacesEnum.None;
                        break;
                    case "_transfiniteThreeSided":
                        // Compatibility for version v2.6.4: a switch, on for the three blocks of quads made then
                        if (entry.Value is bool threeSided)
                            _transfiniteThreeSided = threeSided ? TransfiniteThreeSidedEnum.Mapped :
                                                                  TransfiniteThreeSidedEnum.No;
                        else _transfiniteThreeSided = (TransfiniteThreeSidedEnum)entry.Value;
                        break;
                    case "_transfiniteFourSided":
                        _transfiniteFourSided = (bool)entry.Value; break;
                    case "_transfiniteAngleDeg":
                        _transfiniteAngleDeg = (double)entry.Value; break;
                    default:
                        break;
                }
            }
        }
    }
}
