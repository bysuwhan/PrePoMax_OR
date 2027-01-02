// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

using CaeGlobals;
using System;
using System.Collections.Generic;
using System.Linq;

namespace CaeMesh
{
    /// <summary>
    /// The outline of a selected vertex, edge, face or part that was deleted from the geometry.
    /// </summary>
    [PmxType(2173)]
    public class MissingReference
    {
        // Variables                                                                                                                
        [PmxKey(0)] private string _partName;
        [PmxKey(1)] private int _geometryId;
        [PmxKey(2)] private PartExchangeData _faces;
        [PmxKey(3)] private PartExchangeData _edges;


        // Properties                                                                                                               
        public string PartName { get { return _partName; } }
        public int GeometryId { get { return _geometryId; } }
        public PartExchangeData Faces { get { return _faces; } }
        public PartExchangeData Edges { get { return _edges; } }


        // Constructors                                                                                                             
        public MissingReference(string partName, int geometryId, PartExchangeData faces, PartExchangeData edges)
        {
            _partName = partName;
            _geometryId = geometryId;
            _faces = faces;
            _edges = edges;
        }


        // Methods                                                                                                                  
        public static PartExchangeData MergeGeometry(IEnumerable<PartExchangeData> geometries)
        {
            List<double[]> coor = new List<double[]>();
            List<int[]> cells = new List<int[]>();
            List<int> types = new List<int>();
            foreach (var geometry in geometries)
            {
                if (geometry == null) continue;
                //
                int firstNodeId = coor.Count;
                coor.AddRange(geometry.Nodes.Coor.Select(nodeCoor => nodeCoor.ToArray()));
                cells.AddRange(geometry.Cells.CellNodeIds.Select(cell => cell.Select(id => id + firstNodeId).ToArray()));
                types.AddRange(geometry.Cells.Types);
            }
            if (cells.Count == 0) return null;
            //
            PartExchangeData merged = new PartExchangeData();
            merged.Nodes.Ids = Enumerable.Range(0, coor.Count).ToArray();
            merged.Nodes.Coor = coor.ToArray();
            merged.Cells.Ids = Enumerable.Range(0, cells.Count).ToArray();
            merged.Cells.CellNodeIds = cells.ToArray();
            merged.Cells.Types = types.ToArray();
            return merged;
        }
    }
}
