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
    public partial class NodalHistoryOutput
    {
        // Constructor                                                                                                              
        public NodalHistoryOutput(SerializationInfo info, StreamingContext context)
           : base(info, context)
        {
            foreach (SerializationEntry entry in info)
            {
                switch (entry.Name)
                {
                    case "_variables":
                    case "NodalHistoryOutput+_variables":       // Compatibility v2.1.0
                        _variables = (NodalHistoryVariable)entry.Value; break;
                }
            }
        }
    }
}
