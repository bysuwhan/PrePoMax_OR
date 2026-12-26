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
using System.ComponentModel;
using CaeGlobals;

namespace CaeModel
{
    [PmxType(3249)]
    [Flags]
    public enum NodalHistoryVariable
    {
        // Must start at 1 for the UI to work
        RF = 1,
        U = 2,
        V = 4,
        // Thermal
        NT = 8,
        RFL = 16,
    }

    [PmxType(3250)]
    public partial class NodalHistoryOutput : HistoryOutput
    {
        // Variables                                                                                                                
        [PmxKey(0)] private NodalHistoryVariable _variables;


        // Properties                                                                                                               
        public NodalHistoryVariable Variables { get { return _variables; } set { _variables = value; } }


        // Constructors                                                                                                             
        public NodalHistoryOutput(string name, NodalHistoryVariable variables, string regionName, RegionTypeEnum regionType)
            : base(name, regionName, regionType)
        {
            _variables = variables;
        }


    }
}
