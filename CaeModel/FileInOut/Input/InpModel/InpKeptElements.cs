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
using FileInOut.Output.Calculix;

namespace FileInOut.Input
{
    // The elements without a counterpart in the model, such as springs, masses and gaps. They stay user keywords together with
    // their sets and sections.
    internal class InpKeptElements
    {
        // Variables                                                                                                                
        private const int NumOfIdsInLine = 16;
        // The elements with more nodes than one can be continued in the next line
        private static readonly Dictionary<string, int> _numOfNodes = new Dictionary<string, int>
        {
            { "MASS", 1 }, { "SPRING1", 1 }, { "DCOUP3D", 1 }, { "SPRING2", 2 }, { "SPRINGA", 2 }, { "GAPUNI", 2 }, { "D", 3 },
            { "B21", 2 }, { "B31", 2 }, { "B31R", 2 }, { "T2D2", 2 }, { "T3D2", 2 }, { "T3D3", 3 },
            { "B22", 3 }, { "B32", 3 }, { "B32R", 3 }
        };
        private readonly HashSet<int> _ids;
        // The nodes of the elements with one node
        private readonly Dictionary<int, int> _nodeIds;
        private readonly Dictionary<int, string> _types;
        private readonly Dictionary<string, HashSet<int>> _sets;


        // Properties                                                                                                               
        public int Count { get { return _ids.Count; } }
        public string[] SetNames { get { return _sets.Keys.ToArray(); } }


        // Constructors                                                                                                             
        public InpKeptElements()
        {
            _ids = new HashSet<int>();
            _nodeIds = new Dictionary<int, int>();
            _types = new Dictionary<int, string>();
            _sets = new Dictionary<string, HashSet<int>>(StringComparer.OrdinalIgnoreCase);
        }


        // Methods                                                                                                                  
        public void AddElements(string[] dataSet)
        {
            InpKeywordLine keywordLine = new InpKeywordLine(dataSet[0]);
            string type = keywordLine.GetUpper("TYPE") ?? "";
            List<int[]> elements = GetElements(dataSet);
            foreach (int[] element in elements)
            {
                _ids.Add(element[0]);
                _types[element[0]] = type;
                if (element.Length == 2) _nodeIds[element[0]] = element[1];
            }
            if (keywordLine.Get("ELSET") != null) AddSet(keywordLine.Get("ELSET"), elements.Select(element => element[0]));
        }
        public static int[] GetElementIds(string[] dataSet)
        {
            return GetElements(dataSet).Select(element => element[0]).ToArray();
        }
        // Returns 0 when the elements are not continued in the next line
        public static int GetNumOfNodes(string line)
        {
            int numOfNodes;
            _numOfNodes.TryGetValue(new InpKeywordLine(line).GetUpper("TYPE") ?? "", out numOfNodes);
            return numOfNodes;
        }
        public void RenumberNodes(Dictionary<int, int> nodeIds)
        {
            int newId;
            foreach (int id in _nodeIds.Keys.ToArray())
            {
                if (nodeIds.TryGetValue(_nodeIds[id], out newId)) _nodeIds[id] = newId;
            }
        }
        // The new numbers of the elements that have the number of another element
        public Dictionary<int, int> GetNewIds(HashSet<int> usedIds)
        {
            Dictionary<int, int> newIds = new Dictionary<int, int>();
            if (!_ids.Overlaps(usedIds)) return newIds;
            //
            int maxId = Math.Max(_ids.Max(), usedIds.Max());
            foreach (int id in _ids.Where(usedIds.Contains).OrderBy(id => id)) newIds.Add(id, ++maxId);
            return newIds;
        }
        private static List<int[]> GetElements(string[] dataSet)
        {
            // *Element, Type=SPRING1, Elset=PS_All
            // 17, 1
            int numOfNodes = GetNumOfNodes(dataSet[0]);
            //
            int id;
            List<int> element = null;
            List<int[]> elements = new List<int[]>();
            foreach (string line in dataSet.Skip(1))
            {
                if (element == null) element = new List<int>();
                foreach (string field in InpKeywordLine.SplitDataLine(line))
                {
                    if (int.TryParse(field, out id)) element.Add(id);
                }
                if (element.Count == 0 || element.Count <= numOfNodes) continue;
                elements.Add(element.ToArray());
                element = null;
            }
            return elements;
        }
        public int GetNodeId(int elementId)
        {
            int nodeId;
            return _nodeIds.TryGetValue(elementId, out nodeId) ? nodeId : -1;
        }
        public int[] GetNodeIds(string type)
        {
            return _nodeIds.Where(entry => _types[entry.Key] == type).Select(entry => entry.Value).ToArray();
        }
        public void Clear()
        {
            _ids.Clear();
            _nodeIds.Clear();
            _types.Clear();
            _sets.Clear();
        }
        public bool TryGetSet(string name, out HashSet<int> ids)
        {
            ids = null;
            return name != null && _sets.TryGetValue(name, out ids);
        }
        // Returns the ids of the set that belong to the mesh; the solver adds the ids kept as a user keyword to them
        public int[] KeepSet(string name, int[] ids, List<CalculixUserKeyword> userKeywords)
        {
            if (_ids.Count == 0 || name == null || ids == null) return ids;
            //
            int[] keptIds = ids.Where(_ids.Contains).Distinct().ToArray();
            if (keptIds.Length == 0) return ids;
            //
            AddSet(name, keptIds);
            userKeywords.Add(GetSetKeyword("*Elset, Elset=" + name, keptIds));
            return ids.Where(id => !_ids.Contains(id)).ToArray();
        }
        public static CalculixUserKeyword GetSetKeyword(string line, int[] ids)
        {
            List<string> lines = new List<string>() { line };
            for (int i = 0; i < ids.Length; i += NumOfIdsInLine) lines.Add(string.Join(", ", ids.Skip(i).Take(NumOfIdsInLine)));
            //
            CalculixUserKeyword userKeyword = new CalculixUserKeyword(string.Join(Environment.NewLine, lines));
            userKeyword.Parent = "Model";
            return userKeyword;
        }
        private void AddSet(string name, IEnumerable<int> ids)
        {
            HashSet<int> set;
            if (!_sets.TryGetValue(name, out set))
            {
                set = new HashSet<int>();
                _sets.Add(name, set);
            }
            set.UnionWith(ids);
        }
    }
}
