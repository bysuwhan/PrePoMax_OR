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
using CaeModel;
using PrePoMax.Commands;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace PrePoMax
{
    // The picks that no longer lie on the model after its geometry or its mesh changed
    public partial class Controller
    {
        private const int _maxNumOfListedMovedPicks = 10;


        // Variables                                                                                                                
        private const string _partTakenText = ", whose place was taken by another part";
        private bool _checkMovedPicks;
        private Dictionary<string, PickedPlace> _placesBeforeRegeneration;
        private Dictionary<string, List<double[]>> _numberedPointsBeforeRegeneration;
        private Dictionary<ViewGeometryModelResults, Dictionary<int, PartShape>> _shapesBeforeRegeneration;
        private readonly HashSet<string> _reportedMovedPicks = new HashSet<string>();
        private readonly List<string> _movedPicksOfCommands = new List<string>();


        // Methods                                                                                                                  
        /// <summary>
        /// Called once a regeneration, an undo, a script or a remeshing is complete, never in the middle of it. The
        /// items keep the region found closest to the picked point. A pick is reported once, and again by the next
        /// regeneration of the whole history.
        /// </summary>
        public void WarnAboutMovedPicks()
        {
            if (!_checkMovedPicks || _commands.IsReplayingHistory || _commands.IsCommandRecordingSuppressed) return;
            _checkMovedPicks = false;
            // Without its files the model lacks the geometry, which the regeneration reports as its error
            if (_commands.UnreadInputFiles.Length > 0)
            {
                _commands.ForgetUnreadInputFiles();
                ForgetRegionsBeforeRegeneration();
                return;
            }
            // The check only informs, so an error in it does not fail the operation that has just been completed
            try
            {
                ReportMovedPicks();
            }
            catch (Exception ex)
            {
                _form.WriteDataToOutput("Warning: The picked regions could not be checked: " + ex.Message);
            }
            finally
            {
                ForgetRegionsBeforeRegeneration();
            }
        }
        private void ForgetRegionsBeforeRegeneration()
        {
            _placesBeforeRegeneration = null;
            _numberedPointsBeforeRegeneration = null;
            _shapesBeforeRegeneration = null;
        }
        private void ReportMovedPicks()
        {
            Dictionary<string, PickedPlace> places;
            Dictionary<string, string> movedPicks = GetMovedPicks(out places);
            foreach (var description in _movedPicksOfCommands) movedPicks[description] = description;
            foreach (var entry in GetRenumberedItems().Concat(GetItemsOfOtherNumbers()))
            {
                if (!movedPicks.ContainsKey(entry.Value)) movedPicks.Add(entry.Value, entry.Value);
            }
            string newParts = GetNewPartsWithoutMesh();
            string[] descriptions = movedPicks.Where(entry => !_reportedMovedPicks.Contains(entry.Key))
                                              .Select(entry => entry.Value + GetUsersOfRegion(entry.Value)).ToArray();
            _reportedMovedPicks.Clear();
            _reportedMovedPicks.UnionWith(movedPicks.Keys);
            _movedPicksOfCommands.Clear();
            if (descriptions.Length == 0)
            {
                if (newParts != null) MessageBoxes.ShowWarning(newParts);
                return;
            }
            //
            string message = "The model changed, and the items below may no longer use the region they were made for. " +
                             "Each uses the region closest to its picked point, or the same ids as before. " +
                             "Check these items:" +
                             Environment.NewLine + Environment.NewLine;
            string allDescriptions = string.Join(Environment.NewLine, descriptions);
            if (descriptions.Length > _maxNumOfListedMovedPicks)
            {
                _form.WriteDataToOutput(message + allDescriptions);
                message += string.Join(Environment.NewLine, descriptions.Take(_maxNumOfListedMovedPicks)) +
                           Environment.NewLine + Environment.NewLine + "and " +
                           (descriptions.Length - _maxNumOfListedMovedPicks) + " more, listed in the output window.";
            }
            else
            {
                if (MessageBoxes.Mode == MessageBoxModeEnum.Interactive)
                    _form.WriteDataToOutput(message + allDescriptions);
                message += allDescriptions;
            }
            if (newParts != null) message += Environment.NewLine + Environment.NewLine + newParts;
            MessageBoxes.ShowWarning(message);
        }
        private void RememberRegionsBeforeRegeneration()
        {
            // The picks of the commands are measured only while they are replayed
            _reportedMovedPicks.RemoveWhere(description => !description.StartsWith("Command "));
            _movedPicksOfCommands.Clear();
            _checkMovedPicks = true;
            ForgetRegionsBeforeRegeneration();
            if (_model == null || _model.Mesh == null) return;
            //
            try
            {
                // A pick that is just as far off its region after the regeneration did not move
                _reportedMovedPicks.UnionWith(GetMovedPicks(out _placesBeforeRegeneration).Keys);
                _numberedPointsBeforeRegeneration = GetNumberedPoints();
                _shapesBeforeRegeneration = GetPartShapes();
            }
            catch (Exception ex)
            {
                ForgetRegionsBeforeRegeneration();
                _form.WriteDataToOutput("Warning: The picked regions could not be compared: " + ex.Message);
            }
        }
        // The other numbers of a mesh made anew are seen also outside a regeneration
        private void RememberNumberedPointsBeforeMeshing()
        {
            if (_numberedPointsBeforeRegeneration != null || _model == null || _model.Mesh == null) return;
            //
            try
            {
                _numberedPointsBeforeRegeneration = GetNumberedPoints();
                _checkMovedPicks = true;
            }
            catch (Exception ex)
            {
                _form.WriteDataToOutput("Warning: The numbered regions could not be compared: " + ex.Message);
            }
        }
        private Dictionary<string, string> GetMovedPicks(out Dictionary<string, PickedPlace> places)
        {
            places = new Dictionary<string, PickedPlace>();
            Dictionary<string, string> movedPicks = new Dictionary<string, string>();
            if (_model == null) return movedPicks;
            //
            Dictionary<ViewGeometryModelResults, PickedPointLocator> locators =
                new Dictionary<ViewGeometryModelResults, PickedPointLocator>();
            foreach (var entry in GetItemSelections())
            {
                string description = GetMovedPicksOfItem(entry.Key, entry.Value, locators, places);
                if (description != null) movedPicks.Add(description, description);
            }
            return movedPicks;
        }
        private string GetMovedPicksOfItem(string itemName, IEnumerable<Selection> selections,
                                           Dictionary<ViewGeometryModelResults, PickedPointLocator> locators,
                                           Dictionary<string, PickedPlace> places)
        {
            int pickId = 0;
            List<string> reasons = new List<string>();
            double maxDistance = 0;
            foreach (var selection in selections)
            {
                PickedPointLocator locator = null;
                foreach (var pick in selection.Nodes.OfType<SelectionNodeMouse>())
                {
                    if (pick.PickedPoint == null) continue;
                    if (locator == null && !TryGetPickedPointLocator(selection, locators, out locator)) break;
                    //
                    string closestName;
                    PickedPlace place;
                    double distance = locator.GetDistance(pick, selection.SelectItem, out closestName, out place);
                    string key = itemName + "|" + pickId++;
                    if (place != null) places.Add(key, place);
                    //
                    string reason = null;
                    // An item of an inactive part is shown as invalid until the part is active again
                    if (locator.IsOnInactivePart(pick, distance)) continue;
                    if (distance == double.MaxValue) reason = "is on no active part";
                    else if (distance > 0)
                    {
                        reason = "is " + FormatPickValue(distance) + " " + _model.UnitSystem.LengthUnitAbbreviation +
                                 " from the closest " + closestName;
                    }
                    else if (place != null) reason = GetPlaceChange(key, place, locator.Tolerance);
                    if (reason == null) continue;
                    // The farthest point is the one described
                    reason = "the point (" + string.Join(", ", pick.PickedPoint.Select(FormatPickValue)) + ") " + reason;
                    if (distance > maxDistance) reasons.Insert(0, reason);
                    else reasons.Add(reason);
                    maxDistance = Math.Max(distance, maxDistance);
                }
            }
            if (reasons.Count == 0) return null;
            //
            string description = itemName + ": " + reasons[0];
            if (reasons.Count > 1) description += ", and " + (reasons.Count - 1) + " more of its points changed";
            return description;
        }
        // The geometry a command works on is there only until the command changes it
        internal void CheckPicksOfCommand(string commandName, ICommandWithSelections command)
        {
            try
            {
                string description = GetMovedPicksOfItem("Command " + commandName, command.GetSelections().Where(x => x != null),
                                                         new Dictionary<ViewGeometryModelResults, PickedPointLocator>(),
                                                         new Dictionary<string, PickedPlace>());
                if (description == null) return;
                _movedPicksOfCommands.Add(description);
                _checkMovedPicks = true;
            }
            catch (Exception ex)
            {
                _form.WriteDataToOutput("Warning: The picks of the command " + commandName + " could not be checked: " +
                                        ex.Message);
            }
        }
        // An item that uses a node set, an element set or a surface by its name goes with it
        private string GetUsersOfRegion(string description)
        {
            RegionTypeEnum regionType;
            if (description.StartsWith("Node set ")) regionType = RegionTypeEnum.NodeSetName;
            else if (description.StartsWith("Element set ")) regionType = RegionTypeEnum.ElementSetName;
            else if (description.StartsWith("Surface ")) regionType = RegionTypeEnum.SurfaceName;
            else return "";
            //
            string regionName = description.Substring(0, description.IndexOf(": ")).Split(new char[] { ' ' }).Last();
            string[] users = GetItems().Where(entry => UsesRegion(entry.Value, regionType, regionName))
                                       .Select(entry => entry.Key).ToArray();
            return users.Length == 0 ? "" : " (used by " + string.Join("; ", users) + ")";
        }
        private static bool UsesRegion(NamedClass item, RegionTypeEnum regionType, string regionName)
        {
            if (item is IMultiRegion region && region.RegionType == regionType && region.RegionName == regionName) return true;
            return item is IMasterSlaveMultiRegion regions &&
                   ((regions.MasterRegionType == regionType && regions.MasterRegionName == regionName) ||
                    (regions.SlaveRegionType == regionType && regions.SlaveRegionName == regionName));
        }
        private string GetNewPartsWithoutMesh()
        {
            if (_shapesBeforeRegeneration == null || _model == null || _model.Geometry == null || _model.Mesh == null)
                return null;
            //
            HashSet<string> namesBefore =
                _shapesBeforeRegeneration[ViewGeometryModelResults.Geometry].Values.Select(shape => shape.Name).ToHashSet();
            if (namesBefore.Count == 0 || !namesBefore.All(name => _model.Mesh.Parts.ContainsKey(name))) return null;
            //
            string[] newNames = GetPartShapes(_model.Geometry).Values.Select(shape => shape.Name)
                                .Where(name => !namesBefore.Contains(name) && !_model.Mesh.Parts.ContainsKey(name)).ToArray();
            if (newNames.Length == 0) return null;
            return "The geometry has " + (newNames.Length == 1 ? "the new part " : "the new parts ") +
                   string.Join(", ", newNames) + ", which the history does not mesh.";
        }
        private string GetPlaceChange(string key, PickedPlace place, double tolerance)
        {
            PickedPlace placeBefore;
            if (_placesBeforeRegeneration == null || !_placesBeforeRegeneration.TryGetValue(key, out placeBefore) ||
                !place.HasSamePoint(placeBefore)) return null;
            //
            if (place.KindName != placeBefore.KindName)
                return "was on " + GetWithArticle(placeBefore.KindName) + " and is now on " + GetWithArticle(place.KindName);
            if (place.FacesAnotherWay(placeBefore)) return "is now on a surface that faces another way";
            if (place.EdgeDistance > placeBefore.EdgeDistance + Math.Max(place.EdgeTolerance, placeBefore.EdgeTolerance))
            {
                return "is now " + FormatPickValue(place.EdgeDistance) + " " + _model.UnitSystem.LengthUnitAbbreviation +
                       " from the closest edge";
            }
            double nodeShift = place.GetNodeShift(placeBefore);
            if (nodeShift > tolerance)
            {
                return "now gives a node " + FormatPickValue(nodeShift) + " " + _model.UnitSystem.LengthUnitAbbreviation +
                       " from the one it gave before";
            }
            return null;
        }
        private static string GetWithArticle(string kindName)
        {
            return (kindName == "edge" ? "an " : "a ") + kindName;
        }
        // Geometry ids count the faces, edges and vertices of a part, so they name others once the counts change
        private Dictionary<string, string> GetRenumberedItems()
        {
            Dictionary<string, string> renumberedItems = new Dictionary<string, string>();
            if (_shapesBeforeRegeneration == null || _model == null) return renumberedItems;
            //
            Dictionary<ViewGeometryModelResults, Dictionary<int, PartShape>> shapes = GetPartShapes();
            Dictionary<ViewGeometryModelResults, Dictionary<int, string>> changes =
                new Dictionary<ViewGeometryModelResults, Dictionary<int, string>>();
            foreach (var entry in shapes) changes.Add(entry.Key, GetPartChanges(_shapesBeforeRegeneration[entry.Key], entry.Value));
            if (changes.Values.All(change => change.Count == 0)) return renumberedItems;
            //
            foreach (var entry in GetItemSelections())
            {
                string change = null;
                foreach (var selection in entry.Value)
                {
                    Dictionary<int, string> partChanges;
                    if (!changes.TryGetValue(GetSelectionView(selection), out partChanges)) continue;
                    //
                    foreach (var entryPart in GetPartIdsNamedBySelection(selection))
                    {
                        string partChange;
                        if (change != null || !partChanges.TryGetValue(entryPart.Key, out partChange)) continue;
                        if (entryPart.Value || partChange.EndsWith(_partTakenText)) change = partChange;
                    }
                }
                if (change != null) renumberedItems.Add(entry.Key, entry.Key + ": " + change);
            }
            // A region can also be the name of a part
            foreach (var entry in GetPartNameRegions())
            {
                PartShape shape = shapes[ViewGeometryModelResults.Model].Values.FirstOrDefault(x => x.Name == entry.Value);
                if (shape == null) continue;
                int partId = shapes[ViewGeometryModelResults.Model].First(x => x.Value == shape).Key;
                string change;
                if (changes[ViewGeometryModelResults.Model].TryGetValue(partId, out change) && change.EndsWith(_partTakenText))
                    renumberedItems[entry.Key] = entry.Key + ": " + change;
            }
            return renumberedItems;
        }
        // The points of the nodes and elements an item is selected by, whose numbers another mesh gives to others
        private Dictionary<string, List<double[]>> GetNumberedPoints()
        {
            Dictionary<string, List<double[]>> numberedPoints = new Dictionary<string, List<double[]>>();
            foreach (var entry in GetItemSelections())
            {
                List<double[]> points = new List<double[]>();
                foreach (var selection in entry.Value)
                {
                    if (GetSelectionView(selection) != ViewGeometryModelResults.Model) continue;
                    //
                    bool nodes = selection.SelectItem == vtkSelectItem.Node;
                    if (!nodes && selection.SelectItem != vtkSelectItem.Element &&
                        selection.SelectItem != vtkSelectItem.Surface) continue;
                    //
                    foreach (var node in selection.Nodes.OfType<SelectionNodeIds>())
                    {
                        if (node.IsGeometryBased || node.SelectAll || node.ItemIds == null) continue;
                        //
                        foreach (var id in node.ItemIds)
                        {
                            if (nodes) points.Add(GetNodePoint(id));
                            else points.Add(GetElementPoint(selection.SelectItem == vtkSelectItem.Surface ? id / 10 : id));
                        }
                    }
                }
                if (points.Count > 0) numberedPoints.Add(entry.Key, points);
            }
            return numberedPoints;
        }
        private double[] GetNodePoint(int nodeId)
        {
            FeNode node;
            return _model.Mesh.Nodes.TryGetValue(nodeId, out node) ? node.Coor : null;
        }
        private double[] GetElementPoint(int elementId)
        {
            FeElement element;
            if (!_model.Mesh.Elements.TryGetValue(elementId, out element)) return null;
            //
            double[] center = new double[3];
            foreach (var nodeId in element.NodeIds)
            {
                double[] point = GetNodePoint(nodeId);
                if (point == null) return null;
                for (int i = 0; i < 3; i++) center[i] += point[i] / element.NodeIds.Length;
            }
            return center;
        }
        private Dictionary<string, string> GetItemsOfOtherNumbers()
        {
            Dictionary<string, string> items = new Dictionary<string, string>();
            if (_numberedPointsBeforeRegeneration == null || _model == null || _model.Mesh == null) return items;
            //
            double tolerance = new PickedPointLocator(_model.Mesh).Tolerance;
            foreach (var entry in GetNumberedPoints())
            {
                List<double[]> pointsBefore;
                if (!_numberedPointsBeforeRegeneration.TryGetValue(entry.Key, out pointsBefore) ||
                    pointsBefore.Count != entry.Value.Count) continue;
                //
                int count = 0;
                for (int i = 0; i < pointsBefore.Count; i++)
                {
                    if (pointsBefore[i] == null) continue;
                    if (entry.Value[i] == null || GetDistance(pointsBefore[i], entry.Value[i]) > tolerance) count++;
                }
                if (count > 0)
                {
                    items.Add(entry.Key, entry.Key + ": is selected by numbers, and " + count + " of the " +
                                         pointsBefore.Count + " numbers moved or no longer exist in the new mesh");
                }
            }
            return items;
        }
        private static double GetDistance(double[] point1, double[] point2)
        {
            return Math.Sqrt(Math.Pow(point1[0] - point2[0], 2) + Math.Pow(point1[1] - point2[1], 2) +
                             Math.Pow(point1[2] - point2[2], 2));
        }
        private static Dictionary<int, string> GetPartChanges(Dictionary<int, PartShape> shapesBefore,
                                                              Dictionary<int, PartShape> shapes)
        {
            Dictionary<int, string> changes = new Dictionary<int, string>();
            foreach (var entry in shapes)
            {
                PartShape shapeBefore;
                if (!shapesBefore.TryGetValue(entry.Key, out shapeBefore) || shapeBefore.IsSame(entry.Value)) continue;
                //
                bool isAnotherPart = shapesBefore.Any(x => x.Key != entry.Key && x.Value.IsSame(entry.Value)) ||
                                     shapes.Any(x => x.Key != entry.Key && x.Value.IsSame(shapeBefore));
                if (isAnotherPart) changes.Add(entry.Key, "uses the part " + entry.Value.Name + _partTakenText);
                else if (!shapeBefore.HasSameNumbers(entry.Value))
                {
                    string text = "is selected by ids on the part " + entry.Value.Name + ", whose faces, edges or vertices " +
                                  "were renumbered";
                    if (shapeBefore.NumOfFaces != entry.Value.NumOfFaces)
                        text += " (" + shapeBefore.NumOfFaces + " faces before, " + entry.Value.NumOfFaces + " now)";
                    changes.Add(entry.Key, text);
                }
            }
            return changes;
        }
        // The parts a selection names, with true for those it names by the number of a face, an edge or a vertex
        private static Dictionary<int, bool> GetPartIdsNamedBySelection(Selection selection)
        {
            Dictionary<int, bool> partIds = new Dictionary<int, bool>();
            foreach (var node in selection.Nodes)
            {
                if (node is SelectionNodeIds nodeIds && nodeIds.IsGeometryBased && !nodeIds.SelectAll && nodeIds.ItemIds != null)
                {
                    foreach (var geometryId in nodeIds.ItemIds)
                    {
                        int[] itemTypePartIds = FeMesh.GetItemTypePartIdsFromGeometryId(geometryId);
                        bool isPart = itemTypePartIds[1] == (int)GeometryType.Part;
                        partIds[itemTypePartIds[2]] = !isPart || (partIds.ContainsKey(itemTypePartIds[2]) &&
                                                                  partIds[itemTypePartIds[2]]);
                    }
                }
                else if (node is SelectionNodeMouse nodeMouse && nodeMouse.PartIdsGiven && nodeMouse.PartIds != null &&
                         nodeMouse.PartIds.Length == 1 && !partIds.ContainsKey(nodeMouse.PartIds[0]))
                    partIds.Add(nodeMouse.PartIds[0], false);
            }
            return partIds;
        }
        private Dictionary<ViewGeometryModelResults, Dictionary<int, PartShape>> GetPartShapes()
        {
            Dictionary<ViewGeometryModelResults, Dictionary<int, PartShape>> shapes =
                new Dictionary<ViewGeometryModelResults, Dictionary<int, PartShape>>();
            shapes.Add(ViewGeometryModelResults.Geometry, GetPartShapes(_model.Geometry));
            shapes.Add(ViewGeometryModelResults.Model, GetPartShapes(_model.Mesh));
            return shapes;
        }
        private static Dictionary<int, PartShape> GetPartShapes(FeMesh mesh)
        {
            Dictionary<int, PartShape> shapes = new Dictionary<int, PartShape>();
            if (mesh == null) return shapes;
            //
            foreach (var entry in mesh.Parts)
            {
                if (entry.Value is CompoundGeometryPart || entry.Value.Visualization == null) continue;
                shapes.Add(entry.Value.PartId, new PartShape(entry.Value));
            }
            return shapes;
        }
        private static string FormatPickValue(double value)
        {
            return value.ToString("G4", CultureInfo.InvariantCulture);
        }
        private bool TryGetPickedPointLocator(Selection selection,
                                              Dictionary<ViewGeometryModelResults, PickedPointLocator> locators,
                                              out PickedPointLocator locator)
        {
            ViewGeometryModelResults view = GetSelectionView(selection);
            if (!locators.TryGetValue(view, out locator))
            {
                FeMesh mesh = null;
                if (view == ViewGeometryModelResults.Geometry) mesh = _model.Geometry;
                else if (view == ViewGeometryModelResults.Model) mesh = _model.Mesh;
                //
                if (mesh != null) locator = new PickedPointLocator(mesh);
                locators.Add(view, locator);
            }
            return locator != null;
        }
        private Dictionary<string, NamedClass> GetItems()
        {
            Dictionary<string, NamedClass> items = new Dictionary<string, NamedClass>();
            if (_model.Geometry != null) AddItems(items, "Mesh setup item", _model.Geometry.MeshSetupItems);
            if (_model.Mesh != null)
            {
                AddItems(items, "Node set", _model.Mesh.NodeSets);
                AddItems(items, "Element set", _model.Mesh.ElementSets);
                AddItems(items, "Surface", _model.Mesh.Surfaces);
                AddItems(items, "Reference point", _model.Mesh.ReferencePoints);
                AddItems(items, "Coordinate system", _model.Mesh.CoordinateSystems);
            }
            AddItems(items, "Section", _model.Sections);
            AddItems(items, "Material orientation", _model.MaterialOrientations);
            AddItems(items, "Constraint", _model.Constraints);
            AddItems(items, "Contact pair", _model.ContactPairs);
            AddItems(items, "Initial condition", _model.InitialConditions);
            foreach (var step in _model.StepCollection.StepsList)
            {
                AddItems(items, step.Name + ", history output", step.HistoryOutputs);
                AddItems(items, step.Name + ", boundary condition", step.BoundaryConditions);
                AddItems(items, step.Name + ", load", step.Loads);
                AddItems(items, step.Name + ", defined field", step.DefinedFields);
            }
            return items;
        }
        private Dictionary<string, string> GetPartNameRegions()
        {
            Dictionary<string, string> regions = new Dictionary<string, string>();
            foreach (var section in _model.Sections.Values)
            {
                if (section.Active && section.RegionType == RegionTypeEnum.PartName)
                    regions["Section " + section.Name] = section.RegionName;
            }
            foreach (var initialCondition in _model.InitialConditions.Values)
            {
                if (initialCondition.Active && initialCondition.RegionType == RegionTypeEnum.PartName)
                    regions["Initial condition " + initialCondition.Name] = initialCondition.RegionName;
            }
            return regions;
        }
        private static void AddItems<T>(Dictionary<string, NamedClass> items, string typeName,
                                        IDictionary<string, T> itemsToAdd) where T : NamedClass
        {
            foreach (var entry in itemsToAdd)
            {
                NamedClass item = entry.Value;
                if (!item.Internal && item.Active) items[typeName + " " + item.Name] = item;
            }
        }
        private Dictionary<string, List<Selection>> GetItemSelections()
        {
            Dictionary<string, List<Selection>> itemSelections = new Dictionary<string, List<Selection>>();
            foreach (var entry in GetItems())
            {
                NamedClass item = entry.Value;
                List<Selection> selections = new List<Selection>();
                if (item is FeNodeSet nodeSet) selections.Add(nodeSet.CreationData);
                else if (item is FeElementSet elementSet) selections.Add(elementSet.CreationData);
                else if (item is FeSurface surface) selections.Add(surface.CreationData);
                else if (item is MeshSetupItem meshSetupItem) selections.Add(meshSetupItem.CreationData);
                else if (item is CoordinateSystem coordinateSystem)
                {
                    selections.Add(coordinateSystem.CenterCreationData);
                    selections.Add(coordinateSystem.PointXCreationData);
                    selections.Add(coordinateSystem.PointXYCreationData);
                }
                if (item is Joint joint) selections.Add(joint.CenterCreationData);
                if (item is IMultiRegion multiRegion) selections.Add(multiRegion.CreationData);
                if (item is IMasterSlaveMultiRegion masterSlaveMultiRegion)
                {
                    selections.Add(masterSlaveMultiRegion.MasterCreationData);
                    selections.Add(masterSlaveMultiRegion.SlaveCreationData);
                }
                selections = selections.Where(selection => selection != null).Distinct().ToList();
                if (selections.Count > 0) itemSelections.Add(entry.Key, selections);
            }
            return itemSelections;
        }
    }
}
