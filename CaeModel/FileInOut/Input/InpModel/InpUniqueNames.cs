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
using CaeGlobals;
using CaeMesh;
using CaeModel;
using FileInOut.Output.Calculix;

namespace FileInOut.Input
{
    // Renames the imported items with a name the model already uses, before they are added to the model
    internal class InpUniqueNames
    {
        // Variables                                                                                                                
        private static readonly HashSet<string> _keywordsWithoutRegions = new HashSet<string>
        {
            "*STEP", "*ENDSTEP", "*STATIC", "*VISCO", "*FREQUENCY", "*COMPLEXFREQUENCY", "*BUCKLE", "*MODALDYNAMIC",
            "*MODALDYNAMICS", "*STEADYSTATEDYNAMICS", "*DYNAMIC", "*HEATTRANSFER", "*UNCOUPLEDTEMPERATURE-DISPLACEMENT",
            "*COUPLEDTEMPERATURE-DISPLACEMENT", "*CONTROLS", "*MODALDAMPING", "*DAMPING", "*NODEFILE", "*NODEOUTPUT", "*ELFILE",
            "*ELEMENTFILE", "*ELEMENTOUTPUT", "*CONTACTFILE", "*CONTACTOUTPUT", "*OUTPUT", "*PHYSICALCONSTANTS",
            "*NODEPRINT", "*ELPRINT", "*CONTACTPRINT", "*SECTIONPRINT", "*SPRING", "*MASS", "*DASHPOT", "*GAP", "*ORIENTATION",
            "*TRANSFORM", "*COUPLING", "*KINEMATIC", "*DISTRIBUTING", "*RIGIDBODY", "*BEAMSECTION", "*BEAMGENERALSECTION",
            "*FLUIDSECTION", "*PRE-TENSIONSECTION", "*AMPLITUDE"
        };
        private static readonly HashSet<string> _sectionKeywords = new HashSet<string>
        {
            "*SOLIDSECTION", "*SHELLSECTION", "*MEMBRANESECTION"
        };
        private static readonly HashSet<string> _elementConditionTypes = new HashSet<string>
        {
            "STRESS", "PLASTICSTRAIN", "SOLUTION"
        };
        private static readonly string[] _nodeKeywords = new string[] { "*BOUNDARY", "*CLOAD", "*CFLUX", "*TEMPERATURE" };
        private readonly StringComparer _comparer;
        private readonly Dictionary<RegionTypeEnum, Dictionary<string, string>> _regionNames;
        private readonly Dictionary<string, string> _amplitudeNames;
        private readonly Dictionary<string, string> _orientationNames;
        private Dictionary<string, string> _materialNames;
        private Dictionary<string, string> _interactionNames;
        // The place in the keyword that is being renamed
        private string _keyword;
        private bool _isComposite;
        private bool _isElementCondition;
        private bool _isGenerated;
        private int _numOfNodes;
        private int _numOfReadIds;
        private int _numOfTerms;


        // Constructors                                                                                                             
        public InpUniqueNames()
        {
            _comparer = StringComparer.OrdinalIgnoreCase;
            _regionNames = new Dictionary<RegionTypeEnum, Dictionary<string, string>>();
            _amplitudeNames = new Dictionary<string, string>(_comparer);
            _orientationNames = new Dictionary<string, string>(_comparer);
            _materialNames = new Dictionary<string, string>(_comparer);
            _interactionNames = new Dictionary<string, string>(_comparer);
        }


        // Methods                                                                                                                  
        public void RenameMeshItems(FeModel model, FeMesh mesh, IDictionary<string, FeReferencePoint> referencePoints)
        {
            // The names are those the mesh gets when it is added to the model, because a command history refers to them
            _regionNames[RegionTypeEnum.NodeSetName] = Rename(mesh.NodeSets, model.Mesh.NodeSets.Keys, true);
            _regionNames[RegionTypeEnum.ElementSetName] = Rename(mesh.ElementSets, model.Mesh.ElementSets.Keys, true);
            _regionNames[RegionTypeEnum.SurfaceName] = Rename(mesh.Surfaces, model.Mesh.Surfaces.Keys, true);
            _regionNames[RegionTypeEnum.PartName] = Rename(mesh.Parts, model.GetReservedPartNames(), false);
            _regionNames[RegionTypeEnum.ReferencePointName] = Rename(referencePoints, model.Mesh.ReferencePoints.Keys, false);
            //
            foreach (var entry in mesh.Surfaces)
            {
                FeSurface surface = entry.Value;
                if (surface.ElementFaces != null)
                {
                    foreach (var faceEntry in surface.ElementFaces.ToArray())
                        surface.ElementFaces[faceEntry.Key] = GetName(RegionTypeEnum.ElementSetName, faceEntry.Value);
                }
                surface.NodeSetName = GetName(RegionTypeEnum.NodeSetName, surface.NodeSetName);
                surface.CreatedFromNodeSetName = GetName(RegionTypeEnum.NodeSetName, surface.CreatedFromNodeSetName);
            }
            foreach (var entry in referencePoints) SetRegionNames(entry.Value);
        }
        public void RenameModelItems(FeModel model, IDictionary<string, Material> materials,
                                     IDictionary<string, Section> sections,
                                     IDictionary<string, Constraint> constraints,
                                     IDictionary<string, SurfaceInteraction> surfaceInteractions,
                                     IDictionary<string, ContactPair> contactPairs, IDictionary<string, Amplitude> amplitudes,
                                     IDictionary<string, Step> steps)
        {
            _materialNames = Rename(materials, model.Materials.Keys, false);
            _interactionNames = Rename(surfaceInteractions, model.SurfaceInteractions.Keys, false);
            foreach (var entry in Rename(amplitudes, model.Amplitudes.Keys, false)) _amplitudeNames.Add(entry.Key, entry.Value);
            _regionNames[RegionTypeEnum.MassSection] = Rename(sections, model.Sections.Keys, false);
            Rename(constraints, model.Constraints.Keys, false);
            _regionNames[RegionTypeEnum.ContactPair] = Rename(contactPairs, model.ContactPairs.Keys, false);
            Rename(steps, model.StepCollection.GetStepNames(), false);
            //
            string name;
            foreach (var entry in sections)
            {
                SetRegionNames(entry.Value);
                if (entry.Value.MaterialName != null && _materialNames.TryGetValue(entry.Value.MaterialName, out name))
                    entry.Value.MaterialName = name;
                if (entry.Value is CompositeShellSection composite)
                {
                    foreach (var layer in composite.Layers)
                    {
                        if (_materialNames.TryGetValue(layer.MaterialName, out name)) layer.MaterialName = name;
                    }
                }
            }
            foreach (var entry in constraints) SetRegionNames(entry.Value);
            foreach (var entry in contactPairs)
            {
                SetRegionNames(entry.Value);
                if (entry.Value.SurfaceInteractionName != null &&
                    _interactionNames.TryGetValue(entry.Value.SurfaceInteractionName, out name))
                    entry.Value.SurfaceInteractionName = name;
            }
            foreach (var entry in steps)
            {
                foreach (var historyEntry in entry.Value.HistoryOutputs) SetRegionNames(historyEntry.Value);
                foreach (var bcEntry in entry.Value.BoundaryConditions)
                {
                    SetRegionNames(bcEntry.Value);
                    if (IsRenamed(bcEntry.Value.AmplitudeName, out name)) bcEntry.Value.AmplitudeName = name;
                }
                foreach (var loadEntry in entry.Value.Loads)
                {
                    SetRegionNames(loadEntry.Value);
                    if (IsRenamed(loadEntry.Value.AmplitudeName, out name)) loadEntry.Value.AmplitudeName = name;
                    if (loadEntry.Value is FilmHeatTransfer film && IsRenamed(film.CoefficientAmplitudeName, out name))
                        film.CoefficientAmplitudeName = name;
                    if (loadEntry.Value is RadiationHeatTransfer radiation &&
                        IsRenamed(radiation.EmissivityAmplitudeName, out name))
                        radiation.EmissivityAmplitudeName = name;
                }
                foreach (var fieldEntry in entry.Value.DefinedFields)
                {
                    SetRegionNames(fieldEntry.Value);
                    if (IsRenamed(fieldEntry.Value.AmplitudeName, out name)) fieldEntry.Value.AmplitudeName = name;
                }
            }
        }
        public void RenameOrientationItems(FeModel model, IDictionary<string, CoordinateSystem> coordinateSystems,
                                           IDictionary<string, MaterialOrientation> materialOrientations,
                                           IDictionary<string, InitialCondition> initialConditions, IDictionary<string, Step> steps)
        {
            Rename(materialOrientations, model.MaterialOrientations.Keys, false);
            Rename(initialConditions, model.InitialConditions.Keys, false);
            foreach (var entry in materialOrientations) SetRegionNames(entry.Value);
            foreach (var entry in initialConditions) SetRegionNames(entry.Value);
            if (model.Mesh == null) return;
            //
            string name;
            Dictionary<string, string> systemNames = Rename(coordinateSystems, model.Mesh.CoordinateSystems.Keys, false);
            foreach (var entry in materialOrientations)
            {
                if (systemNames.TryGetValue(entry.Value.CoordinateSystemName, out name)) entry.Value.CoordinateSystemName = name;
            }
            foreach (var entry in steps)
            {
                foreach (var bcEntry in entry.Value.BoundaryConditions)
                {
                    if (systemNames.TryGetValue(bcEntry.Value.CoordinateSystemName, out name))
                        bcEntry.Value.CoordinateSystemName = name;
                }
            }
        }
        // The sets and orientations that are only in the kept user keywords
        public void RenameKeptItems(FeModel model, FeMesh mesh, IEnumerable<CalculixUserKeyword> userKeywords)
        {
            if (model.CalculixUserKeywords == null) return;
            List<CalculixUserKeyword> modelKeywords = model.CalculixUserKeywords.Values.ToList();
            RenameKeptItems(GetKeptNames(userKeywords, "NSET", "*NSET"), mesh.NodeSets.Keys,
                            model.Mesh.NodeSets.Keys.Concat(GetKeptNames(modelKeywords, "NSET", "*NSET")),
                            _regionNames[RegionTypeEnum.NodeSetName]);
            RenameKeptItems(GetKeptNames(userKeywords, "ELSET", "*ELSET", "*ELEMENT"),
                            mesh.ElementSets.Keys.Concat(mesh.Parts.Keys).Concat(_regionNames[RegionTypeEnum.PartName].Keys),
                            model.Mesh.ElementSets.Keys.Concat(GetKeptNames(modelKeywords, "ELSET", "*ELSET", "*ELEMENT")),
                            _regionNames[RegionTypeEnum.ElementSetName]);
            RenameKeptItems(GetKeptNames(userKeywords, "NAME", "*ORIENTATION"), new string[0],
                            GetKeptNames(modelKeywords, "NAME", "*ORIENTATION"), _orientationNames);
        }
        private void RenameKeptItems(IEnumerable<string> names, IEnumerable<string> meshNames, IEnumerable<string> modelNames,
                                     Dictionary<string, string> newNames)
        {
            HashSet<string> usedNames = new HashSet<string>(modelNames, _comparer);
            HashSet<string> otherNames = new HashSet<string>(names.Concat(meshNames), _comparer);
            foreach (string name in names.Distinct(_comparer).ToArray())
            {
                // The set of the mesh and its kept nodes or elements have one name
                if (!usedNames.Contains(name) || newNames.ContainsKey(name) || meshNames.Contains(name, _comparer)) continue;
                int count = 1;
                while (usedNames.Contains(name + "_Im-" + count) || otherNames.Contains(name + "_Im-" + count)) count++;
                newNames.Add(name, name + "_Im-" + count);
                otherNames.Add(name + "_Im-" + count);
            }
        }
        private static List<string> GetKeptNames(IEnumerable<CalculixUserKeyword> userKeywords, string option,
                                                 params string[] keywords)
        {
            List<string> names = new List<string>();
            foreach (CalculixUserKeyword userKeyword in userKeywords)
            {
                foreach (string line in userKeyword.Data.Split('\n'))
                {
                    if (!line.StartsWith("*") || line.StartsWith("**")) continue;
                    InpKeywordLine keywordLine = new InpKeywordLine(line);
                    if (!keywords.Contains(keywordLine.Keyword) || keywordLine.Get(option) == null) continue;
                    names.Add(keywordLine.Get(option));
                }
            }
            return names;
        }
        // The kept user keywords address the nodes and the elements by their numbers in the file
        public void RenameInUserKeywords(IEnumerable<CalculixUserKeyword> userKeywords, Dictionary<int, int> nodeIds,
                                         Dictionary<int, int> elementIds)
        {
            if (nodeIds.Count == 0 && elementIds.Count == 0 && _amplitudeNames.Count == 0 && _orientationNames.Count == 0 &&
                _materialNames.Count == 0 && _interactionNames.Count == 0 && _regionNames.Values.All(names => names.Count == 0))
                return;
            //
            foreach (var userKeyword in userKeywords)
            {
                if (userKeyword.Parent is Material || userKeyword.Parent is SurfaceInteraction) continue;
                //
                _keyword = null;
                bool isUnknown = false;
                string[] lines = userKeyword.Data.Split(new string[] { Environment.NewLine }, StringSplitOptions.None);
                for (int i = 0; i < lines.Length; i++)
                {
                    if (lines[i].StartsWith("**") || lines[i].Trim().Length == 0) continue;
                    if (lines[i][0] == '*')
                    {
                        StartKeyword(lines[i]);
                        lines[i] = GetKeywordLine(lines[i], nodeIds, elementIds);
                    }
                    else if (_keyword != null && !TryRenameDataLine(ref lines[i], nodeIds, elementIds)) isUnknown = true;
                }
                userKeyword.Data = string.Join(Environment.NewLine, lines);
                if (isUnknown)
                    InpFileReader.AddWarning("The imported mesh was renumbered or its sets were renamed, because the model " +
                                             "already has a mesh. Check the numbers and the names in the kept user keyword: " +
                                             userKeyword.FirstLine);
            }
        }
        private void StartKeyword(string line)
        {
            InpKeywordLine keywordLine = new InpKeywordLine(line);
            _keyword = keywordLine.Keyword;
            _isComposite = keywordLine.Has("COMPOSITE");
            _isGenerated = keywordLine.Has("GENERATE");
            _isElementCondition = _elementConditionTypes.Contains(keywordLine.GetUpper("TYPE") ?? "");
            _numOfNodes = InpKeptElements.GetNumOfNodes(line);
            _numOfReadIds = 0;
            _numOfTerms = 0;
        }
        private bool TryRenameDataLine(ref string line, Dictionary<int, int> nodeIds, Dictionary<int, int> elementIds)
        {
            if (_keywordsWithoutRegions.Contains(_keyword)) return true;
            string[] fields = line.Split(',');
            if (_sectionKeywords.Contains(_keyword))
            {
                if (!_isComposite) return true;
                if (fields.Length > 2) fields[2] = " " + GetNewName(_materialNames, fields[2].Trim());
                if (fields.Length > 3) fields[3] = " " + GetNewName(_orientationNames, fields[3].Trim());
            }
            else if (_keyword == "*ELEMENT")
            {
                for (int i = 0; i < fields.Length; i++)
                {
                    if (fields[i].Trim().Length == 0) continue;
                    fields[i] = GetNewId(fields[i], _numOfReadIds == 0 ? elementIds : nodeIds);
                    _numOfReadIds++;
                }
                if (_numOfReadIds > _numOfNodes) _numOfReadIds = 0;
            }
            else if ((_keyword == "*NSET" || _keyword == "*ELSET") && !_isGenerated)
            {
                bool isNode = _keyword == "*NSET";
                for (int i = 0; i < fields.Length; i++)
                    fields[i] = (i == 0 ? "" : " ") + GetRegion(fields[i].Trim(), isNode, isNode ? nodeIds : elementIds);
            }
            else if (_keyword == "*EQUATION")
            {
                if (_numOfTerms == 0)
                {
                    int.TryParse(fields[0], out _numOfTerms);
                    return _numOfTerms > 0;
                }
                for (int i = 0; i + 2 < fields.Length && _numOfTerms > 0; i += 3)
                {
                    fields[i] = (i == 0 ? "" : " ") + GetRegion(fields[i].Trim(), true, nodeIds);
                    _numOfTerms--;
                }
            }
            else if (_keyword == "*MPC")
            {
                for (int i = 0; i < fields.Length; i++) fields[i] = GetNewId(fields[i], nodeIds);
            }
            else if (_keyword == "*TIE" || _keyword == "*CONTACTPAIR")
            {
                for (int i = 0; i < fields.Length; i++)
                    fields[i] = (i == 0 ? "" : " ") + GetName(RegionTypeEnum.SurfaceName, fields[i].Trim());
            }
            else if (_keyword == "*INITIALCONDITIONS" || InpConditionReader.IsConditionKeyword(_keyword))
            {
                bool isNode = _keyword == "*INITIALCONDITIONS" ? !_isElementCondition : _nodeKeywords.Contains(_keyword);
                fields[0] = GetRegion(fields[0].Trim(), isNode, isNode ? nodeIds : elementIds);
            }
            else return false;
            //
            line = string.Join(",", fields);
            return true;
        }
        private static string GetNewId(string field, Dictionary<int, int> ids)
        {
            int id;
            int newId;
            if (!int.TryParse(field, out id) || !ids.TryGetValue(id, out newId)) return field;
            return field.StartsWith(" ") ? " " + newId : newId.ToString();
        }
        private string GetRegion(string region, bool isNode, Dictionary<int, int> ids)
        {
            int id;
            int newId;
            if (int.TryParse(region, out id)) return ids.TryGetValue(id, out newId) ? newId.ToString() : region;
            if (isNode) return GetName(RegionTypeEnum.NodeSetName, region);
            string name = GetElementSetName(region);
            return name == region ? GetName(RegionTypeEnum.SurfaceName, region) : name;
        }
        private string GetElementSetName(string name)
        {
            string newName = GetName(RegionTypeEnum.ElementSetName, name);
            return newName == name ? GetName(RegionTypeEnum.PartName, name) : newName;
        }
        private string GetKeywordLine(string line, Dictionary<int, int> nodeIds, Dictionary<int, int> elementIds)
        {
            string[] fields = line.Split(',');
            for (int i = 1; i < fields.Length; i++)
            {
                int index = fields[i].IndexOf('=');
                if (index < 0) continue;
                //
                string option = InpKeywordLine.Normalize(fields[i].Substring(0, index));
                string name = fields[i].Substring(index + 1).Trim();
                string newName = name;
                if (option == "NSET" || option == "ADJUST") newName = GetName(RegionTypeEnum.NodeSetName, name);
                else if (option == "REFNODE" || option == "ROTNODE" || option == "NODE") newName = GetRegion(name, true, nodeIds);
                else if (option == "ELEMENT") newName = GetNewId(name, elementIds);
                else if (option == "MATERIAL") newName = GetNewName(_materialNames, name);
                else if (option == "INTERACTION") newName = GetNewName(_interactionNames, name);
                else if (option == "ORIENTATION" || (option == "NAME" && _keyword == "*ORIENTATION"))
                    newName = GetNewName(_orientationNames, name);
                else if (option == "ELSET") newName = GetElementSetName(name);
                else if (option == "SURFACE" || option == "MASTER" || option == "SLAVE")
                    newName = GetName(RegionTypeEnum.SurfaceName, name);
                else if (option.EndsWith("AMPLITUDE") && IsRenamed(name, out string amplitudeName)) newName = amplitudeName;
                if (newName != name) fields[i] = fields[i].Substring(0, index + 1) + newName;
            }
            return string.Join(",", fields);
        }
        private bool IsRenamed(string amplitudeName, out string name)
        {
            name = null;
            return amplitudeName != null && _amplitudeNames.TryGetValue(amplitudeName, out name);
        }
        private string GetName(RegionTypeEnum regionType, string name)
        {
            Dictionary<string, string> names;
            if (name == null || !_regionNames.TryGetValue(regionType, out names)) return name;
            return GetNewName(names, name);
        }
        private static string GetNewName(Dictionary<string, string> names, string name)
        {
            return names.TryGetValue(name, out string newName) ? newName : name;
        }
        private void SetRegionNames(object item)
        {
            if (item is IMultiRegion region) region.RegionName = GetName(region.RegionType, region.RegionName);
            if (item is IMasterSlaveMultiRegion regions)
            {
                regions.MasterRegionName = GetName(regions.MasterRegionType, regions.MasterRegionName);
                regions.SlaveRegionName = GetName(regions.SlaveRegionType, regions.SlaveRegionName);
            }
        }
        private Dictionary<string, string> Rename<T>(IDictionary<string, T> items, IEnumerable<string> modelNames,
                                                     bool isMeshSet) where T : NamedClass
        {
            int count = 1;
            HashSet<string> names = new HashSet<string>(modelNames, _comparer);
            Dictionary<string, string> newNames = new Dictionary<string, string>(_comparer);
            KeyValuePair<string, T>[] entries = items.ToArray();
            foreach (var entry in entries)
            {
                string name = entry.Key;
                if (names.Contains(name))
                {
                    if (isMeshSet)
                    {
                        while (names.Contains(name + "_Im-" + count) || items.ContainsKey(name + "_Im-" + count)) count++;
                        name += "_Im-" + count;
                    }
                    else name = names.GetNextNumberedKey(NamedClass.GetNameWithoutLastValue(name));
                    newNames.Add(entry.Key, name);
                }
                names.Add(name);
            }
            if (newNames.Count == 0) return newNames;
            // The order of the items is kept
            items.Clear();
            foreach (var entry in entries)
            {
                if (newNames.TryGetValue(entry.Key, out string name)) entry.Value.Name = name;
                items.Add(entry.Value.Name, entry.Value);
            }
            return newNames;
        }
    }
}
