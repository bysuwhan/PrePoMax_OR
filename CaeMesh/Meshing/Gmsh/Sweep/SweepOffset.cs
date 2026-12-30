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

namespace CaeMesh.Sweep
{
    /// <summary>
    /// Lays the inner sweep lines of a block of constant thickness, as of a bent sheet or a prism, straight across it: where
    /// every line on the walls ends at the point of the target nearest to its source node, so does every inner line. An
    /// interpolation between the walls would carry the shift of the lines at a bend into the flat parts beside it.
    /// </summary>
    internal static class SweepOffset
    {
        // Variables                                                                                                                
        private const double MaxMissShare = 0.01;


        // Methods                                                                                                                  
        /// <summary>
        /// Lays the inner lines of the block. Returns where they end on the target surfaces, null when the block has no constant
        /// thickness or a source surface has no single target surface across, the data then being of no use.
        /// </summary>
        public static TargetProjection Lay(SweepMeshData data, SweepBlock block, Dictionary<int, int[]> surfaceIdEdgeIds)
        {
            if (block.ClosesRing) return null;
            double[] fractions = GetLayerFractions(data);
            if (fractions == null) return null;
            Dictionary<int, HashSet<int>> candidateIds = GetTargetCandidates(block, surfaceIdEdgeIds);
            Dictionary<int, int[]> surfaceNodes = GetSurfaceNodes(data);
            if (!surfaceNodes.Keys.All(candidateIds.ContainsKey)) return null;
            // The lines that end at given nodes tell the target surface across every source surface
            int last = data.NumLayers - 1;
            double[][] ends = new double[data.NumNodes][];
            for (int node = 0; node < data.NumNodes; node++)
                if (data.IsBoundaryNode[node]) ends[node] = GetPoint(data, last, node);
            for (int i = 0; i < data.PinnedNodes.Length; i++) ends[data.PinnedNodes[i]] = data.PinnedTargetCoors[i];
            Dictionary<int, int> targetIds = new Dictionary<int, int>();
            foreach (var entry in surfaceNodes)
            {
                int[] given = entry.Value.Where(node => ends[node] != null).ToArray();
                int[] ids = candidateIds[entry.Key].Where(id => EndsAcross(data, id, given, ends)).ToArray();
                if (ids.Length != 1) return null;
                targetIds.Add(entry.Key, ids[0]);
            }
            if (!block.TargetSurfaceIds.IsSubsetOf(targetIds.Values)) return null;
            //
            int[] nodeSurfaceIds = new int[data.NumNodes];
            foreach (var entry in surfaceNodes)
            {
                int targetId = targetIds[entry.Key];
                int[] nodes = entry.Value.Where(node => !data.IsBoundaryNode[node]).ToArray();
                double[][] points = GetClosestPoints(data, targetId, nodes);
                if (points == null) return null;
                for (int k = 0; k < nodes.Length; k++)
                {
                    int node = nodes[k];
                    if (ends[node] == null) ends[node] = points[k];
                    // The surfaces beside an edge inside the source must agree
                    else if (!IsNear(data, node, points[k], ends[node])) return null;
                    nodeSurfaceIds[node] = targetId;
                }
            }
            for (int node = 0; node < data.NumNodes; node++)
            {
                if (data.IsBoundaryNode[node]) continue;
                double[] start = GetPoint(data, 0, node);
                for (int layer = 1; layer <= last; layer++)
                    data.SetCoor(layer, node, start.Zip(ends[node], (a, b) => a + fractions[layer] * (b - a)).ToArray());
            }
            data.BlendPinnedLines();
            return new TargetProjection
            {
                SurfaceIds = data.InteriorNodes.Select(node => nodeSurfaceIds[node]).ToArray(),
                ParametricCoords = GetParameters(data, nodeSurfaceIds),
                SourceTargetIds = targetIds
            };
        }
        /// <summary>
        /// The shares of the lines on the walls at which they cross the layers, null when the lines are not straight or do not
        /// agree.
        /// </summary>
        private static double[] GetLayerFractions(SweepMeshData data)
        {
            int last = data.NumLayers - 1;
            double[] fractions = new double[data.NumLayers];
            fractions[last] = 1;
            if (last == 1) return fractions;
            int[] walls = Enumerable.Range(0, data.NumNodes).Where(node => data.IsBoundaryNode[node]).ToArray();
            for (int layer = 1; layer < last; layer++)
            {
                fractions[layer] = walls.Average(node => GetLength(GetPoint(data, 0, node), GetPoint(data, layer, node)) /
                                                         GetLength(GetPoint(data, 0, node), GetPoint(data, last, node)));
                if (double.IsNaN(fractions[layer])) return null;
                foreach (int node in walls)
                {
                    double[] point = GetPoint(data, 0, node).Zip(GetPoint(data, last, node), (a, b) =>
                                                                 a + fractions[layer] * (b - a)).ToArray();
                    if (!IsNear(data, node, point, GetPoint(data, layer, node))) return null;
                }
            }
            return fractions;
        }
        /// <summary>
        /// The target surfaces every source surface may lie across from: those a wall joins to it, and those on the other side
        /// of an edge carried from the source to the target.
        /// </summary>
        private static Dictionary<int, HashSet<int>> GetTargetCandidates(SweepBlock block, Dictionary<int, int[]> surfaceIdEdgeIds)
        {
            Dictionary<int, HashSet<int>> candidateIds = new Dictionary<int, HashSet<int>>();
            foreach (int wallId in block.WallSurfaceIds)
            {
                if (!surfaceIdEdgeIds.TryGetValue(wallId, out int[] edgeIds))
                    Gmsh.Model.GetAdjacencies(2, wallId, out _, out edgeIds);
                Add(edgeIds, edgeIds);
            }
            if (block.ImprintEdgeCopyIds != null)
            {
                foreach (var entry in block.ImprintEdgeCopyIds) Add(new[] { entry.Value }, new[] { entry.Key });
            }
            return candidateIds;
            //
            void Add(int[] sourceEdgeIds, int[] targetEdgeIds)
            {
                int[] targetIds = GetSurfaces(targetEdgeIds, block.TargetSurfaceIds);
                foreach (int sourceId in GetSurfaces(sourceEdgeIds, block.SourceSurfaceIds))
                {
                    if (!candidateIds.TryGetValue(sourceId, out HashSet<int> ids))
                        candidateIds.Add(sourceId, ids = new HashSet<int>());
                    ids.UnionWith(targetIds);
                }
            }
            int[] GetSurfaces(int[] edgeIds, HashSet<int> surfaceIds)
            {
                return edgeIds.SelectMany(id => { Gmsh.Model.GetAdjacencies(1, Math.Abs(id), out int[] ids, out _); return ids; })
                              .Where(surfaceIds.Contains).Distinct().ToArray();
            }
        }
        private static Dictionary<int, int[]> GetSurfaceNodes(SweepMeshData data)
        {
            return Enumerable.Range(0, data.SourceElements.Length).GroupBy(e => data.SourceElementSurfaceIds[e])
                             .ToDictionary(group => group.Key,
                                           group => group.SelectMany(e => data.SourceElements[e]).Distinct().ToArray());
        }
        private static bool EndsAcross(SweepMeshData data, int targetId, int[] nodes, double[][] ends)
        {
            double[][] points = GetClosestPoints(data, targetId, nodes);
            return points != null && nodes.Length > 0 &&
                   Enumerable.Range(0, nodes.Length).All(k => IsNear(data, nodes[k], points[k], ends[nodes[k]]));
        }
        private static double[][] GetClosestPoints(SweepMeshData data, int surfaceId, int[] nodes)
        {
            if (nodes.Length == 0) return new double[0][];
            Gmsh.Model.GetClosestPoint(2, surfaceId, nodes.SelectMany(node => GetPoint(data, 0, node)).ToArray(),
                                       out double[] coor, out _);
            if (coor.Length != 3 * nodes.Length) return null;
            return Enumerable.Range(0, nodes.Length).Select(k => new[] { coor[3 * k], coor[3 * k + 1], coor[3 * k + 2] }).ToArray();
        }
        private static double[] GetParameters(SweepMeshData data, int[] nodeSurfaceIds)
        {
            int[] nodes = data.InteriorNodes;
            double[] parameters = new double[2 * nodes.Length];
            foreach (var group in Enumerable.Range(0, nodes.Length).GroupBy(k => nodeSurfaceIds[nodes[k]]))
            {
                int[] places = group.ToArray();
                Gmsh.Model.GetParametrization(2, group.Key, places.SelectMany(k => GetPoint(data, data.NumLayers - 1, nodes[k]))
                                                                  .ToArray(), out double[] uv);
                for (int i = 0; i < places.Length; i++) Array.Copy(uv, 2 * i, parameters, 2 * places[i], 2);
            }
            return parameters;
        }
        private static double[] GetPoint(SweepMeshData data, int layer, int node)
        {
            double[] point = new double[3];
            data.GetCoor(layer, node, point);
            return point;
        }
        // Whether two points are one compared with the way from the source node to the first
        private static bool IsNear(SweepMeshData data, int node, double[] a, double[] b)
        {
            return GetLength(a, b) <= MaxMissShare * GetLength(GetPoint(data, 0, node), a);
        }
        private static double GetLength(double[] a, double[] b)
        {
            return Math.Sqrt(a.Zip(b, (x, y) => (x - y) * (x - y)).Sum());
        }
    }
}
