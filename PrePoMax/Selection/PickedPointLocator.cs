// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

using CaeGlobals;
using CaeMesh;
using System;
using System.Collections.Generic;
using System.Linq;

namespace PrePoMax
{
    /// <summary>
    /// Measures how far a point is from the surface, the model edges and the vertices of the active parts of a mesh. It
    /// reads the mesh and not the view, so hidden parts and an exploded view do not change the answer.
    /// </summary>
    public class PickedPointLocator
    {
        // A chord of a curved surface leaves it by at most this part of its radius, for elements spanning up to 60 deg
        private const double _maxChordHeightFactor = 0.15;
        private const double _relativeTolerance = 1E-4;
        private const double _maxPrecisionFactor = 1E-2;


        // Variables                                                                                                                
        private readonly FeMesh _mesh;
        private readonly double _size;
        private readonly Dictionary<int, PartSurface> _partSurfaces;
        private readonly double _sizeOfAllParts;
        private readonly Dictionary<int, PartSurface> _inactiveSurfaces;


        // Properties                                                                                                               
        public double Tolerance { get { return _relativeTolerance * _size; } }


        // Constructors                                                                                                             
        public PickedPointLocator(FeMesh mesh)
        {
            _mesh = mesh;
            _partSurfaces = new Dictionary<int, PartSurface>();
            _inactiveSurfaces = new Dictionary<int, PartSurface>();
            //
            BoundingBox box = new BoundingBox();
            BoundingBox boxOfAllParts = new BoundingBox();
            foreach (var entry in mesh.Parts)
            {
                if (entry.Value is CompoundGeometryPart) continue;
                if (entry.Value.Visualization == null || entry.Value.Visualization.Cells == null) continue;
                //
                PartSurface surface = new PartSurface(mesh, entry.Value);
                if (surface.IsEmpty) continue;
                boxOfAllParts.IncludeBox(surface.Box);
                if (!entry.Value.Active)
                {
                    _inactiveSurfaces.Add(entry.Value.PartId, surface);
                    continue;
                }
                //
                _partSurfaces.Add(entry.Value.PartId, surface);
                box.IncludeBox(surface.Box);
            }
            _size = _partSurfaces.Count > 0 ? box.GetDiagonal() : 0;
            _sizeOfAllParts = _partSurfaces.Count + _inactiveSurfaces.Count > 0 ? boxOfAllParts.GetDiagonal() : 0;
        }


        // Methods                                                                                                                  
        public bool IsOnInactivePart(SelectionNodeMouse pick, double distance)
        {
            // Another part that touches the place says nothing about the part the point was picked on
            PartSurface surface;
            if (distance == 0 || pick.PartIds == null || pick.PartIds.Length != 1 ||
                !_inactiveSurfaces.TryGetValue(pick.PartIds[0], out surface)) return false;
            //
            double[] point = GetUnexplodedPoint(pick);
            double tolerance = GetTolerance(pick, _sizeOfAllParts);
            double surfaceDistance = surface.GetDistance(point, tolerance, out _);
            return surfaceDistance <= tolerance + surface.GetChordHeight(point, surfaceDistance, tolerance,
                                                                         _maxChordHeightFactor);
        }
        private static double GetTolerance(SelectionNodeMouse pick, double size)
        {
            return _relativeTolerance * size + Math.Min(Math.Max(pick.Precision, 0), _maxPrecisionFactor * size);
        }
        // The distance to the item the pick asks for, or zero when the point still lies on it, and what it lies on
        public double GetDistance(SelectionNodeMouse pick, vtkSelectItem selectItem, out string itemName,
                                  out PickedPlace place)
        {
            place = null;
            double[] point = GetUnexplodedPoint(pick);
            double tolerance = GetTolerance(pick, _size);
            itemName = "surface";
            //
            double distance = double.MaxValue;
            double[] closestTriangle = null;
            PartSurface closestSurface = null;
            foreach (var surface in GetSurfacesByDistance(pick, point))
            {
                if (surface.GetBoxDistance(point) > distance) continue;
                //
                double[] triangle;
                double surfaceDistance = surface.GetDistance(point, tolerance, out triangle);
                if (surfaceDistance >= distance) continue;
                //
                distance = surfaceDistance;
                closestTriangle = triangle;
                closestSurface = surface;
            }
            if (closestSurface == null) return double.MaxValue;
            //
            if (distance > tolerance)
            {
                double chordHeight = closestSurface.GetChordHeight(point, distance, tolerance, _maxChordHeightFactor);
                if (distance > tolerance + chordHeight)
                {
                    // The part is still the picked one wherever its surface went, unless there is another to be taken
                    if (IsPartPick(pick, selectItem) && (_partSurfaces.Count == 1 || IsInsideOnlyOne(point))) return 0;
                    return distance;
                }
                tolerance = Math.Max(tolerance, distance);
            }
            //
            // Any place on a part picks the part
            if (IsPartPick(pick, selectItem)) return 0;
            //
            if (pick.SelectBy == vtkSelectBy.Geometry) place = GetPlace(pick, point, closestSurface, closestTriangle);
            else
            {
                // Beside an edge either of its two faces can be taken
                bool facePick = pick.SelectBy == vtkSelectBy.Surface || pick.SelectBy == vtkSelectBy.SurfaceAngle ||
                                pick.SelectBy == vtkSelectBy.GeometrySurface ||
                                pick.SelectBy == vtkSelectBy.GeometrySurfaceAngle;
                string kindName = !facePick ? pick.SelectBy.ToString() :
                                  closestSurface.GetEdgeDistance(point) <= tolerance ? "edge" : "surface";
                place = new PickedPlace(pick.PickedPoint, kindName, PartSurface.GetNormal(closestTriangle));
            }
            if (place != null && pick.SelectBy == vtkSelectBy.Node) place.NodePoint = closestSurface.GetClosestNodePoint(point);
            //
            double itemDistance;
            if (pick.SelectBy == vtkSelectBy.GeometryVertex)
            {
                itemName = "vertex";
                itemDistance = closestSurface.GetVertexDistance(point);
                return itemDistance > 2 * tolerance ? itemDistance : 0;
            }
            else if (pick.SelectBy == vtkSelectBy.Edge || pick.SelectBy == vtkSelectBy.EdgeAngle ||
                     pick.SelectBy == vtkSelectBy.GeometryEdge || pick.SelectBy == vtkSelectBy.GeometryEdgeAngle)
            {
                itemName = "edge";
                itemDistance = closestSurface.GetEdgeDistance(point);
                double side = PartSurface.GetLongestSide(closestTriangle);
                place.EdgeDistance = itemDistance;
                place.EdgeTolerance = tolerance + _maxChordHeightFactor * side;
                // An edge is picked by a click near it, which can be anywhere on the element beside the edge
                return itemDistance > tolerance + side ? itemDistance : 0;
            }
            return 0;
        }
        // The same order as in FeMesh.GetGeometryIdByPrecision
        private static PickedPlace GetPlace(SelectionNodeMouse pick, double[] point, PartSurface surface, double[] triangle)
        {
            string kindName = "surface";
            if (surface.GetVertexDistance(point) < pick.Precision) kindName = "vertex";
            else if (surface.GetEdgeDistance(point) < pick.Precision) kindName = "edge";
            return new PickedPlace(pick.PickedPoint, kindName, PartSurface.GetNormal(triangle));
        }
        private static bool IsPartPick(SelectionNodeMouse pick, vtkSelectItem selectItem)
        {
            return selectItem == vtkSelectItem.Part || pick.SelectBy == vtkSelectBy.Part ||
                   pick.SelectBy == vtkSelectBy.GeometryPart;
        }
        private bool IsInsideOnlyOne(double[] point)
        {
            int count = 0;
            foreach (var entry in _partSurfaces)
            {
                if (entry.Value.GetBoxDistance(point) == 0) count++;
            }
            return count == 1;
        }
        private static double[] GetUnexplodedPoint(SelectionNodeMouse pick)
        {
            double[] point = pick.PickedPoint.ToArray();
            if (pick.PartOffsets != null && pick.PartOffsets.Length == 1 && pick.PartOffsets[0] != null)
            {
                for (int i = 0; i < 3; i++) point[i] -= pick.PartOffsets[0][i];
            }
            return point;
        }
        private List<PartSurface> GetSurfacesByDistance(SelectionNodeMouse pick, double[] point)
        {
            List<PartSurface> surfaces = new List<PartSurface>();
            foreach (var entry in _partSurfaces)
            {
                if (pick.PartIdsGiven && pick.PartIds != null && Array.IndexOf(pick.PartIds, entry.Key) < 0) continue;
                surfaces.Add(entry.Value);
            }
            surfaces.Sort((x, y) => x.GetBoxDistance(point).CompareTo(y.GetBoxDistance(point)));
            return surfaces;
        }
    }
}
