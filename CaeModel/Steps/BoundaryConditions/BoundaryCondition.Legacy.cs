// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

using CaeGlobals;
using System.Drawing;
using System.Runtime.Serialization;

namespace CaeModel
{
    public partial class BoundaryCondition
    {
        // Constructor                                                                                                              
        public BoundaryCondition(SerializationInfo info, StreamingContext context)
            : base(info, context)
        {
            foreach (SerializationEntry entry in info)
            {
                switch (entry.Name)
                {
                    case "_regionName":
                    case "BoundaryCondition+_regionName":               // Compatibility for version v1.4.0
                        _regionName = (string)entry.Value; break;
                    case "_regionType":
                    case "BoundaryCondition+_regionType":               // Compatibility for version v1.4.0
                        _regionType = (RegionTypeEnum)entry.Value; break;
                    case "_creationIds":
                    case "BoundaryCondition+_creationIds":              // Compatibility for version v1.4.0
                        _creationIds = (int[])entry.Value; break;
                    case "_creationData":
                    case "BoundaryCondition+_creationData":             // Compatibility for version v1.4.0
                        _creationData = (Selection)entry.Value; break;
                    case "_twoD":
                    case "BoundaryCondition+_twoD":                     // Compatibility for version v1.4.0
                        _twoD = (bool)entry.Value; break;
                    case "_amplitudeName":
                    case "BoundaryCondition+_amplitudeName":            // Compatibility for version v1.4.0
                        _amplitudeName = (string)entry.Value; break;
                    case "_coordinateSystemName":
                        _coordinateSystemName = (string)entry.Value; break;
                    case "_complex":
                    case "BoundaryCondition+_complex":                  // Compatibility for version v1.4.0
                        _complex = (bool)entry.Value; break;
                    case "_phaseDeg":
                    case "BoundaryCondition+_phaseDeg":                 // Compatibility for version v1.4.0
                        // Compatibility for version v1.4.0
                        if (entry.Value is double valuePhase)
                            PhaseDeg = new EquationContainer(typeof(StringAngleDegConverter), valuePhase);
                        else
                            SetPhaseDeg((EquationContainer)entry.Value, false);
                        break;
                    case "_color":
                    case "BoundaryCondition+_color":                    // Compatibility for version v1.4.0
                        _color = (Color)entry.Value; break;
                    default:
                        break;
                }
            }
            // Compatibility for version v1.3.5
            if (_phaseDeg == null)
            {
                PhaseDeg = new EquationContainer(typeof(StringAngleDegConverter), 0);
            }
        }
    }
}
