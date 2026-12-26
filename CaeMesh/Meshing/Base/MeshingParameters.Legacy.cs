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
    public partial class MeshingParameters
    {
        // Constructor                                                                                                              
        public MeshingParameters(SerializationInfo info, StreamingContext context)
            : base(info, context)
        {
            // Compatibility for the values added since a file was written, which it does not carry
            SetDefaultValues();
            //
            foreach (SerializationEntry entry in info)
            {
                switch (entry.Name)
                {
                    case "_advancedView":
                        _advancedView = (bool)entry.Value; break;
                    case "_defaultSizeIsRelative":
                        _defaultSizeIsRelative = (bool)entry.Value; break;
                    case "_relativeSize":
                        _relativeSize = (bool)entry.Value; break;
                    //
                    case "_factorMax":
                        _factorMax = (double)entry.Value; break;
                    case "_factorMin":
                        _factorMin = (double)entry.Value; break;
                    //
                    case "_maxH":
                        _maxH = (double)entry.Value; break;
                    case "_minH":
                        _minH = (double)entry.Value; break;
                    case "_fineness":
                        _fineness = (double)entry.Value; break;
                    case "_grading":
                        _grading = (double)entry.Value; break;
                    case "_elementsPerEdge":
                    case "_elementsperedge":        // Compatibility for version v1.4.1
                        _elementsPerEdge = (double)entry.Value; break;
                    case "_elementsPerCurve":
                    case "_elementspercurve":       // Compatibility for version v1.4.1
                        _elementsPerCurve = (double)entry.Value; break;
                    case "_secondOrder":
                        _secondOrder = (bool)entry.Value; break;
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
                    case "_midsideNodesOnGeometry":
                        _midsideNodesOnGeometry = (bool)entry.Value; break;
                    case "_optimizeSteps2D":
                        _optimizeSteps2D = (int)entry.Value; break;
                    case "_optimizeSteps3D":
                        _optimizeSteps3D = (int)entry.Value; break;
                    case "_splitCompoundMesh":
                        _splitCompoundMesh = (bool)entry.Value; break;
                    case "_mergeCompoundParts":
                        _mergeCompoundParts = (bool)entry.Value; break;
                    case "_mergeCells":
                        _mergeCells = (bool)entry.Value; break;
                    // Compatibility for version v2.6.2: _useMmg, _factorHausdorff, _hausdorff and
                    // _keepModelEdges belong to ShellMmg and are intentionally dropped, so a model
                    // that selected MMG through the meshing parameters loads and uses Netgen
                    default:
                        break;
                }
            }
        }
    }
}
