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
    // Puts the static units and equation parameters back after each test of a derived class
    public abstract class StaticStateTest : IDisposable
    {
        // Variables                                                                                                                
        private readonly CaeGlobals.OrderedDictionary<string, object> _existingParameters;


        // Constructors                                                                                                             
        protected StaticStateTest()
        {
            _existingParameters = MyNCalc.ExistingParameters;
            MyNCalc.ExistingParameters = new CaeGlobals.OrderedDictionary<string, object>("Parameters");
            new UnitSystem(UnitSystemType.Undefined);
        }


        // Methods                                                                                                                  
        public virtual void Dispose()
        {
            MyNCalc.ExistingParameters = _existingParameters;
            new UnitSystem(UnitSystemType.Undefined);
        }
    }
}
