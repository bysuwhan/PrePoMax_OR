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
    public partial class BuckleStep
    {
        // Constructor                                                                                                              
        public BuckleStep(SerializationInfo info, StreamingContext context)
            : base(info, context)
        {
            int count = 0;
            foreach (SerializationEntry entry in info)
            {
                switch (entry.Name)
                {
                    case "_numOfBucklingFactors":
                        _numOfBucklingFactors = (int)entry.Value; count++; break;
                    case "_accuracy":
                        _accuracy = (double)entry.Value; count++; break;                   
                }
            }
            if (count != 2) throw new NotSupportedException();
        }
    }
}
