// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

using System.Runtime.Serialization;

namespace CaeGlobals
{
    public partial class UnitSystem
    {
        // Constructor                                                                                                              
        public UnitSystem(SerializationInfo info, StreamingContext context)
            : this()
        {
            UnitSystemType unitSystemType = UnitSystemType.Undefined;
            //
            foreach (SerializationEntry entry in info)
            {
                switch (entry.Name)
                {
                    // Base units
                    case "_unitSystemType":
                        unitSystemType = (UnitSystemType)entry.Value; break;
                    default:
                        break;
                }
            }
            //
            SetUnits(unitSystemType);
            SetConverterUnits();
        }
    }
}
