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
    public partial class HistoryResultSet
    {
        // Constructor                                                                                                              
        public HistoryResultSet(SerializationInfo info, StreamingContext context)
            : base(info, context)
        {
            foreach (SerializationEntry entry in info)
            {
                switch (entry.Name)
                {
                    case "_harmonic":
                        _harmonic = (bool)entry.Value; break;
                    case "_fields":
                        // Compatibility v2.1.0
                        if (entry.Value is Dictionary<string, HistoryResultField> oldFields)
                        {
                            oldFields.OnDeserialization(null);
                            _fields = new CaeGlobals.OrderedDictionary<string, HistoryResultField>("Fields", oldFields);
                        }
                        else _fields = (CaeGlobals.OrderedDictionary<string, HistoryResultField>)entry.Value;
                        break;
                    case "_baseSetName":
                        _baseSetName = (string)entry.Value; break;
                }
            }
        }
    }
}
