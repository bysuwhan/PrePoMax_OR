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
    internal static partial class PatchNeckPartition
    {
        // Variables                                                                                                    
        private const double MinFrameCornerTurnDeg = 60;
        private const double FrameTangentToleranceDeg = 5;
        private const double MaxFrameWidthRatio = 1;
        private const double MinFrameWidthRatio = 0.1;
        private const double MinFrameHoleClearance = 0.15;
        private const double FrameSnapShare = 0.1;
        private const double MinFrameLandingShare = 0.2;
        private const double MinRowGapShare = 0.5;
        private const double MinRowEdgeClearance = 0.5;
        private const double MaxRowStretchRatio = 2;
        private const double MinRoundedEndTurnDeg = 135;


        // Methods                                                                                                      
        /// <summary>
        /// The regions of a plane face with windows, whose webs are cut square across where the straight sides of the windows end
        /// and at the reentrant corners of the outer loop: strips with straight rows along the sides, and the corners of the
        /// windows with the holes and the steps beside them. A web wider than the side of the window is long gets no cuts, nor
        /// does one much narrower, whose rows are straight without them, or one with a hole in the way. A rectangle with a row
        /// of holes is cut beside these instead. Null unless every region keeps a lattice.
        /// </summary>
        /// <param name="hasGrid">Whether the face has a single grid, which a rectangle keeps where it can be a good one, and a
        /// slot, which has a ring of elements in it, unless the outer loop has a rounded end too.</param>
        public static SubmapFace[] SplitFrames(FeMesh mesh, VisualizationData vis, int index, int faceId, double tolerance,
                                               bool hasGrid, Func<int, int> edgeId)
        {
            double[][][][] loops = PatchFaceDetector.GetPlaneLoops(mesh, vis, index, new Dictionary<int, int[]>(),
                out int[][] edges, out int[][] vertices, out double[][] frame, out bool mirrored, MaxEdges);
            if (loops == null || loops.Length < 2) return null;
            edges = edges.Select(loop => loop.Select(edgeId).ToArray()).ToArray();
            Dictionary<int, double[]> points = new Dictionary<int, double[]>();
            for (int h = 0; h < loops.Length; h++)
            {
                for (int k = 0; k < loops[h].Length; k++)
                {
                    if (points.ContainsKey(vertices[h][k])) return null;
                    points.Add(vertices[h][k], loops[h][k][0]);
                }
            }
            Dictionary<int, List<(double T, int Vertex)>> stations = new Dictionary<int, List<(double, int)>>();
            List<(int A, int B)> cuts = FindRowCuts(loops, edges, vertices, points, stations, hasGrid) ??
                                        FindFrameCuts(loops, edges, vertices, points, stations, hasGrid);
            if (cuts.Count == 0) return null;
            SubmapFace[] regions = StripRegions(faceId, loops, edges, vertices, tolerance, points, stations, cuts,
                                                new HashSet<int>(), 0, false, refine: false);
            if (regions == null || regions.Any(region => region.EdgeDirections == null)) return null;
            foreach (SubmapFace region in regions)
            {
                region.Stations = region.Loops.SelectMany(loop => loop.VertexNodeIds).Where(id => id < 0).Distinct()
                                        .ToDictionary(id => id, id => ToSpace(points[id]));
                region.IsFrameRegion = true;
            }
            return regions;
            //
            double[] ToSpace(double[] p)
            {
                double v = mirrored ? -p[1] : p[1];
                return Enumerable.Range(0, 3).Select(k => frame[0][k] + p[0] * frame[2][k] + v * frame[3][k]).ToArray();
            }
        }
        /// <summary>
        /// The cuts of a rectangle with a row of round holes: they bound a square as wide as the rectangle around every hole, or
        /// lie halfway between two holes too near for that. Null for any other face, and for one with a single grid where no hole
        /// is close to a side and no long stretch is free of holes.
        /// </summary>
        private static List<(int A, int B)> FindRowCuts(double[][][][] loops, int[][] edges, int[][] vertices,
                                                        Dictionary<int, double[]> points,
                                                        Dictionary<int, List<(double T, int Vertex)>> stations,
                                                        bool hasGrid)
        {
            double[][][] rim = loops[0];
            if (loops.Length < 3 || rim.Length != 4 || rim.Any(line => Math.Abs(PatchPiece.GetTurnDeg(line)) > 1E-5) ||
                PatchFaceDetector.GetLoopAnglesDeg(rim).Any(angle => Math.Abs(angle - 90) > FrameTangentToleranceDeg)) return null;
            double[] lengths = rim.Select(PatchPiece.GetLength).ToArray();
            int side = lengths[0] >= lengths[1] ? 0 : 1;
            int across = side + 2;
            double[] axis = PatchPiece.GetDirection(rim[side][0], rim[side].Last());
            double[] normal = PatchPiece.GetDirection(rim[(side + 1) % 4][0], rim[(side + 1) % 4].Last());
            double half = 0.5 * lengths[(side + 1) % 4];
            var holes = new List<(double From, double To)>();
            bool isCrowded = false;
            foreach (double[][][] loop in loops.Skip(1))
            {
                if (Math.Abs(Math.Abs(loop.Sum(PatchPiece.GetTurnDeg)) - 360) > 5 * FrameTangentToleranceDeg) return null;
                double[] places = GetPlaces(axis);
                double[] heights = GetPlaces(normal);
                holes.Add((places.Min(), places.Max()));
                isCrowded |= Math.Min(heights.Min(), 2 * half - heights.Max()) <
                             0.5 * MinRowEdgeClearance * (places.Max() - places.Min());
                //
                double[] GetPlaces(double[] direction)
                {
                    return loop.SelectMany(line => line).Select(p => (p[0] - rim[side][0][0]) * direction[0] +
                                                                     (p[1] - rim[side][0][1]) * direction[1]).ToArray();
                }
            }
            double[] centers = holes.Select(hole => 0.5 * (hole.From + hole.To)).OrderBy(center => center).ToArray();
            double[] ends = new[] { -half }.Concat(centers).Concat(new[] { lengths[side] + half }).ToArray();
            if (holes.Any(hole => hole.To - hole.From >= 2 * half)) return null;
            double stretch = Enumerable.Range(1, ends.Length - 1).Max(k => ends[k] - ends[k - 1]) - 2 * half;
            if (hasGrid && !isCrowded && stretch <= MaxRowStretchRatio * 2 * half) return null;
            List<(int A, int B)> cuts = new List<(int A, int B)>();
            int station = FirstStation;
            for (int k = 0; k + 1 < ends.Length; k++)
            {
                double from = ends[k] + half;
                double to = ends[k + 1] - half;
                bool isInner = k > 0 && k + 2 < ends.Length;
                double[] places = to - from > MinRowGapShare * half ? new[] { from, to } :
                                  isInner ? new[] { 0.5 * (from + to) } : new double[0];
                foreach (double place in places)
                {
                    if (holes.Any(hole => hole.From < place && place < hole.To)) return null;
                    if (place > 1E-6 * half && place < lengths[side] - 1E-6 * half)
                        cuts.Add((Add(side, place), Add(across, lengths[side] - place)));
                }
            }
            return cuts;
            //
            int Add(int e, double t)
            {
                double[] direction = PatchPiece.GetDirection(rim[e][0], rim[e].Last());
                if (!stations.TryGetValue(edges[0][e], out var list))
                    stations.Add(edges[0][e], list = new List<(double T, int Vertex)>());
                list.Add((t, station));
                points.Add(station, new[] { rim[e][0][0] + t * direction[0], rim[e][0][1] + t * direction[1] });
                return station--;
            }
        }
        /// <summary>
        /// The cuts between the vertices of the loops and the stations added inside their edges, the shortest first. A window
        /// left with a single cut loses it.
        /// </summary>
        private static List<(int A, int B)> FindFrameCuts(double[][][][] loops, int[][] edges, int[][] vertices,
                                                          Dictionary<int, double[]> points,
                                                          Dictionary<int, List<(double T, int Vertex)>> stations,
                                                          bool hasGrid)
        {
            double[][] angles = loops.Select(PatchFaceDetector.GetLoopAnglesDeg).ToArray();
            var candidates = new List<(int Loop, int Vertex, int Edge, int EdgeLoop, double T, double Length)>();
            bool isRounded = HasRoundedEnd(loops[0]);
            for (int h = 0; h < loops.Length; h++)
            {
                if (hasGrid && h > 0 && !isRounded && HasRoundedEnd(loops[h])) continue;
                int n = loops[h].Length;
                for (int k = 0; k < n; k++)
                {
                    int before = (k + n - 1) % n;
                    var found = new List<(int Loop, int Vertex, int Edge, int EdgeLoop, double T, double Length)>();
                    // The side that ends at the vertex and the one that starts there
                    AddCut(before, k, true);
                    AddCut(k, before, false);
                    if (h > 0) candidates.AddRange(found);
                    else if (found.Count > 0) candidates.Add(found.OrderBy(cut => cut.Length).First());
                    void AddCut(int side, int other, bool atEnd)
                    {
                        double[][] line = loops[h][side];
                        if (Math.Abs(PatchPiece.GetTurnDeg(line)) > 1E-5 ||
                            !TurnsAway(angles[h][k], loops[h][other], h == 0)) return;
                        double[] axis = PatchPiece.GetDirection(line[0], line[line.Length - 1]);
                        double length = PatchPiece.GetLength(line);
                        double reach = h == 0 ? double.MaxValue : MaxFrameWidthRatio * length;
                        var cut = Project(h, k, new[] { -axis[1], axis[0] }, h == 0 ? 0 : MinFrameWidthRatio * length, reach);
                        if (cut.HasValue) found.Add(cut.Value);
                    }
                }
            }
            List<(int A, int B)> cuts = new List<(int A, int B)>();
            int station = FirstStation;
            foreach (var cut in candidates.OrderBy(cut => cut.Length))
            {
                int a = vertices[cut.Loop][cut.Vertex];
                int b = Land(cut.EdgeLoop, cut.Edge, cut.T, cut.Length);
                if (b == int.MinValue || a == b || cuts.Contains((a, b)) || cuts.Contains((b, a)) ||
                    Crosses(a, b, cut.Loop, cut.EdgeLoop)) continue;
                cuts.Add((a, b));
            }
            while (true)
            {
                Dictionary<int, int> vertexLoops = new Dictionary<int, int>();
                for (int h = 0; h < loops.Length; h++) foreach (int vertex in vertices[h]) vertexLoops[vertex] = h;
                for (int h = 0; h < loops.Length; h++)
                    foreach (int edge in edges[h])
                        if (stations.TryGetValue(edge, out var list)) foreach (var entry in list) vertexLoops[entry.Vertex] = h;
                int[] single = cuts.SelectMany(cut => new[] { vertexLoops[cut.A], vertexLoops[cut.B] }).Where(h => h > 0)
                                   .GroupBy(h => h).Where(group => group.Count() == 1).Select(group => group.Key).ToArray();
                if (single.Length == 0) return cuts;
                cuts.RemoveAll(cut => single.Contains(vertexLoops[cut.A]) || single.Contains(vertexLoops[cut.B]));
            }
            //
            // The first straight edge the normal meets, squarely and with room for elements beside the holes
            (int, int, int, int, double, double)? Project(int h, int k, double[] normal, double minReach, double reach)
            {
                double[] a = loops[h][k][0];
                double nearest = double.MaxValue;
                int edge = -1;
                int edgeLoop = -1;
                double place = 0;
                for (int l = 0; l < loops.Length; l++)
                {
                    if (h == 0 && l == 0) continue;
                    for (int e = 0; e < loops[l].Length; e++)
                    {
                        double[][] line = loops[l][e];
                        if (Math.Abs(PatchPiece.GetTurnDeg(line)) > 1E-5) continue;
                        double[] b = line[0];
                        double[] axis = PatchPiece.GetDirection(b, line[line.Length - 1]);
                        double sine = normal[0] * axis[1] - normal[1] * axis[0];
                        if (Math.Abs(normal[0] * axis[0] + normal[1] * axis[1]) > ParallelSine || !(sine > 0)) continue;
                        double x = b[0] - a[0];
                        double y = b[1] - a[1];
                        double distance = (x * axis[1] - y * axis[0]) / sine;
                        double t = (x * normal[1] - y * normal[0]) / sine;
                        double length = PatchPiece.GetLength(line);
                        double slack = FrameSnapShare * distance;
                        if (!(distance > 0 && distance < nearest) || t < -slack || t > length + slack) continue;
                        nearest = distance;
                        edge = e;
                        edgeLoop = l;
                        place = t;
                    }
                }
                if (edge < 0 || nearest < minReach ||
                    nearest > Math.Min(reach, MaxFrameWidthRatio * PatchPiece.GetLength(loops[edgeLoop][edge]))) return null;
                return (h, k, edge, edgeLoop, place, nearest);
            }
            //
            int Land(int l, int e, double t, double width)
            {
                double[][] line = loops[l][e];
                double length = PatchPiece.GetLength(line);
                int next = (e + 1) % loops[l].Length;
                if (t <= FrameSnapShare * width) return angles[l][e] >= 150 ? vertices[l][e] : int.MinValue;
                if (t >= length - FrameSnapShare * width) return angles[l][next] >= 150 ? vertices[l][next] : int.MinValue;
                if (angles[l][e] < 150 && t < MinFrameLandingShare * width ||
                    angles[l][next] < 150 && length - t < MinFrameLandingShare * width) return int.MinValue;
                if (!stations.TryGetValue(edges[l][e], out var list))
                    stations.Add(edges[l][e], list = new List<(double T, int Vertex)>());
                foreach (var entry in list) if (Math.Abs(entry.T - t) < 1E-6 * width) return entry.Vertex;
                double[] axis = PatchPiece.GetDirection(line[0], line[line.Length - 1]);
                int vertex = station--;
                list.Add((t, vertex));
                points.Add(vertex, new[] { line[0][0] + t * axis[0], line[0][1] + t * axis[1] });
                return vertex;
            }
            //
            bool Crosses(int a, int b, int loopA, int loopB)
            {
                double length = PatchPiece.GetDistance(points[a], points[b]);
                if (!Clear(loops, points[a], points[b], length)) return true;
                double[][][][] others = loops.Where((loop, h) => h == 0 || h != loopA && h != loopB).ToArray();
                if (HoleClearance(others, points[a], points[b], length) < MinFrameHoleClearance * length) return true;
                foreach (var (c, d) in cuts)
                {
                    if (a == c || a == d || b == c || b == d) continue;
                    if (Side(a, b, c) * Side(a, b, d) < 0 && Side(c, d, a) * Side(c, d, b) < 0) return true;
                }
                return false;
            }
            double Side(int a, int b, int c)
            {
                double[] p = points[a];
                double[] q = points[b];
                double[] r = points[c];
                return (q[0] - p[0]) * (r[1] - p[1]) - (q[1] - p[1]) * (r[0] - p[0]);
            }
        }
        private static bool HasRoundedEnd(double[][][] loop)
        {
            double[] turns = loop.Select(line => Math.Abs(PatchPiece.GetTurnDeg(line))).ToArray();
            int start = Array.FindIndex(turns, turn => turn <= 1E-5);
            double sum = 0;
            for (int k = 1; start >= 0 && k <= turns.Length; k++)
            {
                double turn = turns[(start + k) % turns.Length];
                sum = turn > 1E-5 ? sum + turn : 0;
                if (sum >= MinRoundedEndTurnDeg) return true;
            }
            return false;
        }
        // Whether the rim turns away from the face at the end of a side, at a corner or along the arc that follows it. The arc
        // is a polyline that turns by a part of its first chord at the vertex
        private static bool TurnsAway(double angle, double[][] next, bool onlyCorners)
        {
            if (onlyCorners) return angle >= 180 + MinFrameCornerTurnDeg;
            return angle >= 180 - FrameTangentToleranceDeg &&
                   angle - 180 - PatchPiece.GetTurnDeg(next) >= MinFrameCornerTurnDeg;
        }
    }
}
