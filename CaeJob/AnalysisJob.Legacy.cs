// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

using System;
using System.Collections.Generic;
using System.Runtime.Serialization;

namespace CaeJob
{
    public partial class AnalysisJob
    {
        // Constructor                                                                                                              
        public AnalysisJob(SerializationInfo info, StreamingContext context)
            : base(info, context)
        {
            // Compatibility v 2.3.5
            _executableOverridden = false;
            _workDirectoryOverridden = false;
            _femSolver = FEMSolverEnum.Calculix;
            //
            foreach (SerializationEntry entry in info)
            {
                switch (entry.Name)
                {
                    case "_workDirectory":
                        _workDirectory = (string)entry.Value; break;
                    case "_executable":
                        _executable = (string)entry.Value; break;
                    case "_argument":
                        _argument = (string)entry.Value; break;
                    case "_compatibilityMode":
                        _compatibilityMode = (bool)entry.Value; break;
                    case "_jobStatus":
                        _jobStatus = (JobStatus)entry.Value; break;
                    case "_numCPUs":
                        _numCPUs = (int)entry.Value; break;
                    case "_environmentVariables":
                        _environmentVariables = (List<EnvironmentVariable>)entry.Value; break;
                    case "_datFileLength":
                        _datFileLength = (long)entry.Value; break;
                    case "_datFileContents":
                        _datFileContents = (string)entry.Value; break;
                    case "_statusFileLength":
                        _statusFileLength = (long)entry.Value; break;
                    case "_statusFileContents":
                        _statusFileContents = (string)entry.Value; break;
                    case "_convergenceFileLength":
                        _convergenceFileLength = (long)entry.Value; break;
                    case "_convergenceFileContents":
                        _convergenceFileContents = (string)entry.Value; break;
                    case "_endTime":
                        _endTime = (DateTime)entry.Value; break;
                    case "_femSolver":
                        _femSolver = (FEMSolverEnum)entry.Value; break;
                    case "_onlyCheckModel":
                        _onlyCheckModel = (bool)entry.Value; break;
                    case "_executableOverridden":
                        _executableOverridden = (bool)entry.Value; break;
                    case "_workDirectoryOverridden":
                        _workDirectoryOverridden = (bool)entry.Value; break;
                    case "_numCPUsOverridden":
                        _numCPUsOverridden = (bool)entry.Value; break;
                    case "_environmentVariablesOverridden":
                        _environmentVariablesOverridden = (bool)entry.Value; break;
                    default:
                        break;
                }
            }
            // Compatibility v 3.0.0
            _additionalCharacters = GetAdditionalNameCharacters();
            //
            _energyOutputParser = new CalculixEnergyOutputParser();
        }
    }
}
