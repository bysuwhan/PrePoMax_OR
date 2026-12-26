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

namespace CaeMesh
{
    /// <summary>
    /// Grades the mesh of a surface by the run of its lines and the evenness of its element sizes, which the corners of the
    /// elements do not show. An element is graded 1 / (1 + kink^2 + jump^2 + size^2 + taper^2): kink is the turn of a mesh
    /// line at one of its nodes against its turn at the nodes before and after, in shares of KinkLimit, so that a line that
    /// bends evenly is smooth, and so is one that turns as the edge beside it; jump the length of the element against that of
    /// a neighbour across their common side, size its size against those within two rings and taper one of its sides against
    /// the opposite one, at half the weight, all as logarithms to the base two. The grade of the mesh is the mean one of its
    /// elements.
    /// </summary>
    public class QuadLineGrade
    {
        // Variables                                                                                                                
        private const double KinkLimit = Math.PI / 6;
        private const double TaperWeight = 0.5;
        private readonly double[][] _xyz;
        private readonly double[][] _normals;
        private readonly int[][] _elements;
        private readonly QuadMeshLines _lines;


        // Properties                                                                                                               
        public double Mean { get; private set; }
        public double[] Kinks { get; private set; }
        public double[] Jumps { get; private set; }
        public double[] Grades { get; private set; }


        // Constructors                                                                                                             
        public QuadLineGrade(double[][] xyz, double[][] normals, int[][] elements)
        {
            _xyz = xyz;
            _normals = normals;
            _elements = elements;
            _lines = new QuadMeshLines(xyz.Length, elements);
            SetKinks();
            SetJumps();
            SetGrades();
        }


        // Methods                                                                                                                  
        private void SetKinks()
        {
            double[] turns = new double[2 * _xyz.Length];
            for (int node = 0; node < _xyz.Length; node++)
            {
                int[] ring = _lines.Rings[node];
                if (ring == null) continue;
                for (int k = 0; k < 2; k++) turns[2 * node + k] = GetTurn(ring[k], node, ring[k + 2]);
            }
            double[] nodeKinks = new double[_xyz.Length];
            for (int node = 0; node < _xyz.Length; node++)
            {
                int[] ring = _lines.Rings[node];
                if (ring == null) continue;
                for (int k = 0; k < 2; k++)
                {
                    double turn = turns[2 * node + k];
                    double sum = 0;
                    int count = 0;
                    for (int side = 0; side < 2; side++)
                    {
                        int next = ring[k + 2 * side];
                        int[] nextRing = _lines.Rings[next];
                        if (nextRing == null) continue;
                        // The line enters the node before from its far side and the node after from this one
                        int place = Array.IndexOf(nextRing, node);
                        bool along = side == 1 ? place < 2 : place >= 2;
                        sum += (along ? 1 : -1) * turns[2 * next + place % 2];
                        count++;
                    }
                    double kink = Math.Abs(turn - (count > 0 ? sum / count : 0));
                    foreach (double edgeTurn in GetEdgeTurns(node, ring, k)) kink = Math.Min(kink, Math.Abs(turn - edgeTurn));
                    nodeKinks[node] = Math.Max(nodeKinks[node], kink);
                }
            }
            Kinks = _elements.Select(element => element.Max(node => nodeKinks[node])).ToArray();
        }
        private IEnumerable<double> GetEdgeTurns(int node, int[] ring, int k)
        {
            for (int side = 1; side < 4; side += 2)
            {
                int beside = ring[(k + side) % 4];
                int[] edge = _lines.EdgeNeighbours[beside];
                if (edge == null) continue;
                // The fourth node of the quad between the line and the edge, on the way the line comes from
                int before = _lines.GetFourthNode(ring[k], node, beside);
                if (before == edge[0]) yield return GetTurn(edge[0], beside, edge[1]);
                else if (before == edge[1]) yield return GetTurn(edge[1], beside, edge[0]);
            }
        }
        private double GetTurn(int before, int node, int after)
        {
            double[] n = _normals[node];
            if (n == null) return 0;
            double[] p = _xyz[node];
            double[] u = new double[3];
            double[] v = new double[3];
            double un = 0;
            double vn = 0;
            for (int d = 0; d < 3; d++)
            {
                u[d] = p[d] - _xyz[before][d];
                v[d] = _xyz[after][d] - p[d];
                un += u[d] * n[d];
                vn += v[d] * n[d];
            }
            double dot = 0;
            for (int d = 0; d < 3; d++)
            {
                u[d] -= un * n[d];
                v[d] -= vn * n[d];
                dot += u[d] * v[d];
            }
            double cross = n[0] * (u[1] * v[2] - u[2] * v[1]) + n[1] * (u[2] * v[0] - u[0] * v[2]) +
                           n[2] * (u[0] * v[1] - u[1] * v[0]);
            return Math.Atan2(cross, dot);
        }
        private void SetJumps()
        {
            Jumps = Enumerable.Repeat(1.0, _elements.Length).ToArray();
            for (int e = 0; e < _elements.Length; e++)
            {
                if (_elements[e].Length != 4) continue;
                for (int side = 0; side < 4; side++)
                {
                    int other = _lines.GetNeighbour(e, side, out int otherSide);
                    if (other <= e || _elements[other].Length != 4) continue;
                    double a = GetLengthAcross(_elements[e], side);
                    double b = GetLengthAcross(_elements[other], otherSide);
                    double jump = Math.Max(a, b) / Math.Min(a, b);
                    Jumps[e] = Math.Max(Jumps[e], jump);
                    Jumps[other] = Math.Max(Jumps[other], jump);
                }
            }
        }
        /// <summary>
        /// The distance from the middle of the side of the quad to the middle of the opposite one.
        /// </summary>
        private double GetLengthAcross(int[] quad, int side)
        {
            double sum = 0;
            for (int d = 0; d < 3; d++)
            {
                double across = 0.5 * (_xyz[quad[side]][d] + _xyz[quad[(side + 1) % 4]][d] - _xyz[quad[(side + 2) % 4]][d] -
                                       _xyz[quad[(side + 3) % 4]][d]);
                sum += across * across;
            }
            return Math.Sqrt(sum);
        }
        private void SetGrades()
        {
            double[] sizes = _elements.Select(GetSize).ToArray();
            Grades = new double[_elements.Length];
            HashSet<int> around = new HashSet<int>();
            for (int e = 0; e < _elements.Length; e++)
            {
                around.Clear();
                foreach (int node in _elements[e])
                {
                    foreach (int near in _lines.NodeElements[node])
                        foreach (int other in _elements[near]) around.UnionWith(_lines.NodeElements[other]);
                }
                double[] sizesAround = around.Select(other => sizes[other]).ToArray();
                Array.Sort(sizesAround);
                double median = 0.5 * (sizesAround[(sizesAround.Length - 1) / 2] + sizesAround[sizesAround.Length / 2]);
                double kink = Kinks[e] / KinkLimit;
                double jump = Math.Log(Jumps[e], 2);
                double size = Math.Log(sizes[e] / median, 2);
                double taper = TaperWeight * Math.Log(GetTaper(_elements[e]), 2);
                double sum = kink * kink + jump * jump + size * size + taper * taper;
                Grades[e] = double.IsNaN(sum) ? 0 : 1 / (1 + sum);
            }
            Mean = Grades.Length > 0 ? Grades.Average() : 1;
        }
        private double GetTaper(int[] element)
        {
            if (element.Length != 4) return 1;
            double taper = 1;
            for (int k = 0; k < 2; k++)
            {
                double a = GetDistance(element[k], element[k + 1]);
                double b = GetDistance(element[k + 2], element[(k + 3) % 4]);
                taper = Math.Max(taper, Math.Max(a, b) / Math.Min(a, b));
            }
            return taper;
        }
        private double GetDistance(int a, int b)
        {
            double x = _xyz[a][0] - _xyz[b][0];
            double y = _xyz[a][1] - _xyz[b][1];
            double z = _xyz[a][2] - _xyz[b][2];
            return Math.Sqrt(x * x + y * y + z * z);
        }
        private double GetSize(int[] element)
        {
            double[] a = _xyz[element[0]];
            double[] b = _xyz[element[1]];
            double[] c = _xyz[element[2]];
            double[] d = _xyz[element[element.Length - 1]];
            double[] u = new double[] { c[0] - a[0], c[1] - a[1], c[2] - a[2] };
            double[] v = new double[] { d[0] - b[0], d[1] - b[1], d[2] - b[2] };
            double x = u[1] * v[2] - u[2] * v[1];
            double y = u[2] * v[0] - u[0] * v[2];
            double z = u[0] * v[1] - u[1] * v[0];
            return Math.Sqrt(0.5 * Math.Sqrt(x * x + y * y + z * z));
        }
    }
}
