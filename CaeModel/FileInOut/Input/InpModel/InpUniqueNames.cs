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
            "*ELEMENTFILE", "*ELEMENTOUTPUT", "*CONTACTFILE", "*CONTACTOUTPUT", "*OUTPUT", "*PHYSICALCONSTANTS"
        };
        private static readonly string[] _nodeKeywords = new string[] { "*BOUNDARY", "*CLOAD", "*CFLUX", "*TEMPERATURE" };
        private readonly StringComparer _comparer;
        private readonly Dictionary<RegionTypeEnum, Dictionary<string, string>> _regionNames;
        private readonly Dictionary<string, string> _amplitudeNames;


        // Constructors                                                                                                             
        public InpUniqueNames()
        {
            _comparer = StringComparer.OrdinalIgnoreCase;
            _regionNames = new Dictionary<RegionTypeEnum, Dictionary<string, string>>();
            _amplitudeNames = new Dictionary<string, string>(_comparer);
        }


        // Methods                                                                                                                  
        public void RenameMeshItems(FeModel model, FeMesh mesh, IDictionary<string, FeReferencePoint> referencePoints)
        {
            string[] modelNames = model.GetReservedPartNames().ToArray();
            string[] names = modelNames.Concat(mesh.GetAllMeshEntityNames()).ToArray();
            _regionNames[RegionTypeEnum.NodeSetName] = Rename(mesh.NodeSets, model.Mesh.NodeSets.Keys, names, "_Im");
            _regionNames[RegionTypeEnum.ElementSetName] = Rename(mesh.ElementSets, model.Mesh.ElementSets.Keys, names, "_Im");
            _regionNames[RegionTypeEnum.SurfaceName] = Rename(mesh.Surfaces, model.Mesh.Surfaces.Keys, names, "_Im");
            _regionNames[RegionTypeEnum.PartName] = Rename(mesh.Parts, modelNames, names.Concat(mesh.Parts.Keys), null);
            _regionNames[RegionTypeEnum.ReferencePointName] = Rename(referencePoints, model.Mesh.ReferencePoints.Keys, names,
                                                                     null);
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
            Dictionary<string, string> materialNames = Rename(materials, model.Materials.Keys, materials.Keys, null);
            Dictionary<string, string> interactionNames = Rename(surfaceInteractions, model.SurfaceInteractions.Keys,
                                                                 surfaceInteractions.Keys, null);
            foreach (var entry in Rename(amplitudes, model.Amplitudes.Keys, amplitudes.Keys, null))
                _amplitudeNames.Add(entry.Key, entry.Value);
            Rename(sections, model.Sections.Keys, sections.Keys, null);
            Rename(constraints, model.Constraints.Keys, constraints.Keys, null);
            Rename(contactPairs, model.ContactPairs.Keys, contactPairs.Keys, null);
            Rename(steps, model.StepCollection.GetStepNames(), steps.Keys, null);
            //
            string name;
            foreach (var entry in sections)
            {
                SetRegionNames(entry.Value);
                if (entry.Value.MaterialName != null && materialNames.TryGetValue(entry.Value.MaterialName, out name))
                    entry.Value.MaterialName = name;
            }
            foreach (var entry in constraints) SetRegionNames(entry.Value);
            foreach (var entry in contactPairs)
            {
                SetRegionNames(entry.Value);
                if (entry.Value.SurfaceInteractionName != null &&
                    interactionNames.TryGetValue(entry.Value.SurfaceInteractionName, out name))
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
        // The kept user keywords address the nodes and the elements by their numbers in the file
        public void RenameInUserKeywords(IEnumerable<CalculixUserKeyword> userKeywords, Dictionary<int, int> nodeIds,
                                         Dictionary<int, int> elementIds)
        {
            if (nodeIds == null && elementIds == null && _amplitudeNames.Count == 0 &&
                _regionNames.Values.All(names => names.Count == 0)) return;
            //
            foreach (var userKeyword in userKeywords)
            {
                if (userKeyword.Parent is Material || userKeyword.Parent is SurfaceInteraction) continue;
                //
                bool isUnknown = false;
                string keyword = null;
                string[] lines = userKeyword.Data.Split(new string[] { Environment.NewLine }, StringSplitOptions.None);
                for (int i = 0; i < lines.Length; i++)
                {
                    if (lines[i].StartsWith("**") || lines[i].Trim().Length == 0) continue;
                    if (lines[i][0] == '*')
                    {
                        keyword = InpKeywordLine.Normalize(lines[i].Split(',')[0]);
                        lines[i] = GetKeywordLine(lines[i]);
                    }
                    else if (keyword == null || _keywordsWithoutRegions.Contains(keyword)) continue;
                    else if (InpConditionReader.IsConditionKeyword(keyword))
                    {
                        bool isNode = _nodeKeywords.Contains(keyword);
                        int index = lines[i].IndexOf(',');
                        if (index < 0) index = lines[i].Length;
                        lines[i] = GetRegion(lines[i].Substring(0, index).Trim(), isNode, isNode ? nodeIds : elementIds) +
                                   lines[i].Substring(index);
                    }
                    else isUnknown = true;
                }
                userKeyword.Data = string.Join(Environment.NewLine, lines);
                if (isUnknown)
                    InpFileReader.AddWarning("The imported mesh was renumbered or its sets were renamed, because the model " +
                                             "already has a mesh. Check the numbers and the names in the kept user keyword: " +
                                             userKeyword.FirstLine);
            }
        }
        private string GetRegion(string region, bool isNode, Dictionary<int, int> ids)
        {
            int id;
            int newId;
            if (int.TryParse(region, out id)) return ids != null && ids.TryGetValue(id, out newId) ? newId.ToString() : region;
            if (isNode) return GetName(RegionTypeEnum.NodeSetName, region);
            string name = GetName(RegionTypeEnum.ElementSetName, region);
            if (name == region) name = GetName(RegionTypeEnum.PartName, region);
            return name == region ? GetName(RegionTypeEnum.SurfaceName, region) : name;
        }
        private string GetKeywordLine(string line)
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
                if (option == "NSET") newName = GetName(RegionTypeEnum.NodeSetName, name);
                else if (option == "ELSET") newName = GetName(RegionTypeEnum.ElementSetName, name);
                else if (option == "SURFACE") newName = GetName(RegionTypeEnum.SurfaceName, name);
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
                                                     IEnumerable<string> usedNames, string suffix) where T : NamedClass
        {
            HashSet<string> taken = new HashSet<string>(modelNames, _comparer);
            HashSet<string> used = new HashSet<string>(usedNames, _comparer);
            used.UnionWith(taken);
            Dictionary<string, string> newNames = new Dictionary<string, string>(_comparer);
            KeyValuePair<string, T>[] entries = items.ToArray();
            foreach (var entry in entries)
            {
                if (!taken.Contains(entry.Key)) continue;
                string baseName = suffix == null ? NamedClass.GetNameWithoutLastValue(entry.Key) : entry.Key + suffix;
                string name = used.GetNextNumberedKey(baseName);
                used.Add(name);
                newNames.Add(entry.Key, name);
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
