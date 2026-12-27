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
using CaeGlobals;
using FileInOut.Output.Calculix;

namespace FileInOut.Input
{
    // Turns the reference and the rotation nodes of rigid bodies and couplings into reference points, which keep both node ids
    internal class InpReferencePointReader
    {
        // Variables                                                                                                                
        private readonly FeMesh _mesh;
        private readonly bool _twoD;
        private readonly IDictionary<string, FeReferencePoint> _referencePoints;
        private readonly Dictionary<int, int> _rotationNodeIds;
        // The nodes that cannot leave the mesh
        private readonly HashSet<int> _meshNodeIds;


        // Constructors                                                                                                             
        public InpReferencePointReader(FeMesh mesh, bool twoD, IDictionary<string, FeReferencePoint> referencePoints,
                                       string[][] dataSets)
        {
            _mesh = mesh;
            _twoD = twoD;
            _referencePoints = referencePoints;
            _rotationNodeIds = new Dictionary<int, int>();
            _meshNodeIds = new HashSet<int>();
            CollectNodes(dataSets);
        }


        // Methods                                                                                                                  
        private void CollectNodes(string[][] dataSets)
        {
            HashSet<int> referenceNodeIds = new HashSet<int>();
            Dictionary<int, int> rotationReference = new Dictionary<int, int>();
            foreach (string[] dataSet in dataSets)
            {
                string keyword = InpKeywordLine.Normalize(dataSet[0].Split(',')[0]);
                if (keyword != "*RIGIDBODY" && keyword != "*COUPLING") continue;
                //
                InpKeywordLine keywordLine = new InpKeywordLine(dataSet[0]);
                int referenceNodeId;
                if (!int.TryParse(keywordLine.Get("REF NODE"), out referenceNodeId)) continue;
                referenceNodeIds.Add(referenceNodeId);
                //
                int rotationNodeId;
                if (keyword != "*RIGIDBODY" || !int.TryParse(keywordLine.Get("ROT NODE"), out rotationNodeId)) continue;
                // Rigid bodies that share only one of the two nodes are a joint
                int existingId;
                if (_rotationNodeIds.TryGetValue(referenceNodeId, out existingId) && existingId != rotationNodeId)
                    _meshNodeIds.Add(referenceNodeId);
                if (rotationReference.TryGetValue(rotationNodeId, out existingId) && existingId != referenceNodeId)
                    _meshNodeIds.Add(rotationNodeId);
                _rotationNodeIds[referenceNodeId] = rotationNodeId;
                rotationReference[rotationNodeId] = referenceNodeId;
            }
            if (referenceNodeIds.Count == 0) return;
            //
            _meshNodeIds.UnionWith(referenceNodeIds.Where(rotationReference.ContainsKey));
            foreach (var entry in _mesh.Elements)
            {
                foreach (int nodeId in entry.Value.NodeIds)
                {
                    if (referenceNodeIds.Contains(nodeId) || rotationReference.ContainsKey(nodeId)) _meshNodeIds.Add(nodeId);
                }
            }
        }
        // Returns null when the nodes must stay in the mesh
        public string GetReferencePointName(int referenceNodeId, int[] regionNodeIds)
        {
            FeNode node;
            int rotationNodeId;
            bool hasRotationNode = _rotationNodeIds.TryGetValue(referenceNodeId, out rotationNodeId);
            if (_meshNodeIds.Contains(referenceNodeId) || !_mesh.Nodes.TryGetValue(referenceNodeId, out node)) return null;
            if (hasRotationNode && _meshNodeIds.Contains(rotationNodeId)) return null;
            if (regionNodeIds.Contains(referenceNodeId) || (hasRotationNode && regionNodeIds.Contains(rotationNodeId))) return null;
            //
            foreach (var entry in _referencePoints)
            {
                if (entry.Value.CreatedFromRefNodeId1 == referenceNodeId) return entry.Key;
            }
            //
            string name = GetNameFromNodeSet(referenceNodeId) ?? _referencePoints.GetNextNumberedKey("RP");
            FeReferencePoint referencePoint;
            if (_twoD) referencePoint = new FeReferencePoint(name, node.X, node.Y);
            else referencePoint = new FeReferencePoint(name, node.X, node.Y, node.Z);
            referencePoint.CreatedFromRefNodeId1 = referenceNodeId;
            referencePoint.RefNodeId = referenceNodeId;
            if (hasRotationNode)
            {
                referencePoint.CreatedFromRefNodeId2 = rotationNodeId;
                referencePoint.RotNodeId = rotationNodeId;
            }
            _referencePoints.Add(name, referencePoint);
            return name;
        }
        private string GetNameFromNodeSet(int nodeId)
        {
            string ending = FeReferencePoint.RefName + nodeId;
            foreach (var entry in _mesh.NodeSets)
            {
                if (entry.Value.Labels.Length != 1 || entry.Value.Labels[0] != nodeId || !entry.Key.EndsWith(ending)) continue;
                //
                string name = entry.Key.Substring(0, entry.Key.Length - ending.Length);
                if (NamedClass.CheckNameError(name, null) == null && !_referencePoints.ContainsKey(name)) return name;
            }
            return null;
        }
        // The nodes of the reference points are written by the reference points, so they leave the mesh and its node sets
        public void RemoveNodes(List<CalculixUserKeyword> userKeywords)
        {
            HashSet<int> nodeIds = new HashSet<int>();
            HashSet<string> writtenNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var entry in _referencePoints)
            {
                nodeIds.Add(entry.Value.RefNodeId);
                writtenNames.Add(entry.Key + FeReferencePoint.RefName + entry.Value.RefNodeId);
                if (entry.Value.RotNodeId <= 0) continue;
                nodeIds.Add(entry.Value.RotNodeId);
                writtenNames.Add(entry.Key + FeReferencePoint.RotName + entry.Value.RotNodeId);
            }
            if (nodeIds.Count == 0) return;
            //
            int index = 0;
            foreach (FeNodeSet nodeSet in _mesh.NodeSets.Values.ToArray())
            {
                int[] removed = nodeSet.Labels.Where(nodeIds.Contains).ToArray();
                if (removed.Length == 0) continue;
                // The solver adds these nodes to the node set of the mesh
                if (removed.Length > 1 || !writtenNames.Contains(nodeSet.Name))
                    userKeywords.Insert(index++, InpKeptElements.GetSetKeyword("*Nset, Nset=" + nodeSet.Name, removed));
                //
                if (removed.Length == nodeSet.Labels.Length) _mesh.NodeSets.Remove(nodeSet.Name);
                else
                {
                    nodeSet.Labels = nodeSet.Labels.Where(id => !nodeIds.Contains(id)).ToArray();
                    _mesh.UpdateNodeSetCenterOfGravity(nodeSet);
                }
            }
            foreach (int nodeId in nodeIds) _mesh.Nodes.Remove(nodeId);
            _mesh.UpdateMaxNodeAndElementIds();
        }
    }
}
