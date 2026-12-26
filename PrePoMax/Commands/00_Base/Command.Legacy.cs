// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

using System;
using System.Runtime.Serialization;

namespace PrePoMax.Commands
{
    public abstract partial class Command
    {
        // Constructor                                                                                                              
        protected Command(SerializationInfo info, StreamingContext context)
        {
            foreach (SerializationEntry entry in info)
            {
                switch (entry.Name)
                {
                    case "Command+_name":                               // Compatibility for version v.2.5.2
                    case "_name":
                        _name = (string)entry.Value; break;
                    case "Command+_dateCreated":                        // Compatibility for version v.2.5.2
                    case "_dateCreated":
                        _dateCreated = (DateTime)entry.Value; break;
                    case "Command+_timeSpan":                           // Compatibility for version v.2.5.2
                    case "_timeSpan":
                        _timeSpan = (TimeSpan)entry.Value; break;
                    case "_periodicFacesSplitOnlyOnRequest":
                        _periodicFacesSplitOnlyOnRequest = (bool)entry.Value; break;
                }
            }
        }
    }
}
