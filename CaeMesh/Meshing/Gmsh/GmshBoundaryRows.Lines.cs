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
    public static partial class GmshBoundaryRows
    {
        // Variables                                                                                                                
        private const double EvenFreeGrade = 0.75;
        private const double EvenGridGrade = 0.84;
        private const double FaultyGridGrade = 0.93;
        private const int MaxComparedEdgeFaults = 60;
        private const double MinFreeGradeGain = 0.02;
        private const double MinGridGradeGain = 0.05;


        // Methods                                                                                                                  
        /// <summary>
        /// Smooths the lines of the finished mesh of the face (QuadLineSmoother) by moving its inner nodes on the surface: the
        /// nodes on the edges and the elements stay as they are, and so do the nodes of the first row of a free face along
        /// the loops the boundary layer setting asks rows for by name. A face whose mesh is its own mirror image across the
        /// planes, with the images of its nodes for each, keeps it so. Returns whether the nodes were moved.
        /// </summary>
        internal static bool SmoothLines(int surfaceId, bool structured, GmshBoundaryLayerEnum boundaryLayer,
                                         List<(GmshMirrorPlane Plane, Dictionary<long, long> NodeImage)> mirrors)
        {
            if (!TryReadFace(surfaceId, GmshBoundaryLayerEnum.All, out RowFace face, out _)) return false;
            HashSet<int> heldNodes = new HashSet<int>(Enumerable.Range(0, face.NumOfFixedNodes));
            if (!structured && boundaryLayer != GmshBoundaryLayerEnum.Irregular &&
                TryReadFace(surfaceId, boundaryLayer, out RowFace rowFace, out _)) heldNodes.UnionWith(GetRowNodes(rowFace));
            var held = mirrors.Select(mirror => (mirror.Plane, Images: GetNodeImages(face, mirror.NodeImage)))
                              .Where(mirror => mirror.Images != null).ToArray();
            // The image of a held node, as of one on the seam of a tube, may lie inside the face
            int numOfHeld;
            do
            {
                numOfHeld = heldNodes.Count;
                foreach (var mirror in held) heldNodes.UnionWith(heldNodes.Select(node => mirror.Images[node]).ToArray());
            }
            while (heldNodes.Count > numOfHeld);
            int[] nodes = Enumerable.Range(0, face.Xyz.Length).Where(node => !heldNodes.Contains(node) &&
                                                                             face.NodeElements[node].Count > 0).ToArray();
            if (nodes.Length == 0) return false;
            int[][] places = held.Select(mirror => nodes.Select(node => Array.BinarySearch(nodes, mirror.Images[node]))
                                                        .ToArray()).ToArray();
            if (places.Any(images => images.Any(place => place < 0))) return false;
            if (!GmshQuadSurface.SmoothLinesOnTangents(surfaceId, face.Xyz, face.Uv, face.Elements, nodes,
                                                       held.Select(mirror => mirror.Plane).ToArray(), places)) return false;
            foreach (int node in nodes) Gmsh.Model.Mesh.SetNode(face.NodeTags[node], face.Xyz[node], face.Uv[node]);
            return true;
        }
        /// <summary>
        /// Whether the lines and the element sizes of the finished mesh of the face are so uneven (QuadLineGrade) that another
        /// mesh may well be better, or those of a grid fair only while a node on its edges is in a wrong number of elements. A
        /// face with very many irregular nodes at its edges owes them to its shape and gets no better mesh.
        /// </summary>
        internal static bool HasUnevenLines(int surfaceId, bool isGrid)
        {
            if (!TryReadFace(surfaceId, GmshBoundaryLayerEnum.All, out RowFace face, out _)) return false;
            double grade = GetLineGrade(face);
            if (grade >= (isGrid ? FaultyGridGrade : EvenFreeGrade)) return false;
            int faults = GetEdgeFaults(face, out int broken);
            return faults < MaxComparedEdgeFaults && (!isGrid || grade < EvenGridGrade || broken > 0);
        }
        private static double GetLineGrade(RowFace face)
        {
            return new QuadLineGrade(face.Xyz, face.Normals, face.Elements).Mean;
        }
        /// <summary>
        /// Lays the face once more by the given mesher and puts its mesh back unless the lines and the sizes of the new one are
        /// the more even ones, by more for a grid than for a free mesh unless it takes irregular nodes off its edges, with no
        /// more triangles, no more irregular nodes at the edges, one on them counting as IrregularNodesPerBrokenNode in the
        /// first row, and a worst corner that is not much lower. Returns whether the face has its mesh back.
        /// </summary>
        internal static bool KeepUnlessSmoother(int surfaceId, bool isGrid, Action mesh)
        {
            if (!TryReadFace(surfaceId, GmshBoundaryLayerEnum.All, out RowFace face, out _)) return true;
            bool smoother = false;
            try
            {
                mesh();
                int faults = GetEdgeFaults(face, out _);
                int otherFaults = faults;
                if (TryReadFace(surfaceId, GmshBoundaryLayerEnum.All, out RowFace other, out _))
                    otherFaults = GetEdgeFaults(other, out _);
                double minGain = isGrid && otherFaults >= faults ? MinGridGradeGain : MinFreeGradeGain;
                smoother = other != null && GetLineGrade(other) >= GetLineGrade(face) + minGain && otherFaults <= faults &&
                           GetWorstCorner(other) >= GetLayoutFloor(GetWorstCorner(face)) &&
                           other.Elements.Count(element => element.Length == 3) <=
                           face.Elements.Count(element => element.Length == 3);
            }
            catch (Exception ex) when (!(ex is OutOfMemoryException)) { }
            finally
            {
                if (!smoother) Write(face, face.Elements, face.Xyz, face.Uv, true);
            }
            return !smoother;
        }
        private static int GetEdgeFaults(RowFace face, out int broken)
        {
            GetLayoutCounts(face.Uv, face.Elements, out broken, out int firstRow, out _, out _);
            return IrregularNodesPerBrokenNode * broken + firstRow;
        }
        private static double GetWorstCorner(RowFace face)
        {
            return QuadSmoothing.GetSpaceMinScaledJacobian(face.Xyz, face.Normals, face.Elements, face.Orientation);
        }
    }
}
