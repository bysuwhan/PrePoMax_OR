// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

using CaeGlobals;
using System.Runtime.Serialization;
using System.Drawing;

namespace CaeMesh
{
    public partial class FeReferencePoint
    {
        // Constructor                                                                                                              
        public FeReferencePoint(SerializationInfo info, StreamingContext context)
            : base(info, context)
        {
            // Compatibility for version v0.6.0
            Clear();
            //
            bool version052 = false;
            string createdFromNodeSetName = null;
            // Compatibility for version v1.1.1
            _twoD = false;
            // Compatibility for version v3.0.0
            _refNodeId = -1;
            _rotNodeId = -1;
            //
            foreach (SerializationEntry entry in info)
            {
                switch (entry.Name)
                {
                    case "_x":
                        // Compatibility for version v1.4.0
                        if (entry.Value is double valueX)
                            X = new EquationContainer(typeof(StringLengthConverter), valueX);
                        else
                            SetX((EquationContainer)entry.Value, false);
                        break;
                    case "_y":
                        // Compatibility for version v1.4.0
                        if (entry.Value is double valueY)
                            Y = new EquationContainer(typeof(StringLengthConverter), valueY);
                        else
                            SetY((EquationContainer)entry.Value, false);
                        break;
                    case "_z":
                        // Compatibility for version v1.4.0
                        if (entry.Value is double valueZ)
                            Z = new EquationContainer(typeof(StringLengthConverter), valueZ);
                        else
                            SetZ((EquationContainer)entry.Value, false);
                        break;
                    case "_createdFrom":
                        _createdFrom = (FeReferencePointCreatedFrom)entry.Value; break;
                    case "_regionName":
                        _regionName = (string)entry.Value; break;
                    case "_regionType":
                        _regionType = (RegionTypeEnum)entry.Value; break;
                    case "_creationIds":
                        _creationIds = (int[])entry.Value; break;
                    case "_creationData":
                        _creationData = (Selection)entry.Value; break;
                    case "_createdFromRefNodeId1":
                        _createdFromRefNodeId1 = (int)entry.Value; break;                    
                    case "_createdFromRefNodeId2":
                        _createdFromRefNodeId2 = (int)entry.Value; break;
                    case "_refNodeSetName":
                        _refNodeSetName = (string)entry.Value; break;
                    case "_motion":
                        _motion = (FeReferencePointMotion)entry.Value; break;
                    case "_rotNodeSetName":
                        _rotNodeSetName = (string)entry.Value; break;
                    case "_refNodeId":
                        _refNodeId = (int)entry.Value; break;
                    case "_rotNodeId":
                        _rotNodeId = (int)entry.Value; break;
                    case "_nameVisible":
                        _nameVisible = (bool)entry.Value; break;
                    case "_twoD":
                        _twoD = (bool)entry.Value; break;
                    case "_color":
                        _color = (Color)entry.Value; break;
                    // Compatibility for version v0.5.2
                    case "_createdFromNodeSetName":
                        version052 = true;
                        createdFromNodeSetName = (string)entry.Value; break;
                }
            }            
            // Compatibility for version v0.5.2
            if (version052)
            {
                // This is null if reference point created from coordinates
                _regionName = createdFromNodeSetName;
                _regionType = RegionTypeEnum.NodeSetName;
            }
            // Compatibility for version v2.1.2
            if (_creationData == null && _regionName == null)
            {
                _createdFrom = FeReferencePointCreatedFrom.Coordinates;
            }
            //
            //Z = _z; // is it 2D
        }
    }
}
