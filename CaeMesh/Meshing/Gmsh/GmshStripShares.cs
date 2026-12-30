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
    /// Gives the straight edges that face each other across strips narrower than an element is long the same planned nodes. Each
    /// of them is planned for the holes and the cuts of the face on its other side: nodes shifted by a part of an element shear
    /// the elements of such a strip, while they turn the lines across the wide faces beside it only a little.
    /// </summary>
    internal static class GmshStripShares
    {
        // Variables                                                                                                    
        private const double MaxWidthShare = 1;


        // Methods                                                                                                      
        /// <summary>
        /// Gives all edges that such strips connect the mean of the planned shares of these, from the first vertex of each on.
        /// The strips are the faces of four sides.
        /// </summary>
        public static void Join(Dictionary<int, double[]> edgeShares, IEnumerable<TransfiniteFace> faces,
                                Dictionary<int, int> edgeCounts)
        {
            if (edgeShares.Count == 0) return;
            // The edges connected with an edge, and whether they run against the first one of them
            Dictionary<int, Dictionary<int, bool>> groups = new Dictionary<int, Dictionary<int, bool>>();
            foreach (TransfiniteFace face in faces.Where(face => face.NumberOfSides == 4).OrderBy(face => face.FaceId))
            {
                for (int s = 0; s < 2; s++)
                {
                    if (face.SideEdgeIds[s].Length != 1 || face.SideEdgeIds[s + 2].Length != 1) continue;
                    int edgeId = Math.Abs(face.SideEdgeIds[s][0]);
                    int oppositeId = Math.Abs(face.SideEdgeIds[s + 2][0]);
                    if (!edgeCounts.TryGetValue(edgeId, out int count) ||
                        !edgeCounts.TryGetValue(oppositeId, out int oppositeCount) ||
                        count != oppositeCount || !IsNarrow(edgeId, oppositeId, count, out bool isReversed)) continue;
                    Dictionary<int, bool> group = GetGroup(edgeId);
                    Dictionary<int, bool> other = GetGroup(oppositeId);
                    if (group == other) continue;
                    bool isTurned = group[edgeId] ^ other[oppositeId] ^ isReversed;
                    foreach (var entry in other)
                    {
                        group.Add(entry.Key, entry.Value ^ isTurned);
                        groups[entry.Key] = group;
                    }
                }
            }
            foreach (var group in groups.Values.Distinct().ToArray())
            {
                double[][] shares = group.Where(entry => edgeShares.ContainsKey(entry.Key))
                                         .Select(entry => Turn(edgeShares[entry.Key], entry.Value)).ToArray();
                if (shares.Length == 0 || shares.Any(own => own.Length != shares[0].Length)) continue;
                double[] mean = Enumerable.Range(0, shares[0].Length).Select(k => shares.Average(own => own[k])).ToArray();
                foreach (var entry in group) edgeShares[entry.Key] = Turn(mean, entry.Value);
            }
            //
            Dictionary<int, bool> GetGroup(int edgeId)
            {
                if (!groups.TryGetValue(edgeId, out var group))
                    groups.Add(edgeId, group = new Dictionary<int, bool> { { edgeId, false } });
                return group;
            }
        }
        private static bool IsNarrow(int edgeId, int oppositeId, int count, out bool isReversed)
        {
            isReversed = false;
            if (Gmsh.Model.GetType(1, edgeId) != "Line" || Gmsh.Model.GetType(1, oppositeId) != "Line") return false;
            double[][] ends = GetEnds(edgeId);
            double[][] opposite = GetEnds(oppositeId);
            isReversed = GetDistance(ends[0], opposite[1]) < GetDistance(ends[0], opposite[0]);
            if (isReversed) Array.Reverse(opposite);
            double width = Math.Min(GetDistance(ends[0], opposite[0]), GetDistance(ends[1], opposite[1]));
            return width < MaxWidthShare * GmshHoleGrading.GetLength(edgeId) / count;
        }
        private static double[] Turn(double[] shares, bool isReversed)
        {
            return isReversed ? shares.Reverse().Select(share => 1 - share).ToArray() : shares;
        }
        private static double[][] GetEnds(int edgeId)
        {
            Gmsh.Model.GetAdjacencies(1, edgeId, out _, out int[] ends);
            return ends.Select(id =>
            {
                Gmsh.Model.GetValue(0, id, new double[0], out double[] point);
                return point;
            }).ToArray();
        }
        private static double GetDistance(double[] a, double[] b)
        {
            return Math.Sqrt(a.Zip(b, (x, y) => (x - y) * (x - y)).Sum());
        }
    }
}
