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
    public partial class RadiationHeatTransfer
    {
        // Constructor                                                                                                              
        public RadiationHeatTransfer(SerializationInfo info, StreamingContext context)
            : base(info, context)
        {
            foreach (SerializationEntry entry in info)
            {
                switch (entry.Name)
                {
                    case "_surfaceName":
                        _surfaceName = (string)entry.Value; break;
                    case "_regionType":
                        _regionType = (RegionTypeEnum)entry.Value; break;
                    case "_cavityRadiation":
                        _cavityRadiation = (bool)entry.Value; break;
                    case "_cavityName":
                        _cavityName = (string)entry.Value; break;
                    case "_sinkTemperature":
                        // Compatibility for version v1.4.0
                        if (entry.Value is double valueTemp)
                            SinkTemperature = new EquationContainer(typeof(StringTemperatureConverter), valueTemp);
                        else
                            SetSinkTemperature((EquationContainer)entry.Value, false);
                        break;
                    case "_emissivity":
                        // Compatibility for version v1.4.0
                        if (entry.Value is double valueEm)
                            Emissivity = new EquationContainer(typeof(StringDoubleConverter), valueEm);
                        else
                            SetEmissivity((EquationContainer)entry.Value, false);
                        break;
                    case "_emissivityAmplitudeName":
                        _emissivityAmplitudeName = (string)entry.Value; break;
                    default:
                        break;
                }
            }
        }
    }
}
