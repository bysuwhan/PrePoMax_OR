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

namespace CaeGlobals
{
    public abstract partial class NamedClass
    {
        // Constructor                                                                                                              
        public NamedClass(SerializationInfo info, StreamingContext context)
        {
            int count = 0;
            bool meshRefinement = false;
            foreach (SerializationEntry entry in info)
            {
                switch (entry.Name)
                {
                    case "_name":
                        _name = (string)entry.Value; count++; break;
                    case "_active":
                        _active = (bool)entry.Value; count++; break;
                    case "_visible":
                        _visible = (bool)entry.Value; count++; break;
                    case "_valid":
                        _valid = (bool)entry.Value; count++; break;
                    case "_modified":
                        _modified = (bool)entry.Value; count++; break;
                    case "_internal":
                        _internal = (bool)entry.Value; count++; break;
                    case "_checkName":
                        _checkName = (bool)entry.Value; count++; break;
                    case "_additionalCharacters":
                        _additionalCharacters = (HashSet<char>)entry.Value; count++; break;
                    case "_maxH":
                    case "_minH":
                        meshRefinement = true; break;
                }
            }
            //
            if (count < 6)
            {
                // Compatibility v 1.4.0
                if (meshRefinement && _name == null) _name = "Test";
                //
                else throw new NotSupportedException();
            }
        }
    }
}
