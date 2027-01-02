// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

using System.Runtime.Serialization;
using CaeGlobals;
using CaeResults;

namespace CaeModel
{
    public partial class ModelProperties
    {
        // Constructor                                                                                                              
        public ModelProperties(SerializationInfo info, StreamingContext context)
        {
            foreach (SerializationEntry entry in info)
            {
                switch (entry.Name)
                {
                    case "ModelSpace":              // Compatibility for version v1.4.0
                    case "_modelSpace":
                        _modelSpace = (ModelSpaceEnum)entry.Value; break;
                    case "ModelType":               // Compatibility for version v1.4.0
                    case "_modelType":
                        _modelType = (ModelType)entry.Value; break;
                    case "GlobalResultsFileName":   // Compatibility for version v1.4.0
                    case "_globalResultsFileName":
                        _globalResultsFileName = (string)entry.Value; break;
                    case "SlipWearResults":         // Compatibility for version v1.4.0
                    case "_slipWearResults":
                        _slipWearResults = (SlipWearResultsEnum)entry.Value; break;
                    case "_numberOfCycles":
                        if (entry.Value is int valueNC)
                            NumberOfCycles = new EquationContainer(typeof(StringIntegerConverter), valueNC);
                        else
                            SetNumOfCycles((EquationContainer)entry.Value, false);
                        break;
                    case "_cyclesIncrement":
                        if (entry.Value is int valueCI)
                            CyclesIncrement = new EquationContainer(typeof(StringIntegerConverter), valueCI);
                        else
                            SetCyclesIncrement((EquationContainer)entry.Value, false);
                        break;
                    case "_numOfSmoothingSteps":
                        // Compatibility for version v2.3.9
                        if (entry.Value is int valueNSS)
                            NumOfSmoothingSteps = new EquationContainer(typeof(StringIntegerConverter), valueNSS);
                        else
                            SetNumOfSmoothingSteps((EquationContainer)entry.Value, false);
                        break;
                    case "_bdmRemeshing":
                        _bdmRemeshing = (bool)entry.Value; break;
                    case "AbsoluteZero":            // Compatibility for version v1.4.0
                    case "_absoluteZero":
                        _absoluteZero = (double)entry.Value; break;
                    case "StefanBoltzmann":         // Compatibility for version v1.4.0
                    case "_stefanBoltzmann":
                        _stefanBoltzmann = (double)entry.Value; break;
                    case "NewtonGravity":           // Compatibility for version v1.4.0
                    case "_newtonGravity":
                        _newtonGravity = (double)entry.Value; break;
                    default:
                        break;
                }
            }
        }
    }
}
