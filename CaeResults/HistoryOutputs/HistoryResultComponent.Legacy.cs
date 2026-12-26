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
    public partial class HistoryResultComponent
    {
        // Constructor                                                                                                              
        public HistoryResultComponent(SerializationInfo info, StreamingContext context)
            : base(info, context)
        {
            foreach (SerializationEntry entry in info)
            {
                switch (entry.Name)
                {
                    case "_unit":
                        _unit = (string)entry.Value; break;
                    case "_entries":
                        // Compatibility v2.1.0
                        if (entry.Value is Dictionary<string, HistoryResultEntries> oldEntries)
                        {
                            oldEntries.OnDeserialization(null);
                            _entries = new CaeGlobals.OrderedDictionary<string, HistoryResultEntries>("Entries", oldEntries);
                        }
                        else _entries = (CaeGlobals.OrderedDictionary<string, HistoryResultEntries>)entry.Value;
                        break;
                }
            }
        }
    }
}
