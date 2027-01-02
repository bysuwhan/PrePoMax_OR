// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

using System;
using System.Collections.Generic;
using Calculix = FileInOut.Output.Calculix;
using System.Runtime.Serialization;

namespace PrePoMax.Commands
{
    partial class CSetCalculixUserKeywords
    {
        // Constructor                                                                                                              
        public CSetCalculixUserKeywords(SerializationInfo info, StreamingContext context)
            : base(info, context)
        {
            foreach (SerializationEntry entry in info)
            {
                switch (entry.Name)
                {
                    case "_userKeywords":
                        if (entry.Value is Dictionary<int[], Calculix.CalculixUserKeyword> cukd)
                        {
                            // Compatibility for version v.0.5.1
                            cukd.OnDeserialization(null);
                            _userKeywords = new CaeGlobals.OrderedDictionary<int[], Calculix.CalculixUserKeyword>("User CalculiX keywords", cukd);
                        }
                        else if (entry.Value is CaeGlobals.OrderedDictionary<int[], Calculix.CalculixUserKeyword> cukod)
                            _userKeywords = cukod;
                        else if (entry.Value == null) _userKeywords = null;
                        else throw new NotSupportedException();
                        break;
                }
            }
        }
    }
}
