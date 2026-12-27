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
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using CaeModel;
using CaeMesh;
using CaeGlobals;

namespace FileInOut.Output.Calculix
{
    [PmxType(3129)]
    internal class CalStepHeader : CalculixKeyword
    {
        // Variables                                                                                                                
        [PmxKey(0)] private Step _step;
        [NonSerialized] private bool _turnNlgeomOff;


        // Properties                                                                                                               
        public object GetBase { get { return _step; } }


        // Constructor                                                                                                              
        public CalStepHeader(Step step, bool turnNlgeomOff = false)
        {
            _step = step;
            _turnNlgeomOff = turnNlgeomOff;
        }


        // Methods                                                                                                                  
        public override string GetKeywordString()
        {
            string perturbation = _step.Perturbation ? ", Perturbation" : "";
            // The solver does not take both options; in a step without Nlgeom it can only be left from the step before
            bool nlgeomOn = _step.Nlgeom && (_step.IsNlgeomSupported() || !_step.Perturbation);
            string nlGeom = nlgeomOn ? ", Nlgeom" : (_turnNlgeomOff ? ", Nlgeom=NO" : "");
            string inc = "";
            if (_step.IncrementationType != IncrementationTypeEnum.Default) inc = ", Inc=" + _step.MaxIncrements;
            //
            StringBuilder sb = new StringBuilder();
            sb.AppendFormat("*Step{0}{1}{2}", perturbation, nlGeom, inc).AppendLine();
            return sb.ToString();
        }
        public override string GetDataString()
        {
            return "";
        }
    }
}
