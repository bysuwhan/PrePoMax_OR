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
    public partial class GmshSetupItem
    {
        // Constructor                                                                                                              
        public GmshSetupItem(SerializationInfo info, StreamingContext context)
            : base(info, context)
        {
            foreach (SerializationEntry entry in info)
            {
                switch (entry.Name)
                {
                    case "_algorithmMesh2D":
                        _algorithmMesh2D = (GmshAlgorithmMesh2DEnum)entry.Value; break;
                    case "_algorithmMesh3D":
                        _algorithmMesh3D = (GmshAlgorithmMesh3DEnum)entry.Value; break;
                    case "_algorithmRecombine":
                        _algorithmRecombine = (GmshAlgorithmRecombineEnum)entry.Value; break;
                    case "_recombineMinQuality":
                        _recombineMinQuality = (double)entry.Value; break;
                    case "_transfiniteThreeSided":
                        // Compatibility for version v2.6.4: a switch, on for the polar grid gmsh made then
                        if (entry.Value is bool threeSided)
                            _transfiniteThreeSided = threeSided ? TransfiniteThreeSidedEnum.Polar :
                                                                  TransfiniteThreeSidedEnum.No;
                        else _transfiniteThreeSided = (TransfiniteThreeSidedEnum)entry.Value;
                        break;
                    case "_transfinite":
                    case "_transfiniteFourSided":
                        _transfiniteFourSided = (bool)entry.Value; break;
                    case "_transfiniteAngleDeg":
                        _transfiniteAngleDeg = (double)entry.Value; break;
                    case "_optimizeFirstOrderShell":
                        _optimizeFirstOrderShell = (GmshOptimizeFirstOrderShellEnum)entry.Value; break;
                    case "_optimizeFirstOrderSolid":
                        _optimizeFirstOrderSolid = (GmshOptimizeFirstOrderSolidEnum)entry.Value; break;
                    case "_optimizeHighOrder":
                        _optimizeHighOrder = (GmshOptimizeHighOrderEnum)entry.Value; break;
                    case "_elementSizeType":
                        _elementSizeType = (ElementSizeTypeEnum)entry.Value; break;
                    case "_elementScaleFactor":
                        _elementScaleFactor = (double)entry.Value; break;
                    case "_numberOfLayers":     // Compatibility for version v1.5.7
                    case "_numberOfElements":
                        _numberOfElements = (int)entry.Value; break;
                    case "_normalizedLayerSizes":   // Compatibility for version v2.0.7
                    case "_layerSizes":
                        _layerSizes = (double[])entry.Value; break;
                    case "_numOfElementsPerLayer":
                        _numOfElementsPerLayer = (int[])entry.Value; break;
                    case "_numberOfThreads":
                        _numberOfThreads = (int)entry.Value; break;
                    default:
                        break;
                }
            }
            // Compatibility for version v1.5.7
            if (_layerSizes == null) _layerSizes = new double[] { 1 };
            if (_numOfElementsPerLayer == null) _numOfElementsPerLayer = new int[] { 1 };
        }
    }
}
