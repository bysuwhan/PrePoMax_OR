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
using CaeMesh;
using CaeModel;
using CaeGlobals;
using FileInOut.Output.Calculix;

namespace FileInOut.Input
{
    // Turns the kept spring and mass elements on single nodes into springs and masses of the model where all elements, sets and
    // sections of one item are found and nothing else uses them. The elements of these items are numbered anew when the model is
    // written, so this is done only where no element stays kept with an id of its own
    internal class InpPointElementReader
    {
        private class KeywordData
        {
            public string[] DataSet;
            public InpKeywordLine Line;
            public int[] ElementIds;
            public HashSet<string> UsedNames;
        }


        // Variables                                                                                                                
        private const int MaxItems = 50;
        private const double Tolerance = 1E-6;
        private const string AllElementsEnding = "_All";
        private FeMesh _mesh;
        private readonly ModelSpaceEnum _modelSpace;
        private readonly IDictionary<string, FeReferencePoint> _referencePoints;
        private readonly InpKeptElements _keptElements;
        private readonly List<CalculixUserKeyword> _userKeywords;
        private readonly HashSet<int> _itemElementIds;
        private readonly HashSet<CalculixUserKeyword> _itemKeywords;
        private readonly List<string> _createdNodeSetNames;
        private readonly Dictionary<CalculixUserKeyword, KeywordData> _keywordData;


        // Constructors                                                                                                             
        public InpPointElementReader(FeMesh mesh, ModelSpaceEnum modelSpace,
                                     IDictionary<string, FeReferencePoint> referencePoints, InpKeptElements keptElements,
                                     List<CalculixUserKeyword> userKeywords)
        {
            _mesh = mesh;
            _modelSpace = modelSpace;
            _referencePoints = referencePoints;
            _keptElements = keptElements;
            _userKeywords = userKeywords;
            _itemElementIds = new HashSet<int>();
            _itemKeywords = new HashSet<CalculixUserKeyword>();
            _createdNodeSetNames = new List<string>();
            _keywordData = new Dictionary<CalculixUserKeyword, KeywordData>();
        }


        // Methods                                                                                                                  
        // The masses are read before the steps, because the loads act on them
        public Dictionary<string, string> ReadMasses(IDictionary<string, Section> sections, IEnumerable<string[]> stepDataSets)
        {
            // *Element, Type=Mass, Elset=PM_NID_28
            // 17, 28
            // *Elset, Elset=PM_All
            // 17, 18
            // *Mass, Elset=PM_NID_28
            // 1E-05
            Dictionary<string, string> setSectionNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (_keptElements.Count == 0 || _modelSpace.IsTwoD()) return setSectionNames;
            List<InpKeywordLine> elementLines = GetElementLines("MASS");
            if (elementLines.Count == 0) return setSectionNames;
            // The masses of one item have a common set; a mass element without it is an item of its own
            List<string> setNames = _keptElements.SetNames.Where(
                name => name.EndsWith(AllElementsEnding, StringComparison.OrdinalIgnoreCase)).ToList();
            setNames.AddRange(elementLines.Select(line => line.Get("ELSET")).Where(name => name != null));
            if (setNames.Count > MaxItems * MaxItems) return setSectionNames;
            HashSet<string> stepTexts = GetUsedNames(stepDataSets);
            Dictionary<int, int> nodeCount = _keptElements.GetNodeIds("MASS").GroupBy(id => id).ToDictionary(
                                             group => group.Key, group => group.Count());
            //
            foreach (string setName in setNames.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                List<string[]> sectionDataSets;
                List<CalculixUserKeyword> keywords;
                HashSet<int> elementIds;
                if (setSectionNames.Count >= MaxItems || !_keptElements.TryGetSet(setName, out elementIds) ||
                    !TryGetItemKeywords(elementIds, "MASS", "*MASS", out keywords, out sectionDataSets)) continue;
                //
                string name = GetItemName(setName, sections);
                bool isNameKept = string.Equals(name + AllElementsEnding, setName, StringComparison.OrdinalIgnoreCase);
                // The loads find the masses by the names of their sets, which are written from the name of the section
                if (name == null || _keptElements.SetNames.Any(item => stepTexts.Contains(item) &&
                    IsSetInItem(item, elementIds) &&
                    !(isNameKept && string.Equals(item, setName, StringComparison.OrdinalIgnoreCase))))
                    continue;
                //
                double[] masses;
                int[] nodeIds = elementIds.Select(id => _keptElements.GetNodeId(id)).ToArray();
                if (!TryGetValues(sectionDataSets, 1, out masses) || masses.Distinct().Count() != 1 || masses[0] <= 0 ||
                    nodeIds.Any(id => nodeCount[id] > 1 || !_mesh.Nodes.ContainsKey(id) || IsReferencePointNode(id))) continue;
                //
                sections.Add(name, new PointMassSection(name, GetNodeSetName(nodeIds), RegionTypeEnum.NodeSetName, masses[0],
                                                        false));
                AddItem(elementIds, keywords);
                setSectionNames.Add(setName, name);
            }
            if (!Finish())
            {
                foreach (string name in setSectionNames.Values) sections.Remove(name);
                setSectionNames.Clear();
            }
            return setSectionNames;
        }
        // The springs are read after the mesh is in the model, which gives the areas of the nodes
        public void ReadSprings(FeModel model)
        {
            // *Element, Type=SPRING1, Elset=PS_All
            // 17, 1
            // *Elset, Elset=PS_DOF_1
            // 17
            // *Spring, Elset=PS_DOF_1
            // 1
            // 1000.
            if (_keptElements.Count == 0) return;
            _mesh = model.Mesh;
            List<string> names = new List<string>();
            List<InpKeywordLine> elementLines = GetElementLines("SPRING1");
            if (_modelSpace == ModelSpaceEnum.Axisymmetric || elementLines.Count == 0 || elementLines.Count > MaxItems) return;
            //
            bool twoD = _modelSpace.IsTwoD();
            foreach (InpKeywordLine elementLine in elementLines)
            {
                HashSet<int> elementIds;
                List<string[]> sectionDataSets;
                List<CalculixUserKeyword> keywords;
                string setName = elementLine.Get("ELSET");
                if (!_keptElements.TryGetSet(setName, out elementIds) ||
                    !TryGetItemKeywords(elementIds, "SPRING1", "*SPRING", out keywords, out sectionDataSets)) continue;
                //
                string name = GetItemName(setName, model.Constraints);
                Dictionary<int, double[]> nodeStiffnesses = GetNodeStiffnesses(sectionDataSets, twoD);
                if (name == null || nodeStiffnesses == null) continue;
                //
                SpringConstraint spring = GetPointSpring(name, nodeStiffnesses, twoD) ??
                                          GetSurfaceSpring(name, nodeStiffnesses, model, twoD);
                if (spring == null) continue;
                model.Constraints.Add(name, spring);
                AddItem(elementIds, keywords);
                names.Add(name);
            }
            if (!Finish())
            {
                foreach (string name in names) model.Constraints.Remove(name);
            }
        }
        private SpringConstraint GetPointSpring(string name, Dictionary<int, double[]> nodeStiffnesses, bool twoD)
        {
            double[] k = nodeStiffnesses.First().Value;
            if (nodeStiffnesses.Values.Any(item => !item.SequenceEqual(k))) return null;
            //
            string regionName;
            RegionTypeEnum regionType;
            int[] nodeIds = nodeStiffnesses.Keys.ToArray();
            string referencePointName = _referencePoints.Values.FirstOrDefault(
                                        point => nodeIds.Length == 1 && point.RefNodeId == nodeIds[0])?.Name;
            if (referencePointName != null)
            {
                regionName = referencePointName;
                regionType = RegionTypeEnum.ReferencePointName;
            }
            else
            {
                if (nodeIds.Any(id => !_mesh.Nodes.ContainsKey(id))) return null;
                regionName = GetNodeSetName(nodeIds);
                regionType = RegionTypeEnum.NodeSetName;
            }
            PointSpring spring = new PointSpring(name, regionName, regionType, twoD, true);
            SetStiffness(spring, k);
            return spring;
        }
        private SpringConstraint GetSurfaceSpring(string name, Dictionary<int, double[]> nodeStiffnesses, FeModel model, bool twoD)
        {
            double[] sum = new double[3];
            foreach (var entry in nodeStiffnesses)
            {
                for (int i = 0; i < 3; i++) sum[i] += entry.Value[i];
            }
            foreach (var entry in _mesh.Surfaces)
            {
                FeNodeSet nodeSet;
                if (entry.Value.Type != FeSurfaceType.Element || !entry.Value.Valid || entry.Value.NodeSetName == null ||
                    !_mesh.NodeSets.TryGetValue(entry.Value.NodeSetName, out nodeSet) ||
                    !nodeStiffnesses.Keys.All(nodeSet.Labels.Contains)) continue;
                //
                SurfaceSpring spring = new SurfaceSpring(name, entry.Key, RegionTypeEnum.SurfaceName, twoD, true);
                SetStiffness(spring, sum);
                Dictionary<int, PointSpringData> nodeSpring;
                try
                {
                    nodeSpring = model.GetPointSpringsFromSurfaceSpring(spring).ToDictionary(item => item.NodeId);
                }
                catch (Exception) { continue; }
                if (nodeSpring.Count == nodeStiffnesses.Count && nodeStiffnesses.All(
                    item => nodeSpring.ContainsKey(item.Key) && AreEqual(nodeSpring[item.Key], item.Value, sum))) return spring;
            }
            return null;
        }
        private static bool AreEqual(PointSpringData spring, double[] stiffness, double[] sum)
        {
            double[] springStiffness = new double[3];
            int[] directions = spring.GetSpringDirections();
            double[] values = spring.GetSpringStiffnessValues();
            for (int i = 0; i < directions.Length; i++) springStiffness[directions[i] - 1] = values[i];
            return Enumerable.Range(0, 3).All(i => Math.Abs(springStiffness[i] - stiffness[i]) <=
                                                   Tolerance * Math.Max(Math.Abs(stiffness[i]), Tolerance * sum[i]));
        }
        private static void SetStiffness(SpringConstraint spring, double[] k)
        {
            spring.K1.SetEquationFromValue(k[0]);
            spring.K2.SetEquationFromValue(k[1]);
            if (k[2] != 0) spring.K3.SetEquationFromValue(k[2]);
        }
        private Dictionary<int, double[]> GetNodeStiffnesses(List<string[]> sectionDataSets, bool twoD)
        {
            double[] values;
            Dictionary<int, double[]> nodeStiffnesses = new Dictionary<int, double[]>();
            if (!TryGetValues(sectionDataSets, 2, out values)) return null;
            //
            for (int i = 0; i < sectionDataSets.Count; i++)
            {
                int dof;
                HashSet<int> elementIds;
                string[] fields = InpKeywordLine.SplitDataLine(sectionDataSets[i][1]);
                if (fields.Skip(1).Any(field => field.Length > 0) || !int.TryParse(fields[0], out dof) || dof < 1 ||
                    dof > (twoD ? 2 : 3) || values[i] <= 0) return null;
                _keptElements.TryGetSet(new InpKeywordLine(sectionDataSets[i][0]).Get("ELSET"), out elementIds);
                foreach (int elementId in elementIds)
                {
                    double[] k;
                    int nodeId = _keptElements.GetNodeId(elementId);
                    if (!nodeStiffnesses.TryGetValue(nodeId, out k))
                    {
                        k = new double[3];
                        nodeStiffnesses.Add(nodeId, k);
                    }
                    if (k[dof - 1] != 0) return null;
                    k[dof - 1] = values[i];
                }
            }
            return nodeStiffnesses;
        }
        // Returns the only value on the given last line of the sections
        private static bool TryGetValues(List<string[]> sectionDataSets, int numOfLines, out double[] values)
        {
            values = null;
            List<double> valuesList = new List<double>();
            foreach (string[] dataSet in sectionDataSets)
            {
                if (dataSet.Length != numOfLines + 1 ||
                    new InpKeywordLine(dataSet[0]).GetOptionTextsExcept(new string[] { "ELSET" }).Length > 0) return false;
                string[] fields = InpKeywordLine.SplitDataLine(dataSet[numOfLines]);
                if (fields[0].Length == 0 || fields.Skip(1).Any(field => field.Length > 0)) return false;
                try { valuesList.Add(InpKeywordLine.ParseDouble(fields[0])); }
                catch (FormatException) { return false; }
            }
            values = valuesList.ToArray();
            return values.Length > 0;
        }
        // Finds the elements, the sets and the sections of an item. Every element has one section, and no other keyword uses them.
        private bool TryGetItemKeywords(HashSet<int> elementIds, string type, string sectionKeyword,
                                        out List<CalculixUserKeyword> keywords, out List<string[]> sectionDataSets)
        {
            keywords = new List<CalculixUserKeyword>();
            sectionDataSets = new List<string[]>();
            if (elementIds.Count == 0 || elementIds.Any(id => _keptElements.GetNodeId(id) <= 0 || _itemElementIds.Contains(id)))
                return false;
            //
            HashSet<string> itemSetNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string setName in _keptElements.SetNames)
            {
                HashSet<int> set;
                _keptElements.TryGetSet(setName, out set);
                if (!set.Overlaps(elementIds)) continue;
                if (!set.IsSubsetOf(elementIds) || _mesh.ElementSets.ContainsKey(setName) ||
                    _mesh.Parts.ContainsKey(setName)) return false;
                itemSetNames.Add(setName);
            }
            //
            int numOfElements = 0;
            HashSet<int> sectionElementIds = new HashSet<int>();
            foreach (CalculixUserKeyword userKeyword in _userKeywords)
            {
                KeywordData data = GetKeywordData(userKeyword);
                string[] dataSet = data.DataSet;
                InpKeywordLine line = data.Line;
                if (line.Keyword == "*ELEMENT")
                {
                    int[] ids = data.ElementIds;
                    int count = ids.Count(elementIds.Contains);
                    if (count == 0) continue;
                    if (count < ids.Length || line.GetUpper("TYPE") != type) return false;
                    numOfElements += count;
                    keywords.Add(userKeyword);
                }
                else if (line.Keyword == "*ELSET" && itemSetNames.Contains(line.Get("ELSET") ?? "")) keywords.Add(userKeyword);
                else if (line.Keyword == sectionKeyword && itemSetNames.Contains(line.Get("ELSET") ?? ""))
                {
                    HashSet<int> set;
                    _keptElements.TryGetSet(line.Get("ELSET"), out set);
                    if (sectionElementIds.Overlaps(set)) return false;
                    sectionElementIds.UnionWith(set);
                    sectionDataSets.Add(dataSet);
                    keywords.Add(userKeyword);
                }
                else if (itemSetNames.Any(data.UsedNames.Contains)) return false;
            }
            return numOfElements == elementIds.Count && sectionElementIds.SetEquals(elementIds);
        }
        private void AddItem(HashSet<int> elementIds, List<CalculixUserKeyword> keywords)
        {
            _itemElementIds.UnionWith(elementIds);
            _itemKeywords.UnionWith(keywords);
        }
        private bool Finish()
        {
            bool isComplete = _itemElementIds.Count == _keptElements.Count;
            if (isComplete)
            {
                _userKeywords.RemoveAll(_itemKeywords.Contains);
                _keptElements.Clear();
            }
            else
            {
                foreach (string name in _createdNodeSetNames) _mesh.NodeSets.Remove(name);
            }
            _itemElementIds.Clear();
            _itemKeywords.Clear();
            _createdNodeSetNames.Clear();
            return isComplete;
        }
        private bool IsSetInItem(string setName, HashSet<int> elementIds)
        {
            HashSet<int> set;
            return _keptElements.TryGetSet(setName, out set) && set.Overlaps(elementIds);
        }
        private static string GetItemName<T>(string setName, IDictionary<string, T> items)
        {
            string name = setName;
            if (name.EndsWith(AllElementsEnding, StringComparison.OrdinalIgnoreCase))
                name = name.Substring(0, name.Length - AllElementsEnding.Length);
            return NamedClass.CheckNameError(name, null) != null || items.ContainsKey(name) ? null : name;
        }
        private List<InpKeywordLine> GetElementLines(string type)
        {
            return _userKeywords.Select(userKeyword => new InpKeywordLine(userKeyword.FirstLine)).Where(
                   line => line.Keyword == "*ELEMENT" && line.GetUpper("TYPE") == type && line.Get("ELSET") != null).ToList();
        }
        // Every item looks through all user keywords
        private KeywordData GetKeywordData(CalculixUserKeyword userKeyword)
        {
            KeywordData data;
            if (_keywordData.TryGetValue(userKeyword, out data)) return data;
            //
            data = new KeywordData();
            data.DataSet = userKeyword.Data.Split(new string[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries);
            data.Line = new InpKeywordLine(data.DataSet[0]);
            if (data.Line.Keyword == "*ELEMENT") data.ElementIds = InpKeptElements.GetElementIds(data.DataSet);
            else data.UsedNames = GetUsedNames(new string[][] { data.DataSet });
            _keywordData.Add(userKeyword, data);
            return data;
        }
        private static HashSet<string> GetUsedNames(IEnumerable<string[]> dataSets)
        {
            HashSet<string> names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string line in dataSets.SelectMany(dataSet => dataSet))
            {
                foreach (string field in line.Split(',', '=')) names.Add(field.Trim());
            }
            return names;
        }
        private bool IsReferencePointNode(int nodeId)
        {
            return _referencePoints.Values.Any(point => point.RefNodeId == nodeId || point.RotNodeId == nodeId);
        }
        private string GetNodeSetName(int[] nodeIds)
        {
            Array.Sort(nodeIds);
            foreach (var entry in _mesh.NodeSets)
            {
                if (!entry.Value.Internal && entry.Value.Labels.SequenceEqual(nodeIds)) return entry.Key;
            }
            string name = _mesh.NodeSets.GetNextNumberedKey("Auto_created");
            _mesh.AddNodeSet(new FeNodeSet(name, nodeIds));
            _createdNodeSetNames.Add(name);
            return name;
        }
    }
}
