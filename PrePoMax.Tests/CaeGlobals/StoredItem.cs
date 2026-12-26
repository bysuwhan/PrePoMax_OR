// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

using System;
using CaeGlobals;

namespace PrePoMax.Tests
{
    // The numbers of the types stored only by the tests start at 990001, far above those of the application
    [PmxType(990001)]
    public class StoredItem
    {
        // Variables                                                                                                                
        [PmxKey(0)] private string _name;
        [PmxKey(1)] public StoredItem Next;
        [NonSerialized] public int Cache;


        // Properties                                                                                                               
        public string Name { get { return _name; } }


        // Constructors                                                                                                             
        public StoredItem(string name)
        {
            _name = name;
            Cache = 5;
        }
    }
}
