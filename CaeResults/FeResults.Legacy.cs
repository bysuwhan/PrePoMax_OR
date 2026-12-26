// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

using CaeGlobals;
using CaeMesh;
using System;
using System.Runtime.Serialization;

namespace CaeResults
{
    public partial class FeResults
    {
        // Constructor                                                                                                              
        public FeResults(SerializationInfo info, StreamingContext context)
        {
            foreach (SerializationEntry entry in info)
            {
                switch (entry.Name)
                {
                    case "_hashName":
                        _hashName = (string)entry.Value; break;
                    case "_fileName":
                        _fileName = (string)entry.Value; break;
                    case "_mesh":
                        _mesh = (FeMesh)entry.Value; break;
                    case "_resultFieldOutputs":
                        _resultFieldOutputs = (CaeGlobals.OrderedDictionary<string, ResultFieldOutput>)entry.Value; break;
                    case "_resultHistoryOutputs":
                        _resultHistoryOutputs = (CaeGlobals.OrderedDictionary<string, ResultHistoryOutput>)entry.Value; break;
                    case "_history":
                        _history = (HistoryResults)entry.Value; break;  // Compatibility for version v2.3.5
                    case "_dateTime":
                        _dateTime = (DateTime)entry.Value; break;
                    case "_unitSystem":
                        _unitSystem = (UnitSystem)entry.Value; break;
                    case "_deformationFieldOutputName":
                        _deformationFieldOutputName = (string)entry.Value; break;
                    case "_complexResultType":
                        _complexResultType = (ComplexResultTypeEnum)entry.Value; break;
                    case "_complexAngleDeg":
                        _complexAngleDeg = (float)entry.Value; break;
                    case "_modelSpace":
                        _modelSpace = (string)entry.Value; break;
                    case "_shellResultData":
                        _shellResultData = (ShellResultData)entry.Value; break;
                }
            }
            // Compatibility for version v2.6.0
            MigrateElementSizeResultHistoryOutputs();
        }
    }
}
