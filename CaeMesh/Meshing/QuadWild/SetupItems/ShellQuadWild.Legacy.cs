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
    public partial class ShellQuadWild
    {
        // Constructor                                                                                                              
        public ShellQuadWild(SerializationInfo info, StreamingContext context)
            : base(info, context)
        {
            Reset();
            //
            foreach (SerializationEntry entry in info)
            {
                switch (entry.Name)
                {
                    case "_triangulationMesher":
                        _triangulationMesher = (MesherTypeEnum)entry.Value; break;
                    case "_preview":
                        _preview = (bool)entry.Value; break;
                    case "_smooth":
                        _smooth = (bool)entry.Value; break;
                    case "_scaleFactor":
                        break;  // Removed - the quad size follows the triangulation
                    case "_alpha":
                        _alpha = (double)entry.Value; break;
                    case "_flowProfile":
                        _flowProfile = (QuadWildFlowProfileEnum)entry.Value; break;
                    case "_boundaryLayer":
                        _boundaryLayer = (QuadWildBoundaryLayerEnum)entry.Value; break;
                    case "_keepFilesOnFailure":
                        _keepFilesOnFailure = (bool)entry.Value; break;
                    case "_debugVisualization":
                        _debugVisualization = (bool)entry.Value; break;
                    case "_oldAlgorithm":
                        _oldAlgorithm = (bool)entry.Value; break;
                    case "_pinEdgeNodes":
                        _pinEdgeNodes = (bool)entry.Value; break;
                    case "_edgeRotations":
                        _edgeRotations = (bool)entry.Value; break;
                    case "_singularityPosition":
                        _singularityPosition = (double)entry.Value; break;
                    case "_countSearch":
                        _countSearch = (int)entry.Value; break;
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
