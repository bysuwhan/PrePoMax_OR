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
using System.Text;
using System.Threading.Tasks;
using CaeModel;
using CaeMesh;
using CaeGlobals;

namespace FileInOut.Output.Calculix
{
    [PmxType(3153)]
    internal class CalLoad : CalculixKeyword
    {
        // Variables                                                                                                                
        [PmxKey(0)] private OpTypeEnum _opType;
        [NonSerialized] private Dictionary<int, CoordinateSystem> _nodeCoordinateSystems;


        // Properties                                                                                                               
        public OpTypeEnum OpType { get { return _opType; } set { _opType = value; } }
        // The coordinate systems the *Transform keywords give to the nodes
        public Dictionary<int, CoordinateSystem> NodeCoordinateSystems
        {
            get { return _nodeCoordinateSystems; }
            set { _nodeCoordinateSystems = value; }
        }


        // Constructor                                                                                                              
        public CalLoad()
        {
            _opType = OpTypeEnum.None;
        }


        // Methods                                                                                                                  
        public string OpTypeString()
        {
            if (_opType == OpTypeEnum.None) return "";
            else if (_opType == OpTypeEnum.New) return ", op=New";
            else if (_opType == OpTypeEnum.Mod) return ", op=Mod";
            else throw new NotSupportedException();
        }
        protected CoordinateSystem GetNodeCoordinateSystem(int nodeId)
        {
            CoordinateSystem coordinateSystem = null;
            if (_nodeCoordinateSystems != null) _nodeCoordinateSystems.TryGetValue(nodeId, out coordinateSystem);
            return coordinateSystem;
        }
        // A concentrated load acts in the directions of the *Transform of its node
        protected double[] GetVectorInNodeDirections(int nodeId, double[] globalVector, FeMesh mesh)
        {
            CoordinateSystem coordinateSystem = GetNodeCoordinateSystem(nodeId);
            if (coordinateSystem == null) return globalVector;
            return coordinateSystem.GetLocalVectorAtPoint(globalVector, mesh.Nodes[nodeId].Coor);
        }
        public override string GetKeywordString()
        {
            return "";
        }
        public override string GetDataString()
        {
            return "";
        }
    }
}