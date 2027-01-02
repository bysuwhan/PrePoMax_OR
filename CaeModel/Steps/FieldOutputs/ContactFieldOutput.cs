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
using CaeMesh;
using System.ComponentModel;
using CaeGlobals;

namespace CaeModel
{
    [PmxType(3233)]
    [Flags]
    public enum ContactFieldVariable
    {
        // Must start at 1 for the UI to work
        CDIS = 1,
        CSTR = 2,
        CELS = 4,
        PCON = 8
    }

    [PmxType(3234)]
    public partial class ContactFieldOutput : FieldOutput
    {
        // Variables                                                                                                                
        [PmxKey(0)] private ContactFieldVariable _variables;


        // Properties                                                                                                               
        public ContactFieldVariable Variables { get { return _variables; } set { _variables = value; } }


        // Constructors                                                                                                             
        public ContactFieldOutput(string name, ContactFieldVariable variables)
            : base(name) 
        {
            _variables |= variables;
        }


    }
}
