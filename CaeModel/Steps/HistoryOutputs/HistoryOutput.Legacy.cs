// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

using CaeGlobals;
using System.Runtime.Serialization;

namespace CaeModel
{
    public abstract partial class HistoryOutput
    {
        // Constructor                                                                                                              
        public HistoryOutput(SerializationInfo info, StreamingContext context)
           : base(info, context)
        {
            // Compatibility v2.1.0
            _global = true;
            //
            foreach (SerializationEntry entry in info)
            {
                switch (entry.Name)
                {
                    case "_regionType":
                    case "HistoryOutput+_regionType":       // Compatibility v2.1.0
                        _regionType = (RegionTypeEnum)entry.Value; break;
                    case "_regionName":
                    case "HistoryOutput+_regionName":       // Compatibility v2.1.0
                        _regionName = (string)entry.Value; break;
                    case "_totals":
                    case "HistoryOutput+_totals":           // Compatibility v2.1.0
                        _totals = (TotalsTypeEnum)entry.Value; break;
                    case "_creationIds":
                    case "HistoryOutput+_creationIds":      // Compatibility v2.1.0
                        _creationIds = (int[])entry.Value; break;
                    case "_creationData":
                    case "HistoryOutput+_creationData":     // Compatibility v2.1.0
                        _creationData = (Selection)entry.Value; break;
                    case "_global":
                        _global = (bool)entry.Value; break;
                }
            }
        }
    }
}
