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

namespace CaeModel
{
    public abstract partial class Section
    {
        // Constructor                                                                                                              
        public Section(SerializationInfo info, StreamingContext context)
            : base(info, context)
        {
            foreach (SerializationEntry entry in info)
            {
                switch (entry.Name)
                {
                    case "_materialName":
                    case "Section+_materialName":       // Compatibility for version v1.4.0
                        _materialName = (string)entry.Value; break;
                    case "_regionName":
                    case "Section+_regionName":         // Compatibility for version v1.4.0
                        _regionName = (string)entry.Value; break;
                    case "_regionType":
                    case "Section+_regionType":         // Compatibility for version v1.4.0
                        _regionType = (RegionTypeEnum)entry.Value; break;
                    case "_creationIds":
                    case "Section+_creationIds":        // Compatibility for version v1.4.0
                        _creationIds = (int[])entry.Value; break;
                    case "_creationData":
                    case "Section+_creationData":       // Compatibility for version v1.4.0
                        _creationData = (Selection)entry.Value; break;
                    case "_thickness":
                    case "Section+_thickness":          // Compatibility for version v1.4.0
                        // Compatibility for version v1.4.0
                        if (entry.Value is double value)
                        {
                            if (value == 0 && !(this is ShellSection || this is MembraneSection)) value = 1;
                            Thickness = new EquationContainer(typeof(StringLengthConverter), value);
                        }
                        else
                            SetThickness((EquationContainer)entry.Value, false);
                        break;
                    case "_twoD":
                    case "Section+_twoD":               // Compatibility for version v1.4.0
                        _twoD = (bool)entry.Value; break;
                    default:
                        break;
                }
            }
        }
    }
}
