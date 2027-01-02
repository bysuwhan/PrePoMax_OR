// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

using CaeGlobals;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CaeResults
{
    [PmxType(5036)]
    public partial class HistoryResultData : NamedClass
    {
        // Variables                                                                                                                
        [PmxKey(0)] public string SetName;
        [PmxKey(1)] public string FieldName;
        [PmxKey(2)] public string ComponentName;



        // Constructors                                                                                                              
        public HistoryResultData(string setName, string fieldName, string componentName)
            :base()
        {
            _checkName = false;
            _name = setName + "_" + fieldName + "_" + componentName;
            SetName = setName;
            FieldName = fieldName;
            ComponentName = componentName;
        }


        // Methods                                                                                                                  
        public string GetDisplayName()
        {
            if (this == null) return "";
            return this.SetName + "." + this.FieldName + "." + this.ComponentName;
        }


    }
}
