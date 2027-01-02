// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

using System.Runtime.Serialization;

namespace CaeResults
{
    public partial class HistoryResultData
    {
        // Constructor                                                                                                              
        public HistoryResultData(SerializationInfo info, StreamingContext context)
            : base(info, context)
        {
            foreach (SerializationEntry entry in info)
            {
                switch (entry.Name)
                {
                    case "SetName":
                        SetName = (string)entry.Value; break;
                    case "FieldName":
                        FieldName = (string)entry.Value; break;
                    case "ComponentName":
                        ComponentName = (string)entry.Value; break;
                }
            }
        }
    }
}
