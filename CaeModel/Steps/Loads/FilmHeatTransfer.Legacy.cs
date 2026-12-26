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
    public partial class FilmHeatTransfer
    {
        // Constructor                                                                                                              
        public FilmHeatTransfer(SerializationInfo info, StreamingContext context)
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
                    case "_sinkTemperature":
                        // Compatibility for version v1.4.0
                        if (entry.Value is double valueSink)
                            SinkTemperature = new EquationContainer(typeof(StringTemperatureConverter), valueSink);
                        else
                            SetSinkTemperature((EquationContainer)entry.Value, false);
                        break;
                    case "_filmCoefficient":
                        // Compatibility for version v1.4.0
                        if (entry.Value is double valueCoefficient)
                            FilmCoefficient = new EquationContainer(typeof(StringHeatTransferCoefficientConverter),
                                                                    valueCoefficient);
                        else
                            SetFilmCoefficient((EquationContainer)entry.Value, false);
                        break;
                    case "_coefficientAmplitudeName":
                        _coefficientAmplitudeName = (string)entry.Value; break;
                    default:
                        break;
                }
            }
        }
    }
}
