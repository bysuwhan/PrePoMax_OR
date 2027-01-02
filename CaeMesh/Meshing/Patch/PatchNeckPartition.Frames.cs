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
        private const double MaxFreeFrameWidthRatio = 1.25;
        private const double MinArcCutTurnDeg = 45;
        private const double MinArcCutEndShare = 0.15;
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
        /// of holes is cut beside these instead. Null unless every region keeps a lattice, or, of a free face, any of them.
        /// </summary>
        /// <param name="hasGrid">Whether the face has a single grid, which a rectangle keeps where it can be a good one, and a
        /// slot, which has a ring of elements in it, unless the outer loop has a rounded end too.</param>
        /// <param name="isFree">Whether nothing else found a grid for the face. Its webs may be a little wider or much narrower,
        /// its rectangles are cut beside their holes too, and its regions with a rounded end are meshed freely.</param>
        public static SubmapFace[] SplitFrames(FeMesh mesh, VisualizationData vis, int index, int faceId, double tolerance,
                                               bool hasGrid, Func<int, int> edgeId, bool isFree = false)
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
            List<(int A, int B)> cuts = isFree ? FindFrameCuts(loops, edges, vertices, points, stations, false, true) :
                                        FindRowCuts(loops, edges, vertices, points, stations, hasGrid) ??
                                        FindFrameCuts(loops, edges, vertices, points, stations, hasGrid);
            if (cuts.Count == 0) return null;
            SubmapFace[] regions = Split();
            if (isFree && regions != null && regions.Count(region => AddRowCuts(region, loops, edges, points, stations, cuts)) > 0)
                regions = Split();
            if (regions == null || !isFree && regions.Any(region => region.EdgeDirections == null)) return null;
            if (isFree)
            {
                regions = regions.Select(region => IsRounded(region) ? WithoutLattice(region) : region).ToArray();
                if (regions.All(region => region.EdgeDirections == null)) return null;
                regions = GmshPatchRegions.MergeFreeRegions(regions);
            }
            foreach (SubmapFace region in regions)
            {
                region.Stations = region.Loops.SelectMany(loop => loop.VertexNodeIds).Where(id => id < 0).Distinct()
                                        .ToDictionary(id => id, id => ToSpace(points[id]));
                region.IsFrameRegion = true;
            }
            return regions;
            //
            SubmapFace[] Split()
            {
                return StripRegions(faceId, loops, edges, vertices, tolerance, points, stations, cuts, new HashSet<int>(), 0,
                                    false, refine: false);
            }
            bool IsRounded(SubmapFace region)
            {
                return region.EdgeIds.Any(id => id != Cut && edges.Select((loop, h) => Array.IndexOf(loop, id) is int k && k >= 0 ?
                                                             PatchPiece.GetTurnDeg(loops[h][k]) : 0).Max() > MinFrameCornerTurnDeg);
            }
            SubmapFace WithoutLattice(SubmapFace region)
            {
                return new SubmapFace(region.FaceId, region.VertexNodeIds, region.EdgeIds, null, region.VertexAnglesDeg, null,
                                      region.Holes);
            }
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
                double[] along = GetPlaces(axis);
                double[] heights = GetPlaces(normal);
                holes.Add((along.Min(), along.Max()));
                isCrowded |= Math.Min(heights.Min(), 2 * half - heights.Max()) <
                             0.5 * MinRowEdgeClearance * (along.Max() - along.Min());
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
            List<double> places = GetRowPlaces(ends, half, lengths[side]);
            if (places.Any(place => holes.Any(hole => hole.From < place && place < hole.To))) return null;
            foreach (double place in places) cuts.Add((Add(side, place), Add(across, lengths[side] - place)));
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
        // The places of the cuts along a row of holes between the given ends: the centers of the holes and a point half a width
        // before and behind the rectangle
        private static List<double> GetRowPlaces(double[] ends, double half, double length)
        {
            List<double> places = new List<double>();
            for (int k = 0; k + 1 < ends.Length; k++)
            {
                double from = ends[k] + half;
                double to = ends[k + 1] - half;
                bool isInner = k > 0 && k + 2 < ends.Length;
                if (to - from > MinRowGapShare * half) places.AddRange(new[] { from, to });
                else if (isInner) places.Add(0.5 * (from + to));
            }
            return places.Where(place => place > 1E-6 * half && place < length - 1E-6 * half).ToList();
        }
        private static int AddStation((int Edge, double T, double[] Point) place, Dictionary<int, double[]> points,
                                      Dictionary<int, List<(double T, int Vertex)>> stations)
        {
            int vertex = Math.Min(FirstStation, points.Keys.Min() - 1);
            points.Add(vertex, place.Point);
            if (!stations.TryGetValue(place.Edge, out var list)) stations.Add(place.Edge, list = new List<(double, int)>());
            list.Add((place.T, vertex));
            return vertex;
        }
        /// <summary>
        /// Adds the cuts of a rectangular region with a row of round holes that bound a square as wide as the region around
        /// every hole (GetRowPlaces). Returns whether there are any.
        /// </summary>
        private static bool AddRowCuts(SubmapFace region, double[][][][] loops, int[][] edges, Dictionary<int, double[]> points,
                                       Dictionary<int, List<(double T, int Vertex)>> stations, List<(int A, int B)> cuts)
        {
            if (!region.HasHoles || region.Holes.Any(hole => !hole.IsRound) || region.EdgeDirections == null ||
                region.EdgeIds.Any(id => id != Cut && Math.Abs(PatchPiece.GetTurnDeg(GetLine(id))) > 1E-5)) return false;
            int n = region.EdgeIds.Length;
            int[] corners = Enumerable.Range(0, n)
                                      .Where(k => Math.Abs(region.VertexAnglesDeg[k] - 90) < FrameTangentToleranceDeg).ToArray();
            if (corners.Length != 4 || Enumerable.Range(0, n).Except(corners)
                                                 .Any(k => Math.Abs(region.VertexAnglesDeg[k] - 180) > FrameTangentToleranceDeg))
                return false;
            double[][] rim = corners.Select(k => points[region.VertexNodeIds[k]]).ToArray();
            double[] lengths = Enumerable.Range(0, 4).Select(k => PatchPiece.GetDistance(rim[k], rim[(k + 1) % 4])).ToArray();
            int side = lengths[0] >= lengths[1] ? 0 : 1;
            double half = 0.5 * lengths[(side + 1) % 4];
            double[] axis = PatchPiece.GetDirection(rim[side], rim[side + 1]);
            double Along(double[] p) { return (p[0] - rim[side][0]) * axis[0] + (p[1] - rim[side][1]) * axis[1]; }
            var holes = region.Holes.Select(hole => hole.EdgeIds.SelectMany(GetLine).Select(Along).ToArray())
                                    .Select(places => (From: places.Min(), To: places.Max())).ToArray();
            if (holes.Any(hole => hole.To - hole.From >= 2 * half)) return false;
            double[] centers = holes.Select(hole => 0.5 * (hole.From + hole.To)).OrderBy(center => center).ToArray();
            double[] ends = new[] { -half }.Concat(centers).Concat(new[] { lengths[side] + half }).ToArray();
            var ways = GetRowPlaces(ends, half, lengths[side])
                .Where(place => !holes.Any(hole => hole.From < place && place < hole.To))
                .Select(place => (A: GetPlace(side, place), B: GetPlace(side + 2, lengths[side] - place)))
                .Where(way => way.A.Edge >= 0 && way.B.Edge >= 0).ToArray();
            foreach (var way in ways) cuts.Add((AddStation(way.A, points, stations), AddStation(way.B, points, stations)));
            return ways.Length > 0;
            //
            double[][] GetLine(int id)
            {
                return loops.SelectMany((loop, h) => loop.Where((line, k) => edges[h][k] == id)).First();
            }
            // The edge of the face at a distance from the start of a side of the region, and the distance from its own start
            (int Edge, double T, double[] Point) GetPlace(int s, double place)
            {
                double[] start = rim[s];
                double[] direction = PatchPiece.GetDirection(rim[s], rim[(s + 1) % 4]);
                double[] point = new[] { start[0] + place * direction[0], start[1] + place * direction[1] };
                for (int k = corners[s]; k != corners[(s + 1) % 4]; k = (k + 1) % n)
                {
                    double from = PatchPiece.GetDistance(start, points[region.VertexNodeIds[k]]);
                    double to = PatchPiece.GetDistance(start, points[region.VertexNodeIds[(k + 1) % n]]);
                    if (place <= from || place >= to) continue;
                    if (region.EdgeIds[k] == Cut) break;
                    return (region.EdgeIds[k], PatchPiece.GetDistance(GetLine(region.EdgeIds[k])[0], point), point);
                }
                return (-1, 0, null);
            }
        }
        /// <summary>
        /// Adds the cuts across the narrowest places between the rounded corners of the windows and the arcs of the other loops
        /// that curve away from them, for the corners at whose ends no cut lies.
        /// </summary>
        private static void AddArcCuts(double[][][][] loops, int[][] edges, int[][] vertices, Dictionary<int, double[]> points,
                                       Dictionary<int, List<(double T, int Vertex)>> stations, List<(int A, int B)> cuts)
        {
            HashSet<int> ends = new HashSet<int>(cuts.SelectMany(cut => new[] { cut.A, cut.B }));
            var arcs = loops.SelectMany((loop, h) => loop.Select((line, k) => (Loop: h, Edge: k, Line: line)))
                            .Where(arc => vertices[arc.Loop].Length > 1 && PatchPiece.GetTurnDeg(arc.Line) < -MinArcCutTurnDeg)
                            .Select(arc => (arc.Loop, arc.Edge, arc.Line, IsRound: CircleThrough(arc.Line, out double[] center,
                                                                                                out double radius),
                                            Center: center, Radius: radius))
                            .Where(arc => arc.IsRound).ToArray();
            var candidates = new List<(double Length, (int Edge, double T, double[] Point) A, (int Edge, double T, double[] Point) B)>();
            foreach (var corner in arcs.Where(arc => arc.Loop > 0 && !ends.Contains(vertices[arc.Loop][arc.Edge]) &&
                                                     !ends.Contains(vertices[arc.Loop][(arc.Edge + 1) % vertices[arc.Loop].Length])))
            {
                foreach (var arc in arcs.Where(arc => arc.Loop < corner.Loop))
                {
                    double length = PatchPiece.GetDistance(corner.Center, arc.Center) - corner.Radius - arc.Radius;
                    if (!(length > 0 && length <= MaxFreeFrameWidthRatio * Math.Min(PatchPiece.GetLength(corner.Line),
                                                                                  PatchPiece.GetLength(arc.Line)))) continue;
                    var a = GetPlace(corner.Loop, corner.Edge, corner.Line, corner.Center, corner.Radius, arc.Center);
                    var b = GetPlace(arc.Loop, arc.Edge, arc.Line, arc.Center, arc.Radius, corner.Center);
                    if (a.Edge < 0 || b.Edge < 0 || !Clear(loops, a.Point, b.Point, length)) continue;
                    double[][][][] others = loops.Where((loop, h) => h == 0 || h != corner.Loop && h != arc.Loop).ToArray();
                    if (HoleClearance(others, a.Point, b.Point, length) < MinFrameHoleClearance * length) continue;
                    candidates.Add((length, a, b));
                }
            }
            HashSet<int> cornerIds = new HashSet<int>();
            foreach (var cut in candidates.OrderBy(cut => cut.Length))
                if (cornerIds.Add(cut.A.Edge)) cuts.Add((AddStation(cut.A, points, stations), AddStation(cut.B, points, stations)));
            //
            // The point of the arc towards another one and its place on the polyline, no edge where it lies at an end of the arc
            (int Edge, double T, double[] Point) GetPlace(int h, int k, double[][] line, double[] center, double radius,
                                                          double[] target)
            {
                double[] direction = PatchPiece.GetDirection(center, target);
                double[] point = new[] { center[0] + radius * direction[0], center[1] + radius * direction[1] };
                double turn = Enumerable.Range(1, line.Length - 1).Sum(i => GetAngle(line[i - 1], line[i]));
                double angle = GetAngle(line[0], point);
                if (!(angle > MinArcCutEndShare * turn && angle < (1 - MinArcCutEndShare) * turn) ||
                    Math.Abs(angle + GetAngle(point, line[line.Length - 1]) - turn) > 1) return (-1, 0, null);
                int last = Enumerable.Range(1, line.Length - 1).First(i => i == line.Length - 1 ||
                                                                           GetAngle(line[0], line[i]) > angle);
                double before = GetAngle(line[0], line[last - 1]);
                double share = (angle - before) / (GetAngle(line[0], line[last]) - before);
                return (edges[h][k], last - 1 + share, GmshHoleGrading.GetPoint(line[last - 1], line[last], share));
                double GetAngle(double[] p, double[] q)
                {
                    double[] u = PatchPiece.GetDirection(center, p);
                    double[] v = PatchPiece.GetDirection(center, q);
                    return Math.Acos(Math.Max(-1, Math.Min(1, u[0] * v[0] + u[1] * v[1]))) * 180 / Math.PI;
                }
            }
        }
        /// <summary>
        /// The cuts between the vertices of the loops and the stations added inside their edges, the shortest first, and those of
        /// a free face between its arcs (AddArcCuts). A window left with a single cut loses it.
        /// </summary>
        private static List<(int A, int B)> FindFrameCuts(double[][][][] loops, int[][] edges, int[][] vertices,
                                                          Dictionary<int, double[]> points,
                                                          Dictionary<int, List<(double T, int Vertex)>> stations,
                                                          bool hasGrid, bool isFree = false)
        {
            double maxWidthRatio = isFree ? MaxFreeFrameWidthRatio : MaxFrameWidthRatio;
            double minWidthRatio = isFree ? 0 : MinFrameWidthRatio;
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
                        double reach = h == 0 ? double.MaxValue : maxWidthRatio * length;
                        var cut = Project(h, k, new[] { -axis[1], axis[0] }, h == 0 ? 0 : minWidthRatio * length, reach);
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
            if (isFree) AddArcCuts(loops, edges, vertices, points, stations, cuts);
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
                    nearest > Math.Min(reach, maxWidthRatio * PatchPiece.GetLength(loops[edgeLoop][edge]))) return null;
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
