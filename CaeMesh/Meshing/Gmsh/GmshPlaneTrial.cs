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
using System.Runtime.InteropServices;

namespace CaeMesh
{
    /// <summary>
    /// Thin-wall matching starts with the original spacing and restores it when none of the trials is better.
    /// Keep one planar cleanup for this sweep attempt. The final mesh must still pass all the checks in space.
    /// </summary>
    internal class GmshPlaneTrial
    {
        // Variables                                                                                                                
        private int _surfaceId;
        private double[][] _points;
        private int[][] _elements;
        private bool[] _fixedNodes;
        private List<double[]> _mirrorLines;
        private QuadCleanupResult _result;


        // Methods                                                                                                                  
        public QuadCleanupResult Clean(int surfaceId, double[][] points, int[][] elements, bool[] fixedNodes,
                                       List<double[]> mirrorLines)
        {
            if (_result != null && _surfaceId == surfaceId && _points.Length == points.Length &&
                _elements.Length == elements.Length && _fixedNodes.AsSpan().SequenceEqual(fixedNodes) &&
                SameCoordinates(_points, points) && SameCoordinates(_mirrorLines, mirrorLines))
            {
                bool same = true;
                for (int i = 0; i < elements.Length && same; i++)
                    same = _elements[i].AsSpan().SequenceEqual(elements[i]);
                if (same) return _result;
            }
            QuadCleanupResult result = QuadCleanup.CleanWithRegions(points, null, 0, null, elements, fixedNodes, mirrorLines);
            // The input arrays are local to MeshFace. QuadCleanup works on its own copies.
            if (_result == null)
            {
                _surfaceId = surfaceId;
                _points = points;
                _elements = elements;
                _fixedNodes = fixedNodes;
                _mirrorLines = mirrorLines;
                _result = result;
            }
            return result;
        }
        private static bool SameCoordinates(IList<double[]> a, IList<double[]> b)
        {
            if (a.Count != b.Count) return false;
            for (int i = 0; i < a.Count; i++)
            {
                if (!MemoryMarshal.AsBytes(a[i].AsSpan()).SequenceEqual(MemoryMarshal.AsBytes(b[i].AsSpan()))) return false;
            }
            return true;
        }
    }
}
