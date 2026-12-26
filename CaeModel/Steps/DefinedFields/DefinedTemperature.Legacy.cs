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
    public partial class DefinedTemperature
    {
        // Constructor                                                                                                              
        public DefinedTemperature(SerializationInfo info, StreamingContext context)
           : base(info, context)
        {
            foreach (SerializationEntry entry in info)
            {
                switch (entry.Name)
                {
                    case "_definedTemperatureType":
                        _definedTemperatureType = (DefinedTemperatureTypeEnum)entry.Value; break;
                    case "_nodeId":
                        _nodeId = (int)entry.Value; break;
                    case "_temperature":
                        // Compatibility for version v2.2.3
                        if (entry.Value is double valueT)
                            Temperature = new EquationContainer(typeof(StringTemperatureConverter), valueT);
                        else
                            SetTemp((EquationContainer)entry.Value, false);
                        break;
                    case "_fileName":
                        _fileName = (string)entry.Value; break;
                    case "_stepNumber":
                        _stepNumber = (int)entry.Value; break;
                    case "_distributionName":
                        _distributionName = (string)entry.Value; break;
                    default:
                        break;
                }
            }
            // Compatibility for version v2.2.4
            if (_distributionName == null) _distributionName = Distribution.DefaultDistributionName;
        }
    }
}
