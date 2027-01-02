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
    public partial class SweepMesh
    {
        // Constructor                                                                                                              
        public SweepMesh(SerializationInfo info, StreamingContext context)
            : base(info, context)
        {
            // An item written before the source mesher could be chosen was meshed with gmsh
            SetQuadWildDefaults();
            // An item written before the symmetry could be used meshed every cell, and keeps doing so
            _symmetry = SweepSymmetryEnum.Off;
            foreach (SerializationEntry entry in info)
            {
                switch (entry.Name)
                {
                    case "_numberOfLayerSmoothSteps":
                        break;  // Removed - the layer interior is no longer built by smoothing
                    case "_sourceType":
                        // A revolve item written by the revolve mesher the sweep replaced carried an enum of its own,
                        // with the same values
                        if (entry.Value is RevolveSourceTypeEnum revolveSourceType)
                            _sourceType = (SweepSourceTypeEnum)(int)revolveSourceType;
                        else _sourceType = (SweepSourceTypeEnum)entry.Value;
                        break;
                    case "_numberOfGlobalSmoothSteps":
                        _numberOfGlobalSmoothSteps = (int)entry.Value; break;
                    case "_keepImprintEdges":
                        _keepImprintEdges = (bool)entry.Value; break;
                    case "_direction":
                        break;  // Removed - every block carries an arrow of its own
                    case "_sweepCenter":
                    case "_extrudeCenter":
                        break;  // Removed - every block carries an arrow of its own
                    case "_sideSurfaceIds":
                        {
                            // Written before the blocks were recorded: a single block, whose walls these are
                            int[] sideSurfaceIds = (int[])entry.Value;
                            if (sideSurfaceIds != null) _blockSideSurfaceIds = new int[][] { sideSurfaceIds };
                            break;
                        }
                    case "_blockSourceSurfaceIds":
                        _blockSourceSurfaceIds = (int[][])entry.Value; break;
                    case "_blockSideSurfaceIds":
                        _blockSideSurfaceIds = (int[][])entry.Value; break;
                    case "_blockTargetSurfaceIds":
                        _blockTargetSurfaceIds = (int[][])entry.Value; break;
                    case "_layerGroupEdgeIds":
                        _layerGroupEdgeIds = (int[][][])entry.Value; break;
                    case "_blockArrowStarts":
                        _blockArrowStarts = (double[][])entry.Value; break;
                    case "_blockArrowDirections":
                        _blockArrowDirections = (double[][])entry.Value; break;
                    case "_blockRevolveAxes":
                        _blockRevolveAxes = (double[][])entry.Value; break;
                    case "_sourceMesher":
                        _sourceMesher = (SweepSourceMesherEnum)entry.Value; break;
                    case "_quadWildAlpha":
                        _quadWildAlpha = (double)entry.Value; break;
                    case "_quadWildFlowProfile":
                        _quadWildFlowProfile = (QuadWildFlowProfileEnum)entry.Value; break;
                    case "_quadWildSmooth":
                        _quadWildSmooth = (bool)entry.Value; break;
                    case "_quadWildFallbackToGmsh":
                        _quadWildFallbackToGmsh = (bool)entry.Value; break;
                    case "_symmetry":
                        _symmetry = (SweepSymmetryEnum)entry.Value; break;
                    case "_symmetryPlanes":
                        _symmetryPlanes = (double[][])entry.Value; break;
                    case "_symmetryPartIds":
                        _symmetryPartIds = (int[][])entry.Value; break;
                    case "_symmetryLocalMeshSizeNames":
                        _symmetryLocalMeshSizeNames = (string[])entry.Value; break;
                    case "_symmetryLocalMeshSizeIds":
                        _symmetryLocalMeshSizeIds = (int[][])entry.Value; break;
                    case "_symmetryNotUsedReasons":
                        _symmetryNotUsedReasons = (string[])entry.Value; break;
                    case "_symmetryNotUsedPartIds":
                        _symmetryNotUsedPartIds = (int[])entry.Value; break;
                    case "_unsweptCellReasons":
                        _unsweptCellReasons = (string[])entry.Value; break;
                    case "_unsweptCellPartIds":
                        _unsweptCellPartIds = (int[])entry.Value; break;
                    default:
                        break;
                }
            }
        }
    }
}
