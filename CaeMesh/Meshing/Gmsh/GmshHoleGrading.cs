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
using GmshCommon;

namespace CaeMesh
{
    /// <summary>
    /// The element sizes beside the round holes of a face: those of the elements of a hole at its rim, growing with the distance
    /// from it. The rows around a hole and the nodes on the straight edges beside it follow them.
    /// </summary>
    internal sealed class GmshHoleGrading
    {
        // Variables                                                                                                                
        private const double MaxRowGrowth = 1.5;
        private const int NumOfSamples = 200;
        private readonly List<(double[] Center, double Radius, double Size)> _holes;


        // Constructors                                                                                                             
        private GmshHoleGrading(IEnumerable<SubmapFace> holes, Func<int, int> getCount)
        {
            _holes = new List<(double[], double, double)>();
            foreach (SubmapFace hole in holes)
            {
                double length = hole.EdgeIds.Sum(GetLength);
                _holes.Add((GetCenter(hole.EdgeIds), length / (2 * Math.PI), length / hole.EdgeIds.Sum(getCount)));
            }
        }
        private GmshHoleGrading(List<(double[] Center, double Radius, double Size)> holes)
        {
            _holes = holes;
        }


        // Methods                                                                                                                  
        /// <summary>
        /// The sizes beside the round holes of the regions of a face, null when it has none.
        /// </summary>
        public static GmshHoleGrading Create(IEnumerable<SubmapFace> regions, Func<int, int> getCount)
        {
            SubmapFace[] holes = regions.Where(region => region.HasHoles).SelectMany(region => region.Holes)
                                        .Where(hole => hole.IsRound).ToArray();
            return holes.Length > 0 ? new GmshHoleGrading(holes, getCount) : null;
        }
        /// <summary>
        /// The sizes beside the holes of a grading, where there is one, and beside points with elements of the given sizes.
        /// </summary>
        public static GmshHoleGrading AddPoints(GmshHoleGrading grading, IEnumerable<(double[] Point, double Size)> points)
        {
            return new GmshHoleGrading((grading?._holes ?? new List<(double[], double, double)>())
                                       .Concat(points.Select(point => (point.Point, 0.0, point.Size))).ToList());
        }
        /// <summary>
        /// The number of rows that fill the distance from a rim, every one higher than the one before it by the same factor from
        /// the starting size on, up to the given size.
        /// </summary>
        public static int GetNumOfRows(double distance, double start, double size, double growth = MaxRowGrowth)
        {
            int count = 0;
            double height = start;
            while (distance > 0.5 * height)
            {
                height = Math.Max(start, Math.Min(growth * height, size));
                distance -= height;
                count++;
            }
            return Math.Max(1, count);
        }
        /// <summary>
        /// The shares of a straight line at which the given number of elements ends, the last one left out: as small beside the
        /// holes as the sizes there and otherwise equal.
        /// </summary>
        public double[] GetShares(double[] start, double[] end, int count)
        {
            double step = GetDistance(start, end) / NumOfSamples;
            double[] sizes = Enumerable.Range(0, NumOfSamples)
                                       .Select(k => GetSize(GetPoint(start, end, (k + 0.5) / NumOfSamples))).ToArray();
            // Too few elements for the sizes are all larger by the same factor
            double factor = Math.Max(1, sizes.Sum(size => step / size) / count);
            double low = 0;
            double high = step * NumOfSamples;
            for (int k = 0; k < 50; k++)
            {
                double limit = 0.5 * (low + high);
                if (sizes.Sum(size => step / Math.Min(factor * size, limit)) > count) low = limit;
                else high = limit;
            }
            double[] sums = new double[NumOfSamples + 1];
            for (int k = 0; k < NumOfSamples; k++) sums[k + 1] = sums[k] + step / Math.Min(factor * sizes[k], high);
            double[] shares = new double[count - 1];
            for (int i = 0, k = 0; i < shares.Length; i++)
            {
                double target = (i + 1) * sums[NumOfSamples] / count;
                while (sums[k + 1] < target) k++;
                shares[i] = (k + (target - sums[k]) / (sums[k + 1] - sums[k])) / NumOfSamples;
            }
            return shares;
        }
        public static double GetLength(int edgeId)
        {
            Gmsh.Model.OCC.GetMass(1, edgeId, out double length);
            return length;
        }
        public static double[] GetCenter(params int[] edgeIds)
        {
            double[] lengths = edgeIds.Select(GetLength).ToArray();
            double[][] centers = edgeIds.Select(id =>
            {
                Gmsh.Model.OCC.GetCenterOfMass(1, id, out double x, out double y, out double z);
                return new[] { x, y, z };
            }).ToArray();
            return Enumerable.Range(0, 3).Select(k => centers.Zip(lengths, (center, length) => length * center[k]).Sum() /
                                                      lengths.Sum()).ToArray();
        }
        public static double[] GetPoint(double[] start, double[] end, double share)
        {
            return start.Zip(end, (a, b) => a + share * (b - a)).ToArray();
        }
        private double GetSize(double[] point)
        {
            return _holes.Min(hole => hole.Size + (MaxRowGrowth - 1) * Math.Max(0, GetDistance(point, hole.Center) - hole.Radius));
        }
        private static double GetDistance(double[] a, double[] b)
        {
            return Math.Sqrt(a.Zip(b, (x, y) => (x - y) * (x - y)).Sum());
        }
    }
}
