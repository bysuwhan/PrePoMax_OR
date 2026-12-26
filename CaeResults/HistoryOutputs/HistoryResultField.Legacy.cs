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
    public partial class HistoryResultField
    {
        // Constructor                                                                                                              
        public HistoryResultField(SerializationInfo info, StreamingContext context)
            : base(info, context)
        {
            foreach (SerializationEntry entry in info)
            {
                switch (entry.Name)
                {
                    case "_components":
                        // Compatibility v1.3.5
                        if (entry.Value is Dictionary<string, HistoryResultComponent> oldComponents)
                        {
                            oldComponents.OnDeserialization(null);
                            _components = new CaeGlobals.OrderedDictionary<string, HistoryResultComponent>("Components", oldComponents);
                        }
                        else _components = (CaeGlobals.OrderedDictionary<string, HistoryResultComponent>)entry.Value;
                        break;
                }
            }
        }
    }
}
