// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

using System.Collections.Generic;
using System.Runtime.Serialization;

namespace FileInOut.Output.Calculix
{
    public abstract partial class CalculixKeyword
    {
        // Constructor                                                                                                              
        public CalculixKeyword(SerializationInfo info, StreamingContext context)
        {
            _active = true; // Compatibility v 2.4.0
            //
            foreach (SerializationEntry entry in info)
            {
                switch (entry.Name)
                {
                    case "_keywords":
                        _keywords = (List<CalculixKeyword>)entry.Value; break;
                    case "_active":
                        _active = (bool)entry.Value; break;
                }
            }
        }
    }
}
