// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

using CaeMesh;
using System;
using System.Linq;

namespace PrePoMax
{
    /// <summary>
    /// The numbers of the faces, edges and vertices of a part, which its geometry ids count, and its face areas.
    /// </summary>
    public class PartShape
    {
        private const double _relativeTolerance = 1E-3;


        // Variables                                                                                                                
        private readonly int _numOfEdges;
        private readonly int _numOfVertices;
        private readonly double[] _faceAreas;


        // Properties                                                                                                               
        public string Name { get; private set; }
        public int NumOfFaces { get; private set; }


        // Constructors                                                                                                             
        public PartShape(BasePart part)
        {
            VisualizationData visualization = part.Visualization;
            Name = part.Name;
            NumOfFaces = visualization.FaceCount;
            _numOfEdges = visualization.EdgeCellIdsByEdge == null ? 0 : visualization.EdgeCount;
            _numOfVertices = visualization.VertexNodeIds == null ? 0 : visualization.VertexNodeIds.Length;
            _faceAreas = visualization.FaceAreas == null ? new double[0] : visualization.FaceAreas.OrderBy(x => x).ToArray();
        }


        // Methods                                                                                                                  
        public bool HasSameNumbers(PartShape shape)
        {
            return NumOfFaces == shape.NumOfFaces && _numOfEdges == shape._numOfEdges &&
                   _numOfVertices == shape._numOfVertices;
        }
        public bool IsSame(PartShape shape)
        {
            if (!HasSameNumbers(shape) || _faceAreas.Length != shape._faceAreas.Length || _faceAreas.Length == 0) return false;
            //
            for (int i = 0; i < _faceAreas.Length; i++)
            {
                if (Math.Abs(_faceAreas[i] - shape._faceAreas[i]) > _relativeTolerance * _faceAreas[i]) return false;
            }
            return true;
        }
    }
}
