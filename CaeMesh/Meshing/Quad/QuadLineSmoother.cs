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
    /// Moves the free nodes of a finished mesh of quads and triangles in their tangent planes so that its lines run smoothly
    /// and the lengths along them change little. Two segments of a line that follow each other cost the square of the turn
    /// between them, more the further it goes beyond SharpTurn, and that of the logarithm of the ratio of their lengths, which
    /// spreads a bend and a change of size over the whole line. Two opposite sides of a quad cost the latter as well, with a
    /// smaller weight, and a quad longer than MaxStretch times its width what it is longer. The corners take part: those at a
    /// fixed node ask for their share of its opening, so that the lines meet the edges of the face squarely, those of an inner
    /// node for equal angles with a small weight, and one that falls below WeakCorner costs more the weaker it gets. What must
    /// not get worse is held by a cost so high that it hardly does: the ratio of the sides of a quad beyond HeldSideRatio, the
    /// longest side, the sharpest turn, the largest step in the lengths and the lean of a line at a fixed node beyond
    /// MinHeldMiss. The sum is lowered over all free nodes at once by a limited memory quasi-Newton descent, in which each node
    /// moves in units of the length of the sides around it.
    /// </summary>
    public class QuadLineSmoother
    {
        // Variables                                                                                                                
        private const double TurnWeight = 2;
        private const double SharpTurn = Math.PI / 9;
        private const double TaperWeight = 0.1;
        private const double StretchWeight = 1;
        private const double MaxStretch = 2.5;
        private const double InnerCornerWeight = 0.05;
        private const double FixedCornerWeight = 0.5;
        private const double HeldMissWeight = 300;
        private const double MinHeldMiss = 0.34;
        private const double WeakCorner = 0.75;
        private const double WeakCornerWeight = 20;
        private const double FirstHeldCornerWeight = 500;
        private const double HeldCornerMargin = 0.005;
        private const double HeldTolerance = 1E-3;
        public const double CornerTolerance = 0.005;
        private const double HeldSideRatio = 0.35;
        private const double FirstHeldSideWeight = 50;
        private const double HeldSideMargin = 0.05;
        private const double HeldBendWeight = 100;
        private const double HeldFactor = 10;
        private const int NumOfHeldTrials = 6;
        private const int NumOfWeightSteps = 3;
        private const int NumOfGridBits = 20;
        private const int NumOfSideBits = 8;
        private const int NumOfNormalDigits = 6;
        private const int NumOfPairs = 8;
        private const int MaxNumOfSteps = 120;
        private const int MaxNumOfHalvings = 20;
        private const int NumOfJudgedSteps = 5;
        private const double MinGain = 1E-3;
        private const double MinBendCost = 1E-8;
        private const double FirstStepFactor = 0.1;
        private static readonly double TriangleScale = 2 / Math.Sqrt(3);
        private readonly double[] _start;
        private readonly double[] _points;
        private readonly double[] _gradient;
        private readonly double[] _normals;
        private readonly double[] _tangents;
        private readonly int[] _free;
        private readonly double _orientation;
        private readonly double[] _cornerSizes;
        private readonly double[] _cornerShifts;
        private readonly double[] _sideLosses;
        private readonly double[] _sideShifts;
        private double _heldCorner;
        private double _sideMargin = HeldSideMargin;
        private readonly double _heldLength;
        private double _heldCornerWeight;
        private double _heldSideWeight;
        private double _worstCorner;
        private double _worstSideLoss;
        private double _largestTurn;
        private double _largestRatio;
        private double _heldTurn = double.MaxValue;
        private double _heldRatio = double.MaxValue;
        private readonly List<int> _bends = new List<int>();
        private readonly List<int> _quads = new List<int>();
        private readonly List<double> _heldSideRatios = new List<double>();
        private readonly List<int> _corners = new List<int>();
        private readonly List<double> _cornerCosines = new List<double>();
        private readonly List<double> _cornerWeights = new List<double>();
        private readonly List<double> _heldMisses = new List<double>();
        private readonly List<double> _cornerScales = new List<double>();


        // Constructors                                                                                                             
        private QuadLineSmoother(double[][] xyz, double[][] normals, int[][] elements, int[] freeNodes, double orientation,
                                 double heldCorner)
        {
            _orientation = orientation;
            _heldCorner = heldCorner + HeldCornerMargin;
            _heldLength = Math.Log(elements.Max(element => GetSides(xyz, element).Max()));
            _start = xyz.SelectMany(point => point).ToArray();
            _points = (double[])_start.Clone();
            _gradient = new double[_start.Length];
            _normals = normals.SelectMany(normal => normal ?? new double[3]).ToArray();
            _tangents = new double[6 * xyz.Length];
            _free = freeNodes.Where(node => QuadCornerRaiser.TryGetTangents(normals[node], out _, out _)).ToArray();
            bool[] isFree = new bool[xyz.Length];
            QuadMeshLines lines = new QuadMeshLines(xyz.Length, elements);
            foreach (int node in _free)
            {
                isFree[node] = true;
                QuadCornerRaiser.TryGetTangents(normals[node], out double[] first, out double[] second);
                double length = GetMeanLength(xyz, elements, lines.NodeElements[node], node);
                for (int d = 0; d < 3; d++)
                {
                    _tangents[6 * node + d] = length * first[d];
                    _tangents[6 * node + 3 + d] = length * second[d];
                }
            }
            for (int node = 0; node < xyz.Length; node++)
            {
                int[] ring = lines.Rings[node];
                if (ring == null || normals[node] == null) continue;
                for (int k = 0; k < 2; k++)
                {
                    if (isFree[node] || isFree[ring[k]] || isFree[ring[k + 2]])
                        _bends.AddRange(new int[] { 3 * ring[k], 3 * node, 3 * ring[k + 2] });
                }
            }
            foreach (int[] element in elements.Where(element => element.Length == 4 && element.Any(node => isFree[node])))
            {
                _quads.AddRange(element.Select(node => 3 * node));
                _heldSideRatios.Add(Math.Log(Math.Min(HeldSideRatio, GetSideRatio(xyz, element))));
            }
            for (int node = 0; node < xyz.Length; node++)
            {
                if (normals[node] == null) continue;
                List<int> around = lines.NodeElements[node];
                double opening = isFree[node] ? 2 * Math.PI : around.Sum(e => GetAngle(xyz, elements[e], node));
                foreach (int e in around)
                {
                    int[] element = elements[e];
                    if (!element.Any(other => isFree[other])) continue;
                    int c = Array.IndexOf(element, node);
                    _corners.AddRange(new int[] { 3 * element[(c + element.Length - 1) % element.Length], 3 * node,
                                                  3 * element[(c + 1) % element.Length] });
                    double cosine = Math.Cos(opening / around.Count);
                    double miss = Math.Abs(Math.Cos(GetAngle(xyz, element, node)) - cosine);
                    _cornerCosines.Add(cosine);
                    _heldMisses.Add(isFree[node] ? double.MaxValue : Math.Max(MinHeldMiss, miss));
                    _cornerWeights.Add(isFree[node] ? InnerCornerWeight : FixedCornerWeight);
                    _cornerScales.Add(element.Length == 3 ? TriangleScale : 1);
                }
            }
            _cornerSizes = new double[_cornerScales.Count];
            _cornerShifts = new double[_cornerScales.Count];
            _sideLosses = new double[_heldSideRatios.Count];
            _sideShifts = new double[_heldSideRatios.Count];
        }


        // Methods                                                                                                                  
        /// <summary>
        /// Smooths the lines through the free nodes of the elements. A corner below heldCorner costs so much more that hardly
        /// one falls below it. The descent multiplies the slightest difference of its start, so the face is brought to a grid
        /// of its own, much finer than its shortest side, and its nodes and elements to one order first: a face gets the same
        /// mesh wherever its rim begins. Returns whether the nodes were moved.
        /// </summary>
        public static bool Smooth(double[][] xyz, double[][] normals, int[][] elements, int[] freeNodes, double orientation,
                                  double heldCorner)
        {
            double[] origin = Enumerable.Range(0, 3).Select(d => xyz.Min(point => point[d])).ToArray();
            double extent = Enumerable.Range(0, 3).Max(d => xyz.Max(point => point[d]) - origin[d]);
            double shortest = elements.Min(element => GetSides(xyz, element).Min());
            if (!(extent > 0) || !(shortest > 0)) return false;
            double step = Math.Pow(2, Math.Floor(Math.Min(Math.Log(extent, 2) - NumOfGridBits,
                                                          Math.Log(shortest, 2) - NumOfSideBits)));
            double[][] points = xyz.Select(point => point.Select((x, d) => step * Math.Round((x - origin[d]) / step)).ToArray())
                                   .ToArray();
            int[] order = Enumerable.Range(0, xyz.Length).OrderBy(node => points[node][0]).ThenBy(node => points[node][1])
                                                         .ThenBy(node => points[node][2]).ToArray();
            int[] places = new int[order.Length];
            for (int k = 0; k < order.Length; k++) places[order[k]] = k;
            double[][] orderedPoints = order.Select(node => points[node]).ToArray();
            double[][] orderedNormals = order.Select(node => normals[node]?.Select(x => Math.Round(x, NumOfNormalDigits))
                                                                           .ToArray()).ToArray();
            int[][] orderedElements = elements.Select(element => GetOrdered(element.Select(node => places[node]).ToArray()))
                                              .OrderBy(element => element[0]).ThenBy(element => element[1])
                                              .ThenBy(element => element[2]).ToArray();
            if (!Smooth(orderedPoints, orderedNormals, orderedElements,
                        freeNodes.Select(node => places[node]).OrderBy(place => place).ToArray(), orientation,
                        Math.Round(heldCorner, NumOfNormalDigits), out int[] movedPlaces)) return false;
            foreach (int place in movedPlaces)
                xyz[order[place]] = orderedPoints[place].Select((x, d) => origin[d] + x).ToArray();
            return true;
        }
        private static int[] GetOrdered(int[] element)
        {
            int first = Array.IndexOf(element, element.Min());
            return element.Select((node, k) => element[(first + k) % element.Length]).ToArray();
        }
        private static bool Smooth(double[][] xyz, double[][] normals, int[][] elements, int[] freeNodes, double orientation,
                                   double heldCorner, out int[] movedNodes)
        {
            QuadLineSmoother smoother = new QuadLineSmoother(xyz, normals, elements, freeNodes, orientation, heldCorner);
            movedNodes = smoother._free;
            if (smoother._free.Length == 0 || smoother._bends.Count == 0) return false;
            double[] x = new double[2 * smoother._free.Length];
            smoother._heldCornerWeight = FirstHeldCornerWeight;
            smoother._heldSideWeight = FirstHeldSideWeight;
            smoother.GetCost(x, new double[x.Length]);
            smoother._heldTurn = smoother._largestTurn;
            smoother._heldRatio = smoother._largestRatio;
            for (int trial = 0; trial < NumOfHeldTrials; trial++)
            {
                if (trial == NumOfHeldTrials - 1) smoother.StartWithinLimits(x, heldCorner);
                if (!smoother.Descend(x)) return false;
                bool isCornerHeld = smoother._worstCorner >= heldCorner - CornerTolerance * Math.Abs(heldCorner);
                bool isSideHeld = smoother._worstSideLoss <= HeldTolerance;
                if (isCornerHeld && isSideHeld) break;
                // Close to the limits both are held more, as the one would give way to the other, and what misses one beyond it
                if (trial > 0) smoother.HoldBeyondLimits(heldCorner);
                if (trial >= NumOfWeightSteps) continue;
                if (!isCornerHeld || trial > 0) smoother._heldCornerWeight *= HeldFactor;
                if (!isSideHeld || trial > 0) smoother._heldSideWeight *= HeldFactor;
            }
            foreach (int node in smoother._free)
                xyz[node] = new double[] { smoother._points[3 * node], smoother._points[3 * node + 1],
                                           smoother._points[3 * node + 2] };
            return true;
        }
        private static double GetSideRatio(double[][] xyz, int[] element)
        {
            double[] lengths = GetSides(xyz, element);
            return lengths.Min() / lengths.Max();
        }
        private static double[] GetSides(double[][] xyz, int[] element)
        {
            return element.Select((node, k) => GetLength(xyz[node], xyz[element[(k + 1) % element.Length]])).ToArray();
        }
        private static double GetLength(double[] a, double[] b)
        {
            double sum = 0;
            for (int d = 0; d < 3; d++) sum += (b[d] - a[d]) * (b[d] - a[d]);
            return Math.Sqrt(sum);
        }
        private static double GetAngle(double[][] xyz, int[] element, int node)
        {
            int c = Array.IndexOf(element, node);
            double[] a = xyz[element[(c + 1) % element.Length]];
            double[] b = xyz[element[(c + element.Length - 1) % element.Length]];
            double[] p = xyz[node];
            double dot = 0;
            double aa = 0;
            double bb = 0;
            for (int d = 0; d < 3; d++)
            {
                dot += (a[d] - p[d]) * (b[d] - p[d]);
                aa += (a[d] - p[d]) * (a[d] - p[d]);
                bb += (b[d] - p[d]) * (b[d] - p[d]);
            }
            return Math.Acos(Math.Max(-1, Math.Min(1, dot / Math.Sqrt(aa * bb))));
        }
        /// <summary>
        /// Moves the limit of every corner and quad beyond its limit by what it misses.
        /// </summary>
        private void HoldBeyondLimits(double heldCorner)
        {
            for (int k = 0; k < _cornerShifts.Length; k++) _cornerShifts[k] += Math.Max(0, heldCorner - _cornerSizes[k]);
            for (int k = 0; k < _sideShifts.Length; k++) _sideShifts[k] += Math.Max(0, _sideLosses[k]);
        }
        /// <summary>
        /// Goes back to the start, where nothing is beyond its limit, and holds the limits themselves with the largest weights:
        /// the margins kept from them would cost more there than all the rest.
        /// </summary>
        private void StartWithinLimits(double[] x, double heldCorner)
        {
            Array.Clear(x, 0, x.Length);
            Array.Clear(_cornerShifts, 0, _cornerShifts.Length);
            Array.Clear(_sideShifts, 0, _sideShifts.Length);
            _heldCorner = heldCorner;
            _sideMargin = 0;
            _heldCornerWeight = FirstHeldCornerWeight * Math.Pow(HeldFactor, NumOfWeightSteps);
            _heldSideWeight = FirstHeldSideWeight * Math.Pow(HeldFactor, NumOfWeightSteps);
        }
        private bool Descend(double[] result)
        {
            int size = 2 * _free.Length;
            double[] x = (double[])result.Clone();
            double[] g = new double[size];
            double[] step = new double[size];
            double[] nextX = new double[size];
            double[] nextG = new double[size];
            List<(double[] S, double[] Y, double Dot)> pairs = new List<(double[] S, double[] Y, double Dot)>();
            double cost = GetCost(x, g);
            if (double.IsNaN(cost) || double.IsInfinity(cost)) return false;
            double judgedCost = cost;
            for (int n = 0; n < MaxNumOfSteps; n++)
            {
                SetStep(g, pairs, step);
                double slope = Dot(g, step);
                if (!(slope < 0))
                {
                    pairs.Clear();
                    SetStep(g, pairs, step);
                    slope = Dot(g, step);
                    if (!(slope < 0)) break;
                }
                double factor = 1;
                double nextCost = double.MaxValue;
                int halving = 0;
                for (; halving < MaxNumOfHalvings; halving++)
                {
                    for (int i = 0; i < size; i++) nextX[i] = x[i] + factor * step[i];
                    nextCost = GetCost(nextX, nextG);
                    if (nextCost <= cost + 1E-4 * factor * slope) break;
                    factor *= 0.5;
                }
                if (halving == MaxNumOfHalvings) break;
                double[] s = new double[size];
                double[] y = new double[size];
                for (int i = 0; i < size; i++)
                {
                    s[i] = nextX[i] - x[i];
                    y[i] = nextG[i] - g[i];
                }
                double dot = Dot(s, y);
                if (dot > 0)
                {
                    pairs.Add((s, y, dot));
                    if (pairs.Count > NumOfPairs) pairs.RemoveAt(0);
                }
                (x, nextX) = (nextX, x);
                (g, nextG) = (nextG, g);
                cost = nextCost;
                if (cost < MinBendCost * _bends.Count) break;
                if ((n + 1) % NumOfJudgedSteps != 0) continue;
                if (judgedCost - cost < MinGain * cost) break;
                judgedCost = cost;
            }
            Array.Copy(x, result, size);
            GetCost(x, g);
            return true;
        }
        private void SetStep(double[] g, List<(double[] S, double[] Y, double Dot)> pairs, double[] step)
        {
            Array.Copy(g, step, g.Length);
            double[] factors = new double[pairs.Count];
            for (int k = pairs.Count - 1; k >= 0; k--)
            {
                factors[k] = Dot(pairs[k].S, step) / pairs[k].Dot;
                Add(step, pairs[k].Y, -factors[k]);
            }
            double scale;
            if (pairs.Count > 0) scale = pairs[pairs.Count - 1].Dot / Dot(pairs[pairs.Count - 1].Y, pairs[pairs.Count - 1].Y);
            else
            {
                double largest = 0;
                for (int i = 0; i < g.Length; i++) largest = Math.Max(largest, Math.Abs(g[i]));
                scale = largest > 0 ? FirstStepFactor / largest : 0;
            }
            for (int i = 0; i < step.Length; i++) step[i] *= scale;
            for (int k = 0; k < pairs.Count; k++)
                Add(step, pairs[k].S, factors[k] - Dot(pairs[k].Y, step) / pairs[k].Dot);
            for (int i = 0; i < step.Length; i++) step[i] = -step[i];
        }
        private static double Dot(double[] a, double[] b)
        {
            double sum = 0;
            for (int i = 0; i < a.Length; i++) sum += a[i] * b[i];
            return sum;
        }
        private static void Add(double[] a, double[] b, double factor)
        {
            for (int i = 0; i < a.Length; i++) a[i] += factor * b[i];
        }
        private static double GetMeanLength(double[][] xyz, int[][] elements, List<int> around, int node)
        {
            double sum = 0;
            foreach (int e in around)
                sum += GetLength(xyz[node], xyz[elements[e][(Array.IndexOf(elements[e], node) + 1) % elements[e].Length]]);
            return sum / around.Count;
        }
        private void SetPoints(double[] x)
        {
            for (int k = 0; k < _free.Length; k++)
            {
                int node = _free[k];
                for (int d = 0; d < 3; d++)
                    _points[3 * node + d] = _start[3 * node + d] + x[2 * k] * _tangents[6 * node + d] +
                                            x[2 * k + 1] * _tangents[6 * node + 3 + d];
            }
        }
        private double GetCost(double[] x, double[] g)
        {
            SetPoints(x);
            Array.Clear(_gradient, 0, _gradient.Length);
            double cost = AddBends() + AddQuads() + AddCorners();
            for (int k = 0; k < _free.Length; k++)
            {
                int node = _free[k];
                double first = 0;
                double second = 0;
                for (int d = 0; d < 3; d++)
                {
                    first += _gradient[3 * node + d] * _tangents[6 * node + d];
                    second += _gradient[3 * node + d] * _tangents[6 * node + 3 + d];
                }
                g[2 * k] = first;
                g[2 * k + 1] = second;
            }
            return double.IsNaN(cost) ? double.PositiveInfinity : cost;
        }
        private double AddBends()
        {
            double cost = 0;
            _largestTurn = 0;
            _largestRatio = 0;
            double[] p = _points;
            for (int i = 0; i < _bends.Count; i += 3)
            {
                int a = _bends[i];
                int b = _bends[i + 1];
                int c = _bends[i + 2];
                double nx = _normals[b], ny = _normals[b + 1], nz = _normals[b + 2];
                double ux = p[b] - p[a], uy = p[b + 1] - p[a + 1], uz = p[b + 2] - p[a + 2];
                double vx = p[c] - p[b], vy = p[c + 1] - p[b + 1], vz = p[c + 2] - p[b + 2];
                double un = ux * nx + uy * ny + uz * nz;
                double vn = vx * nx + vy * ny + vz * nz;
                ux -= un * nx; uy -= un * ny; uz -= un * nz;
                vx -= vn * nx; vy -= vn * ny; vz -= vn * nz;
                double uu = ux * ux + uy * uy + uz * uz;
                double vv = vx * vx + vy * vy + vz * vz;
                // The vectors a quarter turn on
                double sx = ny * uz - nz * uy, sy = nz * ux - nx * uz, sz = nx * uy - ny * ux;
                double tx = ny * vz - nz * vy, ty = nz * vx - nx * vz, tz = nx * vy - ny * vx;
                double turn = Math.Atan2(sx * vx + sy * vy + sz * vz, ux * vx + uy * vy + uz * vz);
                double ratio = 0.5 * Math.Log(vv / uu);
                double sharpness = turn * turn / (SharpTurn * SharpTurn);
                cost += TurnWeight * turn * turn * (1 + sharpness) + ratio * ratio;
                double r = 2 * ratio;
                double t = 2 * TurnWeight * turn * (1 + 2 * sharpness);
                double turnLoss = Math.Abs(turn) - _heldTurn;
                double ratioLoss = Math.Abs(ratio) - _heldRatio;
                if (turnLoss > 0)
                {
                    cost += HeldBendWeight * turnLoss * turnLoss;
                    t += (turn > 0 ? 2 : -2) * HeldBendWeight * turnLoss;
                }
                if (ratioLoss > 0)
                {
                    cost += HeldBendWeight * ratioLoss * ratioLoss;
                    r += (ratio > 0 ? 2 : -2) * HeldBendWeight * ratioLoss;
                }
                _largestTurn = Math.Max(_largestTurn, Math.Abs(turn));
                _largestRatio = Math.Max(_largestRatio, Math.Abs(ratio));
                Pull(a, b, c, -(r * ux + t * sx) / uu, -(r * uy + t * sy) / uu, -(r * uz + t * sz) / uu,
                     (r * vx + t * tx) / vv, (r * vy + t * ty) / vv, (r * vz + t * tz) / vv);
            }
            return cost;
        }
        /// <summary>
        /// The cost of the sides of the quads against each other, which keeps the side between two irregular nodes, that no
        /// line holds, from shrinking to nothing.
        /// </summary>
        private double AddQuads()
        {
            double cost = 0;
            double maxStretch = Math.Log(MaxStretch);
            _worstSideLoss = double.MinValue;
            double[] p = _points;
            double[] g = _gradient;
            double[] vectors = new double[12];
            double[] squares = new double[4];
            double[] lengths = new double[4];
            double[] slopes = new double[4];
            for (int i = 0; i < _quads.Count; i += 4)
            {
                for (int k = 0; k < 4; k++)
                {
                    int a = _quads[i + k];
                    int b = _quads[i + (k + 1) % 4];
                    double square = 0;
                    for (int d = 0; d < 3; d++)
                    {
                        double x = p[b + d] - p[a + d];
                        vectors[3 * k + d] = x;
                        square += x * x;
                    }
                    squares[k] = square;
                    lengths[k] = 0.5 * Math.Log(square);
                }
                double first = lengths[0] - lengths[2];
                double second = lengths[1] - lengths[3];
                double stretch = 0.5 * (lengths[0] + lengths[2] - lengths[1] - lengths[3]);
                double excess = Math.Max(0, Math.Abs(stretch) - maxStretch);
                cost += TaperWeight * (first * first + second * second) + StretchWeight * excess * excess;
                double pull = (stretch > 0 ? 1 : -1) * StretchWeight * excess;
                double firstPull = 2 * TaperWeight * first;
                double secondPull = 2 * TaperWeight * second;
                slopes[0] = firstPull + pull;
                slopes[1] = secondPull - pull;
                slopes[2] = -firstPull + pull;
                slopes[3] = -secondPull - pull;
                // Every pair of sides is held, as the longest and the shortest one change places among equal ones
                double worstLoss = double.MinValue;
                double margin = _sideMargin + _sideShifts[i / 4];
                for (int k = 0; k < 4; k++)
                {
                    for (int m = k + 1; m < 4; m++)
                    {
                        double difference = lengths[k] - lengths[m];
                        double loss = Math.Abs(difference) + _heldSideRatios[i / 4];
                        worstLoss = Math.Max(worstLoss, loss);
                        loss += margin;
                        if (loss <= 0) continue;
                        cost += _heldSideWeight * loss * loss;
                        double slope = (difference > 0 ? 2 : -2) * _heldSideWeight * loss;
                        slopes[k] += slope;
                        slopes[m] -= slope;
                    }
                    double growth = lengths[k] - _heldLength;
                    worstLoss = Math.Max(worstLoss, growth);
                    growth += margin;
                    if (growth <= 0) continue;
                    cost += _heldSideWeight * growth * growth;
                    slopes[k] += 2 * _heldSideWeight * growth;
                }
                _sideLosses[i / 4] = worstLoss;
                _worstSideLoss = Math.Max(_worstSideLoss, worstLoss);
                for (int k = 0; k < 4; k++)
                {
                    int a = _quads[i + k];
                    int b = _quads[i + (k + 1) % 4];
                    for (int d = 0; d < 3; d++)
                    {
                        double x = slopes[k] / squares[k] * vectors[3 * k + d];
                        g[a + d] -= x;
                        g[b + d] += x;
                    }
                }
            }
            return cost;
        }
        /// <summary>
        /// Adds the derivatives of the cost by the vectors from a to b and from b to c.
        /// </summary>
        private void Pull(int a, int b, int c, double ux, double uy, double uz, double vx, double vy, double vz)
        {
            double[] g = _gradient;
            g[a] -= ux; g[a + 1] -= uy; g[a + 2] -= uz;
            g[b] += ux - vx; g[b + 1] += uy - vy; g[b + 2] += uz - vz;
            g[c] += vx; g[c + 1] += vy; g[c + 2] += vz;
        }
        private double AddCorners()
        {
            double cost = 0;
            _worstCorner = 1;
            double[] p = _points;
            for (int i = 0, k = 0; i < _corners.Count; i += 3, k++)
            {
                // The corner turns from the node after it to the node before
                int a = _corners[i];
                int b = _corners[i + 1];
                int c = _corners[i + 2];
                double nx = _orientation * _normals[b], ny = _orientation * _normals[b + 1], nz = _orientation * _normals[b + 2];
                double ux = p[c] - p[b], uy = p[c + 1] - p[b + 1], uz = p[c + 2] - p[b + 2];
                double vx = p[a] - p[b], vy = p[a + 1] - p[b + 1], vz = p[a + 2] - p[b + 2];
                double uu = ux * ux + uy * uy + uz * uz;
                double vv = vx * vx + vy * vy + vz * vz;
                double length = Math.Sqrt(uu * vv);
                double cosine = (ux * vx + uy * vy + uz * vz) / length;
                double miss = cosine - _cornerCosines[k];
                cost += _cornerWeights[k] * miss * miss;
                double w = 2 * _cornerWeights[k] * miss;
                double missLoss = Math.Abs(miss) - _heldMisses[k];
                if (missLoss > 0)
                {
                    cost += HeldMissWeight * missLoss * missLoss;
                    w += (miss > 0 ? 2 : -2) * HeldMissWeight * missLoss;
                }
                double cu = -w * cosine / uu, cv = -w * cosine / vv, cc = w / length;
                double sine = ((uy * vz - uz * vy) * nx + (uz * vx - ux * vz) * ny + (ux * vy - uy * vx) * nz) / length;
                double corner = _cornerScales[k] * sine;
                _cornerSizes[k] = corner;
                _worstCorner = Math.Min(_worstCorner, corner);
                double weak = Math.Max(0, WeakCorner - corner);
                double held = Math.Max(0, _heldCorner + _cornerShifts[k] - corner);
                double sc = 0;
                if (weak > 0 || held > 0)
                {
                    cost += WeakCornerWeight * weak * weak + _heldCornerWeight * held * held;
                    double s = -2 * _cornerScales[k] * (WeakCornerWeight * weak + _heldCornerWeight * held);
                    cu -= s * sine / uu;
                    cv -= s * sine / vv;
                    sc = s / length;
                }
                double gux = cu * ux + cc * vx + sc * (vy * nz - vz * ny);
                double guy = cu * uy + cc * vy + sc * (vz * nx - vx * nz);
                double guz = cu * uz + cc * vz + sc * (vx * ny - vy * nx);
                double gvx = cv * vx + cc * ux + sc * (ny * uz - nz * uy);
                double gvy = cv * vy + cc * uy + sc * (nz * ux - nx * uz);
                double gvz = cv * vz + cc * uz + sc * (nx * uy - ny * ux);
                double[] g = _gradient;
                g[c] += gux; g[c + 1] += guy; g[c + 2] += guz;
                g[a] += gvx; g[a + 1] += gvy; g[a + 2] += gvz;
                g[b] -= gux + gvx; g[b + 1] -= guy + gvy; g[b + 2] -= guz + gvz;
            }
            return cost;
        }
    }
}
