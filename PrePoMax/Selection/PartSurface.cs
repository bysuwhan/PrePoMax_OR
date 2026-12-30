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
using System.Collections.Generic;

namespace PrePoMax
{
    /// <summary>
    /// The surface triangles of a part without the offset of an exploded view.
    /// </summary>
    public class PartSurface
    {
        // Corner order of the linear pieces of a parabolic triangle and of a parabolic quadrilateral
        private static readonly int[][] _parabolicTriangle = new int[][] { new int[] { 0, 3, 5 }, new int[] { 3, 1, 4 },
                                                                           new int[] { 5, 4, 2 }, new int[] { 3, 4, 5 } };
        private static readonly int[][] _parabolicQuad = new int[][] { new int[] { 0, 4, 7 }, new int[] { 4, 1, 5 },
                                                                       new int[] { 5, 2, 6 }, new int[] { 6, 3, 7 },
                                                                       new int[] { 4, 5, 6 }, new int[] { 4, 6, 7 } };


        // Variables                                                                                                                
        private readonly FeMesh _mesh;
        private readonly BasePart _part;
        private readonly BoundingBox _box;
        private double[][] _triangles;      // nine coordinates each
        private int[] _triangleCellIds;     // the visualization cell of a triangle


        // Properties                                                                                                               
        public BoundingBox Box { get { return _box; } }
        public bool IsEmpty { get { return _part.Visualization.Cells.Length == 0; } }


        // Constructors                                                                                                             
        public PartSurface(FeMesh mesh, BasePart part)
        {
            _mesh = mesh;
            _part = part;
            _box = new BoundingBox();
            //
            foreach (var cell in part.Visualization.Cells)
            {
                foreach (var nodeId in cell) _box.IncludeCoor(GetCoor(nodeId));
            }
        }


        // Methods                                                                                                                  
        private double[] GetCoor(int nodeId)
        {
            double[] coor = _mesh.Nodes[nodeId].Coor;
            double[] offset = _part.Offset;
            if (offset == null) return coor;
            return new double[] { coor[0] - offset[0], coor[1] - offset[1], coor[2] - offset[2] };
        }
        private void PrepareTriangles()
        {
            if (_triangles != null) return;
            //
            int[][] cells = _part.Visualization.Cells;
            List<double[]> triangles = new List<double[]>(2 * cells.Length);
            List<int> cellIds = new List<int>(2 * cells.Length);
            for (int i = 0; i < cells.Length; i++)
            {
                foreach (var corners in GetTriangleCorners(cells[i].Length))
                {
                    double[] triangle = new double[9];
                    for (int j = 0; j < 3; j++) GetCoor(cells[i][corners[j]]).CopyTo(triangle, 3 * j);
                    triangles.Add(triangle);
                    cellIds.Add(i);
                }
            }
            _triangles = triangles.ToArray();
            _triangleCellIds = cellIds.ToArray();
        }
        private int[][] GetTriangleCorners(int numOfNodes)
        {
            // The cells of a wire part are lines
            if (numOfNodes == 2) return new int[][] { new int[] { 0, 1, 1 } };
            if (numOfNodes == 3 && _part.PartType == PartType.Wire)
                return new int[][] { new int[] { 0, 1, 1 }, new int[] { 1, 2, 2 } };
            if (numOfNodes == 3) return new int[][] { new int[] { 0, 1, 2 } };
            if (numOfNodes == 4) return new int[][] { new int[] { 0, 1, 2 }, new int[] { 0, 2, 3 } };
            if (numOfNodes == 6) return _parabolicTriangle;
            if (numOfNodes == 8) return _parabolicQuad;
            throw new NotSupportedException();
        }
        public double GetBoxDistance(double[] point)
        {
            double dx = Math.Max(0, Math.Max(_box.MinX - point[0], point[0] - _box.MaxX));
            double dy = Math.Max(0, Math.Max(_box.MinY - point[1], point[1] - _box.MaxY));
            double dz = Math.Max(0, Math.Max(_box.MinZ - point[2], point[2] - _box.MaxZ));
            return Math.Sqrt(dx * dx + dy * dy + dz * dz);
        }
        // Stops at the first triangle within the tolerance
        public double GetDistance(double[] point, double tolerance, out double[] closestTriangle)
        {
            PrepareTriangles();
            //
            double minDistance = double.MaxValue;
            closestTriangle = null;
            foreach (var triangle in _triangles)
            {
                if (GetLowerBound(point, triangle) >= minDistance) continue;
                //
                double distance = GetTriangleDistance(point, triangle);
                if (distance >= minDistance) continue;
                //
                minDistance = distance;
                closestTriangle = triangle;
                if (distance <= tolerance) break;
            }
            return minDistance;
        }
        // How far a chord of another mesh of the same curved surface can be from the surface beside the point
        public double GetChordHeight(double[] point, double distance, double tolerance, double maxChordHeightFactor)
        {
            double chordHeight = 0;
            int[] faceIds = GetFaceIdsOfCells();
            for (int i = 0; i < _triangles.Length; i++)
            {
                double[] triangle = _triangles[i];
                if (GetLowerBound(point, triangle) > distance + tolerance) continue;
                if (GetTriangleDistance(point, triangle) > distance + tolerance) continue;
                //
                // The chord height is at most this part of the side, so a point far off needs no radius
                double side = GetLongestSide(triangle);
                if (distance > tolerance + 2 * Math.Sqrt(maxChordHeightFactor) * side) continue;
                double radius = GetRadius(i, faceIds, 3 * side);
                chordHeight = Math.Max(chordHeight, Math.Min(4 * side * side / radius, maxChordHeightFactor * radius));
            }
            return chordHeight;
        }
        // The smallest radius between a triangle and its neighbours on the same face
        private double GetRadius(int triangleId, int[] faceIds, double searchDistance)
        {
            double radius = double.MaxValue;
            double[] normal = GetNormal(_triangles[triangleId]);
            double[] center = GetCenter(_triangles[triangleId]);
            if (normal == null) return radius;
            //
            for (int i = 0; i < _triangles.Length; i++)
            {
                if (faceIds[_triangleCellIds[i]] != faceIds[_triangleCellIds[triangleId]]) continue;
                double[] d = Subtract(GetCenter(_triangles[i]), center);
                if (Dot(d, d) > searchDistance * searchDistance) continue;
                double[] otherNormal = GetNormal(_triangles[i]);
                if (otherNormal == null) continue;
                //
                double[] dn = Subtract(otherNormal, normal);
                double dn2 = Dot(dn, dn);
                if (dn2 > 1E-4) radius = Math.Min(radius, Math.Abs(Dot(d, dn)) / dn2);
            }
            return radius;
        }
        private int[] GetFaceIdsOfCells()
        {
            int[] faceIds = new int[_part.Visualization.Cells.Length];
            int[][] cellIdsByFace = _part.Visualization.CellIdsByFace;
            if (cellIdsByFace == null) return faceIds;
            //
            for (int i = 0; i < cellIdsByFace.Length; i++)
            {
                foreach (var cellId in cellIdsByFace[i]) faceIds[cellId] = i;
            }
            return faceIds;
        }
        public double GetEdgeDistance(double[] point)
        {
            double minDistance = double.MaxValue;
            if (_part.Visualization.EdgeCells == null) return minDistance;
            //
            foreach (var cell in _part.Visualization.EdgeCells)
            {
                for (int i = 0; i < cell.Length - 1; i++)
                {
                    double[] closest = GetClosestPointOnLine(point, GetCoor(cell[i]), GetCoor(cell[i + 1]));
                    minDistance = Math.Min(minDistance, Distance(point, closest));
                }
            }
            return minDistance;
        }
        public double[] GetClosestNodePoint(double[] point)
        {
            double minDistance = double.MaxValue;
            double[] closest = null;
            foreach (var cell in _part.Visualization.Cells)
            {
                foreach (var nodeId in cell)
                {
                    double[] coor = GetCoor(nodeId);
                    double distance = Distance(point, coor);
                    if (distance >= minDistance) continue;
                    minDistance = distance;
                    closest = coor;
                }
            }
            return closest;
        }
        public double GetVertexDistance(double[] point)
        {
            double minDistance = double.MaxValue;
            if (_part.Visualization.VertexNodeIds == null) return minDistance;
            //
            foreach (var nodeId in _part.Visualization.VertexNodeIds)
                minDistance = Math.Min(minDistance, Distance(point, GetCoor(nodeId)));
            return minDistance;
        }
        // Triangle
        public static double GetLongestSide(double[] triangle)
        {
            double maxLength = 0;
            for (int i = 0; i < 3; i++)
                maxLength = Math.Max(maxLength, Distance(GetCorner(triangle, i), GetCorner(triangle, (i + 1) % 3)));
            return maxLength;
        }
        private static double GetLowerBound(double[] point, double[] triangle)
        {
            double bound = 0;
            for (int i = 0; i < 3; i++)
            {
                double min = Math.Min(triangle[i], Math.Min(triangle[i + 3], triangle[i + 6]));
                double max = Math.Max(triangle[i], Math.Max(triangle[i + 3], triangle[i + 6]));
                bound = Math.Max(bound, Math.Max(min - point[i], point[i] - max));
            }
            return bound;
        }
        private static double GetTriangleDistance(double[] point, double[] triangle)
        {
            double[] a = GetCorner(triangle, 0);
            double[] b = GetCorner(triangle, 1);
            double[] c = GetCorner(triangle, 2);
            double[] ab = Subtract(b, a);
            double[] ac = Subtract(c, a);
            double[] ap = Subtract(point, a);
            double[] n = Cross(ab, ac);
            double n2 = Dot(n, n);
            if (n2 > 0)
            {
                double v = Dot(Cross(ap, ac), n) / n2;
                double w = Dot(Cross(ab, ap), n) / n2;
                if (v >= 0 && w >= 0 && v + w <= 1) return Math.Abs(Dot(ap, n)) / Math.Sqrt(n2);
            }
            return Math.Min(Distance(point, GetClosestPointOnLine(point, a, b)),
                            Math.Min(Distance(point, GetClosestPointOnLine(point, b, c)),
                                     Distance(point, GetClosestPointOnLine(point, c, a))));
        }
        private static double[] GetClosestPointOnLine(double[] point, double[] start, double[] end)
        {
            double[] d = Subtract(end, start);
            double length2 = Dot(d, d);
            double t = length2 > 0 ? Math.Max(0, Math.Min(1, Dot(Subtract(point, start), d) / length2)) : 0;
            return new double[] { start[0] + t * d[0], start[1] + t * d[1], start[2] + t * d[2] };
        }
        public static double[] GetNormal(double[] triangle)
        {
            double[] a = GetCorner(triangle, 0);
            double[] n = Cross(Subtract(GetCorner(triangle, 1), a), Subtract(GetCorner(triangle, 2), a));
            double length = Math.Sqrt(Dot(n, n));
            return length > 0 ? new double[] { n[0] / length, n[1] / length, n[2] / length } : null;
        }
        private static double[] GetCenter(double[] triangle)
        {
            double[] center = new double[3];
            for (int i = 0; i < 3; i++) center[i] = (triangle[i] + triangle[i + 3] + triangle[i + 6]) / 3;
            return center;
        }
        private static double[] GetCorner(double[] triangle, int cornerId)
        {
            return new double[] { triangle[3 * cornerId], triangle[3 * cornerId + 1], triangle[3 * cornerId + 2] };
        }
        private static double[] Subtract(double[] a, double[] b)
        {
            return new double[] { a[0] - b[0], a[1] - b[1], a[2] - b[2] };
        }
        private static double[] Cross(double[] a, double[] b)
        {
            return new double[] { a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0] };
        }
        private static double Dot(double[] a, double[] b)
        {
            return a[0] * b[0] + a[1] * b[1] + a[2] * b[2];
        }
        private static double Distance(double[] a, double[] b)
        {
            double[] d = Subtract(a, b);
            return Math.Sqrt(Dot(d, d));
        }
    }
}
