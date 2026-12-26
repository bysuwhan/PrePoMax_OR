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
using CaeGlobals;


namespace CaeModel
{
    [PmxType(3253)]
    public partial class InitialStep : Step
    {
        // Variables                                                                                                                


        // Properties                                                                                                               


        // Constructors                                                                                                             
        public InitialStep(string name)
            :base(name)
        {
        }


        // Methods                                                                                                                  
        public override bool IsPerturbationSupported()
        {
            return true;
        }
        public override bool IsBoundaryConditionSupported(BoundaryCondition boundaryCondition)
        {
            return true;
        }
        public override bool IsLoadTypeSupported(Type loadType)
        {
            return true;
        }
        public override bool IsDefinedFieldSupported(DefinedField definedField)
        {
            return true;
        }
    }
}
