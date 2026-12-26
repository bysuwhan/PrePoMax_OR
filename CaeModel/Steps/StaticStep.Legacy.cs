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

namespace CaeModel
{
    public partial class StaticStep
    {
        // Constructor                                                                                                              
        public StaticStep(SerializationInfo info, StreamingContext context)
            :base(info, context)
        {            
            // Compatibility for version v.0.5.3
            _direct = false;
            //
            int count = 0;
            foreach (SerializationEntry entry in info)
            {
                switch (entry.Name)
                {
                    case "_timePeriod":
                        _timePeriod = (double)entry.Value; count++; break;
                    case "_initialTimeIncrement":
                        _initialTimeIncrement = (double)entry.Value; count++; break;
                    case "_minTimeIncrement":
                        _minTimeIncrement = (double)entry.Value; count++; break;
                    case "_maxTimeIncrement":
                        _maxTimeIncrement = (double)entry.Value; count++; break;
                    case "_direct":
                        _direct = (bool)entry.Value; break;
                }
            }
            if (count != 4) throw new NotSupportedException();
        }
    }
}
