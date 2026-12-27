// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

using System.Collections.Generic;
using CaeGlobals;

namespace FileInOut.Input
{
    internal class InpNodeRegion
    {
        // Variables                                                                                                                
        private readonly RegionTypeEnum _type;
        private readonly bool _isRotation;
        private readonly HashSet<int> _nodeIds;


        // Properties                                                                                                               
        // The name of a region given by the node id is assigned later
        public string Name { get; set; }
        public RegionTypeEnum Type { get { return _type; } }
        public bool IsRotation { get { return _isRotation; } }
        public HashSet<int> NodeIds { get { return _nodeIds; } }
        public string Key { get { return _type + "|" + (Name ?? string.Join(",", _nodeIds)); } }


        // Constructors                                                                                                             
        public InpNodeRegion(string name, RegionTypeEnum type, int[] nodeIds, bool isRotation)
        {
            Name = name;
            _type = type;
            _nodeIds = new HashSet<int>(nodeIds);
            _isRotation = isRotation;
        }


        // Methods                                                                                                                  
        public bool AddNodes(HashSet<int> nodeIds)
        {
            if (_nodeIds.Overlaps(nodeIds)) return false;
            _nodeIds.UnionWith(nodeIds);
            return true;
        }
    }
}
