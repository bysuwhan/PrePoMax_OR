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
    /// Lets the mesh lines run straight across the strips between the sources of a sweep, such as the bends between a plate and
    /// its flanges. The edges on both sides of a strip are planned for the holes and the cuts of the faces beyond them: nodes
    /// that lie at other places on the two sides shear the elements of the strip, while the same places turn the lines
    /// across the wider faces beside it only a little.
    /// </summary>
    internal static class GmshStripShares
    {
        // Variables                                                                                                               
        private const double MaxWidthShare = 0.5;
        private const double MaxSizeRatio = 2;
        private const double SameStationShare = 0.5;
        private const double MinRoomOfTwo = 1.5;


        // Methods                                                                                                                 
        /// <summary>
        /// The straight edges connected by faces of four sides that are at most half as wide as these edges are long, and
        /// whether each runs against the first one of its group.
        /// </summary>
        public static List<Dictionary<int, bool>> GetGroups(IEnumerable<TransfiniteFace> faces)
        {
            Dictionary<int, Dictionary<int, bool>> groups = new Dictionary<int, Dictionary<int, bool>>();
            foreach (TransfiniteFace face in faces.Where(face => face.NumberOfSides == 4).OrderBy(face => face.FaceId))
            {
                for (int s = 0; s < 2; s++)
                {
                    if (face.SideEdgeIds[s].Length != 1 || face.SideEdgeIds[s + 2].Length != 1) continue;
                    int edgeId = Math.Abs(face.SideEdgeIds[s][0]);
                    int oppositeId = Math.Abs(face.SideEdgeIds[s + 2][0]);
                    if (!IsNarrow(edgeId, oppositeId, out bool isReversed)) continue;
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
            return groups.Values.Distinct().ToList();
            //
            Dictionary<int, bool> GetGroup(int edgeId)
            {
                if (!groups.TryGetValue(edgeId, out var group))
                    groups.Add(edgeId, group = new Dictionary<int, bool> { { edgeId, false } });
                return group;
            }
        }
        /// <summary>
        /// Asks for numbers of elements that let the cuts on the two sides of a strip end at the places they are planned at
        /// with straight lines across it: the pieces of the edges between a cut on one side and the nearest ones on the other
        /// carry the elements the targets of the other side have room for there. The pieces run from the first vertex of an edge
        /// on.
        /// </summary>
        public static void AddCountRows(IntervalProblem problem, string name, List<Dictionary<int, bool>> groups,
                                        List<(int EdgeId, (int VariableId, double Share)[] Pieces)> splitEdges)
        {
            foreach (var group in groups)
            {
                var sides = splitEdges.Where(edge => group.ContainsKey(edge.EdgeId))
                                      .Select(edge => group[edge.EdgeId] ? edge.Pieces.Reverse().ToArray() : edge.Pieces).ToArray();
                foreach (var side in sides)
                {
                    foreach (var other in sides.Where(other => other != side)) AddRows(side, other);
                }
            }
            //
            void AddRows((int VariableId, double Share)[] side, (int VariableId, double Share)[] other)
            {
                double end = 0;
                for (int i = 0; i < side.Length - 1; i++)
                {
                    end += side[i].Share;
                    int[] before = side.Take(i + 1).Select(piece => piece.VariableId).ToArray();
                    int j = 0;
                    double start = 0;
                    while (j < other.Length - 1 && start + other[j].Share <= end) start += other[j++].Share;
                    double size = GetSize(other[j]);
                    double toStart = (end - start) / size;
                    double toEnd = (start + other[j].Share - end) / size;
                    int[] otherBefore = other.Take(j).Select(piece => piece.VariableId).ToArray();
                    int[] otherAfter = other.Take(j + 1).Select(piece => piece.VariableId).ToArray();
                    if (toStart < SameStationShare && j > 0)
                        problem.AddEqualSums(name, IntervalRowTierEnum.Preferred, before, otherBefore);
                    else if (toEnd < SameStationShare && j < other.Length - 1)
                        problem.AddEqualSums(name, IntervalRowTierEnum.Preferred, before, otherAfter);
                    else
                    {
                        if (j > 0)
                            problem.AddAtLeastDifference(name, IntervalRowTierEnum.Preferred, before, otherBefore,
                                                         GetNumOfElements(toStart * size, side[i], other[j]));
                        if (j < other.Length - 1)
                            problem.AddAtLeastDifference(name, IntervalRowTierEnum.Preferred, otherAfter, before,
                                                         GetNumOfElements(toEnd * size, side[i + 1], other[j]));
                    }
                }
            }
            double GetSize((int VariableId, double Share) piece)
            {
                return piece.Share / problem.EdgeIdTarget[piece.VariableId];
            }
            // One element does not fill the room of nearly two, the plans could not join over it (MaxSizeRatio)
            int GetNumOfElements(double share, (int VariableId, double Share) own, (int VariableId, double Share) opposite)
            {
                double ownRoom = share / GetSize(own);
                double room = share / GetSize(opposite);
                return Math.Max(0.5 * (ownRoom + room) < MinRoomOfTwo ? 1 : 2, (int)room);
            }
        }
        /// <summary>
        /// Gives all edges of each group the nodes their plans can share (GmshEdgePlan.Join). Returns the shares of these edges
        /// from the first vertex of each on; a group whose plans cannot agree has none.
        /// </summary>
        public static Dictionary<int, double[]> Join(List<GmshEdgePlan> plans, List<Dictionary<int, bool>> groups)
        {
            Dictionary<int, double[]> edgeShares = new Dictionary<int, double[]>();
            foreach (var group in groups)
            {
                GmshEdgePlan[] own = plans.Where(plan => group.ContainsKey(plan.EdgeId))
                                          .Select(plan => group[plan.EdgeId] ? plan.Turn() : plan).ToArray();
                double[] shares = own.Length > 0 ? GmshEdgePlan.Join(own, MaxSizeRatio) : null;
                if (shares == null) continue;
                foreach (var entry in group) edgeShares[entry.Key] = entry.Value ? GmshEdgePlan.Turn(shares) : shares;
            }
            return edgeShares;
        }
        private static bool IsNarrow(int edgeId, int oppositeId, out bool isReversed)
        {
            isReversed = false;
            if (Gmsh.Model.GetType(1, edgeId) != "Line" || Gmsh.Model.GetType(1, oppositeId) != "Line") return false;
            double[][] ends = GetEnds(edgeId);
            double[][] opposite = GetEnds(oppositeId);
            isReversed = GetDistance(ends[0], opposite[1]) < GetDistance(ends[0], opposite[0]);
            if (isReversed) Array.Reverse(opposite);
            double width = Math.Max(GetDistance(ends[0], opposite[0]), GetDistance(ends[1], opposite[1]));
            return width < MaxWidthShare * Math.Min(GetDistance(ends[0], ends[1]), GetDistance(opposite[0], opposite[1]));
        }
        public static double[][] GetEnds(int edgeId)
        {
            Gmsh.Model.GetAdjacencies(1, edgeId, out _, out int[] ends);
            return ends.Select(id =>
            {
                Gmsh.Model.GetValue(0, id, new double[0], out double[] point);
                return point;
            }).ToArray();
        }
        public static double GetDistance(double[] a, double[] b)
        {
            return Math.Sqrt(a.Zip(b, (x, y) => (x - y) * (x - y)).Sum());
        }
    }
}
