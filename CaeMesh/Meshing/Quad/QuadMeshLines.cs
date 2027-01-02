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

namespace CaeMesh
{
    /// <summary>
    /// The continuous lines of a mesh of quads and triangles: the four nodes around every inner node where two of them cross,
    /// and the nodes before and after every node of the rim. All elements go round the same way.
    /// </summary>
    public class QuadMeshLines
    {
        // Variables                                                                                                                
        private readonly int[][] _elements;
        private readonly Dictionary<long, int> _sideElement;


        // Properties                                                                                                               
        public List<int>[] NodeElements { get; }
        /// <summary>
        /// The four nodes around an inner node of four quads in their order, opposite ones on the same line, or null.
        /// </summary>
        public int[][] Rings { get; }
        /// <summary>
        /// The two nodes of the rim beside a node of the rim, null for the others.
        /// </summary>
        public int[][] EdgeNeighbours { get; }


        // Constructors                                                                                                             
        public QuadMeshLines(int numOfNodes, int[][] elements)
        {
            _elements = elements;
            _sideElement = new Dictionary<long, int>(4 * elements.Length, MeshEdgeComparer.Instance);
            NodeElements = new List<int>[numOfNodes];
            for (int i = 0; i < numOfNodes; i++) NodeElements[i] = new List<int>(4);
            for (int e = 0; e < elements.Length; e++)
            {
                int[] element = elements[e];
                for (int k = 0; k < element.Length; k++)
                {
                    NodeElements[element[k]].Add(e);
                    _sideElement[GetKey(element[k], element[(k + 1) % element.Length])] = e;
                }
            }
            EdgeNeighbours = new int[numOfNodes][];
            SetEdgeNeighbours();
            Rings = new int[numOfNodes][];
            for (int i = 0; i < numOfNodes; i++) Rings[i] = GetRing(i);
        }


        // Methods                                                                                                                  
        private static long GetKey(int a, int b)
        {
            return (long)a << 32 | (uint)b;
        }
        private void SetEdgeNeighbours()
        {
            HashSet<int> crossed = new HashSet<int>();
            foreach (int[] element in _elements)
            {
                for (int k = 0; k < element.Length; k++)
                {
                    int a = element[k];
                    int b = element[(k + 1) % element.Length];
                    if (_sideElement.ContainsKey(GetKey(b, a))) continue;
                    // The way round the face: b comes after a
                    if (!TrySet(a, 1, b)) crossed.Add(a);
                    if (!TrySet(b, 0, a)) crossed.Add(b);
                }
            }
            foreach (int node in crossed) EdgeNeighbours[node] = null;
            for (int i = 0; i < EdgeNeighbours.Length; i++)
                if (EdgeNeighbours[i] != null && (EdgeNeighbours[i][0] < 0 || EdgeNeighbours[i][1] < 0)) EdgeNeighbours[i] = null;
        }
        private bool TrySet(int node, int place, int neighbour)
        {
            int[] neighbours = EdgeNeighbours[node] ?? (EdgeNeighbours[node] = new int[] { -1, -1 });
            if (neighbours[place] >= 0) return false;
            neighbours[place] = neighbour;
            return true;
        }
        private int[] GetRing(int node)
        {
            List<int> around = NodeElements[node];
            if (around.Count != 4) return null;
            int[] ring = new int[4];
            int e = around[0];
            for (int k = 0; k < 4; k++)
            {
                int[] quad = _elements[e];
                if (quad.Length != 4) return null;
                int c = Array.IndexOf(quad, node);
                ring[k] = quad[(c + 1) % 4];
                // The next quad starts with the side this one ends with
                if (!_sideElement.TryGetValue(GetKey(node, quad[(c + 3) % 4]), out e)) return null;
            }
            return e == around[0] && ring[0] != ring[2] && ring[1] != ring[3] ? ring : null;
        }
        /// <summary>
        /// The element across the side of the element that starts at the given corner, or -1.
        /// </summary>
        public int GetNeighbour(int e, int side, out int otherSide)
        {
            int[] element = _elements[e];
            int a = element[side];
            int b = element[(side + 1) % element.Length];
            otherSide = -1;
            if (!_sideElement.TryGetValue(GetKey(b, a), out int other)) return -1;
            otherSide = Array.IndexOf(_elements[other], b);
            return other;
        }
        /// <summary>
        /// The node of the quad with sides first - node and node - second that neither of them holds, or -1.
        /// </summary>
        public int GetFourthNode(int first, int node, int second)
        {
            foreach (int e in NodeElements[node])
            {
                int[] element = _elements[e];
                if (element.Length != 4) continue;
                int c = Array.IndexOf(element, node);
                int next = element[(c + 1) % 4];
                int previous = element[(c + 3) % 4];
                if (next == first && previous == second || next == second && previous == first) return element[(c + 2) % 4];
            }
            return -1;
        }
    }
}
