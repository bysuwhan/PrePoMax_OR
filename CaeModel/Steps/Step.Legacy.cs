// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

using System;
using System.Runtime.Serialization;

namespace CaeModel
{
    public abstract partial class Step
    {
        // Constructor                                                                                                              
        public Step(SerializationInfo info, StreamingContext context)
            :base(info, context)
        {
            _incrementationType = IncrementationTypeEnum.Automatic;         // Compatibility for version v.0.9.0
            // Compatibility for version v.1.3.5
            _runAnalysis = true;
            _outputFrequency = int.MinValue;
            
            //
            foreach (SerializationEntry entry in info)
            {
                switch (entry.Name)
                {
                    case "_historyOutputs":
                        _historyOutputs = (CaeGlobals.OrderedDictionary<string, HistoryOutput>)entry.Value; break;
                    case "_fieldOutputs":
                        _fieldOutputs = (CaeGlobals.OrderedDictionary<string, FieldOutput>)entry.Value; break;
                    case "_boundayConditions":  // Compatibility for version v.1.3.5
                    case "_boundaryConditions":
                        _boundaryConditions = (CaeGlobals.OrderedDictionary<string, BoundaryCondition>)entry.Value; break;
                    case "_loads":
                        _loads = (CaeGlobals.OrderedDictionary<string, Load>)entry.Value; break;
                    case "_definedFields":
                        _definedFields = (CaeGlobals.OrderedDictionary<string, DefinedField>)entry.Value; break;
                    case "_runAnalysis":
                        _runAnalysis = (bool)entry.Value; break;
                    case "_perturbation":
                        _perturbation = (bool)entry.Value; break;
                    case "_nlgeom":
                        _nlgeom = (bool)entry.Value; break;
                    case "_maxIncrements":
                        _maxIncrements = (int)entry.Value; break;
                    case "_incrementationType":
                        _incrementationType = (IncrementationTypeEnum)entry.Value; break;
                    case "_solverType":
                        _solverType = (SolverTypeEnum)entry.Value; break;
                    case "_outputFrequency":
                        _outputFrequency = (int)entry.Value; break;
                    case "_stepControls":
                        _stepControls = (StepControls)entry.Value; break;
                        //default:
                        //    throw new NotSupportedException();
                }
            }
            // Compatibility for version v.1.0.0
            if (_definedFields == null)
                _definedFields = new CaeGlobals.OrderedDictionary<string, DefinedField>("Defined Fields", StringComparer.OrdinalIgnoreCase);
            // Compatibility for version v.2.0.9
            if (_stepControls == null) _stepControls = new StepControls();
        }
    }
}
