// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;

namespace CaeMesh
{
    public partial class FeMesh
    {
        // Constructor                                                                                                              
        public FeMesh(SerializationInfo info, StreamingContext context)
        {
            StringComparer sc = StringComparer.OrdinalIgnoreCase;
            CaeGlobals.OrderedDictionary<string, MeshingParameters> meshingParameters
                = new CaeGlobals.OrderedDictionary<string, MeshingParameters>("mp");
            CaeGlobals.OrderedDictionary<string, FeMeshRefinement> meshRefinements
                = new CaeGlobals.OrderedDictionary<string, FeMeshRefinement>("mr");
            //
            foreach (SerializationEntry entry in info)
            {
                switch (entry.Name)
                {
                    case "_meshRepresentation":
                        _meshRepresentation = (MeshRepresentation)entry.Value; break;
                    case "_meshingParameters":      // Compatibility for version v1.4.1
                        meshingParameters = (CaeGlobals.OrderedDictionary<string, MeshingParameters>)entry.Value; break;
                    case "_meshRefinements":        // Compatibility for version v1.4.1
                        meshRefinements = (CaeGlobals.OrderedDictionary<string, FeMeshRefinement>)entry.Value; break;
                    case "_meshSetupItems":
                        _meshSetupItems = (CaeGlobals.OrderedDictionary<string, MeshSetupItem>)entry.Value; break;
                    case "_parts":
                        if (entry.Value is Dictionary<string, BasePart> bpd)
                        {
                            // Compatibility for version v0.5.1
                            bpd.OnDeserialization(null);
                            _parts = new CaeGlobals.OrderedDictionary<string, BasePart>("", bpd, sc);
                        }
                        else if (entry.Value is CaeGlobals.OrderedDictionary<string, BasePart> bpod) _parts = bpod;
                        else if (entry.Value == null) _parts = null;
                        else throw new NotSupportedException();
                        break;
                    case "_nodeSets":
                        if (entry.Value is Dictionary<string, FeNodeSet> nsd)
                        {
                            // Compatibility for version v0.5.1
                            nsd.OnDeserialization(null);
                            _nodeSets = new CaeGlobals.OrderedDictionary<string, FeNodeSet>("", nsd, sc);
                        }
                        else if (entry.Value is CaeGlobals.OrderedDictionary<string, FeNodeSet> nsod) _nodeSets = nsod;
                        else if (entry.Value == null) _nodeSets = null;
                        else throw new NotSupportedException();
                        break;
                    case "_elementSets":
                        if (entry.Value is Dictionary<string, FeElementSet> esd)
                        {
                            // Compatibility for version v0.5.1
                            esd.OnDeserialization(null);
                            _elementSets = new CaeGlobals.OrderedDictionary<string, FeElementSet>("", esd, sc);
                        }
                        else if (entry.Value is CaeGlobals.OrderedDictionary<string, FeElementSet> esod) _elementSets = esod;
                        else if (entry.Value == null) _elementSets = null;
                        else throw new NotSupportedException();
                        break;
                    case "_surfaces":
                        if (entry.Value is Dictionary<string, FeSurface> sd)
                        {
                            // Compatibility for version v0.5.1
                            sd.OnDeserialization(null);
                            _surfaces = new CaeGlobals.OrderedDictionary<string, FeSurface>("", sd, sc);
                        }
                        else if (entry.Value is CaeGlobals.OrderedDictionary<string, FeSurface> sod) _surfaces = sod;
                        else if (entry.Value == null) _surfaces = null;
                        else throw new NotSupportedException();
                        break;
                    case "_referencePoints":
                        if (entry.Value is Dictionary<string, FeReferencePoint> rpd)
                        {
                            // Compatibility for version v0.5.1
                            rpd.OnDeserialization(null);
                            _referencePoints = new CaeGlobals.OrderedDictionary<string, FeReferencePoint>("", rpd, sc);
                        }
                        else if (entry.Value is CaeGlobals.OrderedDictionary<string, FeReferencePoint> rpod) _referencePoints = rpod;
                        else if (entry.Value == null) _referencePoints = null;
                        else throw new NotSupportedException();
                        break;
                    case "_coordinateSystems":
                        _coordinateSystems = (CaeGlobals.OrderedDictionary<string, CoordinateSystem>)entry.Value; break;
                    case "_maxNodeId":
                        _maxNodeId = (int)entry.Value; break;
                    case "_maxElementId":
                        _maxElementId = (int)entry.Value; break;
                    case "_boundingBox":
                        _boundingBox = (BoundingBox)entry.Value; break;
                    // Compatibility for version v0.9.0
                    case "_manifoldGeometry":
                        break;
                    default:
                        throw new NotSupportedException();
                }
            }
            // Compatibility for version v1.4.1
            if (_meshSetupItems == null) _meshSetupItems =
                    new CaeGlobals.OrderedDictionary<string, MeshSetupItem>("Mesh Setup Items", sc);
            meshingParameters.OnDeserialization(null);
            meshRefinements.OnDeserialization(null);
            foreach (var entry in meshingParameters) _meshSetupItems.Add(entry.Key, entry.Value);
            foreach (var entry in meshRefinements) _meshSetupItems.Add(entry.Key, entry.Value);
            // Compatibility for version v.2.1.0
            if (_coordinateSystems == null)
                _coordinateSystems = new CaeGlobals.OrderedDictionary<string, CoordinateSystem>("Coordinate Systems", sc);
            // Compatibility for version v.2.4.4
            _meshSetupItems.OnDeserialization(null);
            foreach (var entry in _meshSetupItems.ToArray())
            {
                if (entry.Value is FeMeshRefinement mr)
                {
                    _meshSetupItems[entry.Key] = new LocalMeshSize(mr);
                }
            }
        }
    }
}
