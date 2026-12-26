// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

using CaeGlobals;
using CaeResults;
using System.IO;
using System.Runtime.Serialization;

namespace CaeModel
{
    public partial class ImportedPressure
    {
        // Constructor                                                                                                              
        public ImportedPressure(SerializationInfo info, StreamingContext context)
            : base(info, context)
        {
            // Compatibility for version v1.4.0
            if (_regionType == RegionTypeEnum.PartName) _regionType = RegionTypeEnum.Selection;
            //
            foreach (SerializationEntry entry in info)
            {
                switch (entry.Name)
                {
                    case "_fileName":
                        _fileName = (string)entry.Value; break;
                    case "_pressureTime":
                        _pressureTime = (string)entry.Value; break;
                    case "_pressureVariableName":
                        _pressureVariableName = (string)entry.Value; break;
                    case "_interpolatorType":
                        _interpolatorType = (InterpolatorEnum)entry.Value; break;
                    case "_magnitudeFactor":
                        // Compatibility for version v1.4.0
                        if (entry.Value is double valueMag)
                            MagnitudeFactor = new EquationContainer(typeof(StringDoubleConverter), valueMag);
                        else
                            SetMagnitudeFactor((EquationContainer)entry.Value, false);
                        break;
                    case "_geomScaleFactor":
                        // Compatibility for version v1.4.0
                        if (entry.Value is double valueSF)
                            GeometryScaleFactor = new EquationContainer(typeof(StringDoubleConverter), valueSF);
                        else
                            SetGeomScaleFactor((EquationContainer)entry.Value, false);
                        break;
                    case "_oldFileInfo":
                        _oldFileInfo = (FileInfo)entry.Value; break;
                    default:
                        break;
                }
            }
            // Compatibility for version v1.4.0
            if (_magnitudeFactor == null) MagnitudeFactor = new EquationContainer(typeof(StringDoubleConverter), 1);
            if (_geomScaleFactor == null) GeometryScaleFactor = new EquationContainer(typeof(StringDoubleConverter), 1);
        }
    }
}
