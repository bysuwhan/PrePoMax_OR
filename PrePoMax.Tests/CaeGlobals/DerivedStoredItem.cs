// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

using CaeGlobals;

namespace PrePoMax.Tests
{
    [PmxType(990002)]
    public class DerivedStoredItem : StoredItem
    {
        // Variables                                                                                                                
        // The key repeats one of the base class, which numbers its fields on its own
        [PmxKey(0)] public double Value;


        // Constructors                                                                                                             
        public DerivedStoredItem(string name, double value)
            : base(name)
        {
            Value = value;
        }
    }
}
