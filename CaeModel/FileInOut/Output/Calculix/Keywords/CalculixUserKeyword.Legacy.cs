// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

using System.Runtime.Serialization;

namespace FileInOut.Output.Calculix
{
    public partial class CalculixUserKeyword
    {
        // Constructor                                                                                                              
        public CalculixUserKeyword(SerializationInfo info, StreamingContext context)
            : base(info, context)
        {
            foreach (SerializationEntry entry in info)
            {
                switch (entry.Name)
                {
                    case "_firstLine":
                        _firstLine = (string)entry.Value; break;
                    case "_data":
                        _data = (string)entry.Value; break;
                    case "_parent":
                        _parent = (object)entry.Value; break;
                    case "_suppressed":
                        _suppressed = (bool)entry.Value; break;
                }
            }
            //
            UpdateFirstLine();
        }
    }
}
