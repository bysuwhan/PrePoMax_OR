// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

using System;

namespace CaeGlobals
{
    // A name an enumeration member had in an earlier version. The text storage writes a member by its name, so a file
    // written before the rename is still read.
    [AttributeUsage(AttributeTargets.Field, Inherited = false, AllowMultiple = true)]
    public sealed class PmxFormerNameAttribute : Attribute
    {
        // Variables                                                                                                                
        private readonly string _name;


        // Properties                                                                                                               
        public string Name { get { return _name; } }


        // Constructors                                                                                                             
        public PmxFormerNameAttribute(string name)
        {
            if (string.IsNullOrEmpty(name)) throw new ArgumentNullException(nameof(name));
            _name = name;
        }
    }
}
