// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

using System.Runtime.Serialization;

namespace CaeModel
{
    public abstract partial class FieldOutput
    {
        // Constructor                                                                                                              
        public FieldOutput(SerializationInfo info, StreamingContext context)
           : base(info, context)
        {
            // Compatibility v2.1.0
            _global = true;
            //
            foreach (SerializationEntry entry in info)
            {
                switch (entry.Name)
                {
                    case "_lastIterations":
                    case "FieldOutput+_lastIterations":     // Compatibility v2.1.0
                        _lastIterations = (bool)entry.Value; break;
                    case "_contactElements":
                    case "FieldOutput+_contactElements":    // Compatibility v2.1.0
                        _contactElements = (bool)entry.Value; break;
                    case "_global":
                        _global = (bool)entry.Value; break;
                }
            }
        }
    }
}
