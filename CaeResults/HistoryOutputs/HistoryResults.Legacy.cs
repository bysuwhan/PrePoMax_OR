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
    public partial class HistoryResults
    {
        // Constructor                                                                                                              
        public HistoryResults(SerializationInfo info, StreamingContext context)
            : base(info, context)
        {
            foreach (SerializationEntry entry in info)
            {
                switch (entry.Name)
                {
                    case "_sets":
                        // Compatibility v2.1.0
                        if (entry.Value is Dictionary<string, HistoryResultSet> oldSets)
                        {
                            oldSets.OnDeserialization(null);
                            _sets = new CaeGlobals.OrderedDictionary<string, HistoryResultSet>("Sets", oldSets);
                        }
                        else _sets = (CaeGlobals.OrderedDictionary<string, HistoryResultSet>)entry.Value;
                        break;
                }
            }
        }
    }
}
