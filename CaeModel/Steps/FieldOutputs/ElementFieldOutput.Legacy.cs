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
    public partial class ElementFieldOutput
    {
        // Constructor                                                                                                              
        public ElementFieldOutput(SerializationInfo info, StreamingContext context)
          : base(info, context)
        {
            foreach (SerializationEntry entry in info)
            {
                switch (entry.Name)
                {
                    case "_output":
                    case "ElementFieldOutput+_output":      // Compatibility v2.1.0
                        _output = (ElementFieldOutputOutputEnum)entry.Value; break;
                    case "_variables":
                    case "_ElementFieldOutput+variables":   // Compatibility v2.1.0
                        _variables = (ElementFieldVariable)entry.Value; break;
                }
            }
        }
    }
}
