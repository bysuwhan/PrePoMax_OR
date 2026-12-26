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

namespace CaeResults
{
    public partial class HistoryResultEntries
    {
        // Constructor                                                                                                              
        public HistoryResultEntries(SerializationInfo info, StreamingContext context)
            : base(info, context)
        {
            foreach (SerializationEntry entry in info)
            {
                switch (entry.Name)
                {
                    case "_time":
                        _time = (List<double>)entry.Value; break;
                    case "_values":
                        _values = (List<double>)entry.Value; break;
                    case "_count":
                        _count = (List<int>)entry.Value; break;
                    case "_local":
                        _local = (bool)entry.Value; break;
                    case "_unit":
                        _unit = (string)entry.Value; break;
                }
            }
        }
    }
}
