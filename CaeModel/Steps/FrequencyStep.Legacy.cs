// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

using System.Runtime.Serialization;

namespace CaeModel
{
    public partial class FrequencyStep
    {
        // Constructor                                                                                                              
        public FrequencyStep(SerializationInfo info, StreamingContext context)
            : base(info, context)
        {
            _cyclicSymmetryModeMin = int.MinValue;
            _cyclicSymmetryModeMax = int.MinValue;
            foreach (SerializationEntry entry in info)
            {
                switch (entry.Name)
                {
                    case "_numOfFrequencies":
                        _numOfFrequencies = (int)entry.Value; break;
                    case "_lowerFrequency":
                        _lowerFrequency = (double)entry.Value; break;
                    case "_upperFrequency":
                        _upperFrequency = (double)entry.Value; break;
                    case "_storage":
                        _storage = (bool)entry.Value; break;
                    case "_cyclicSymmetryModeMin":
                        _cyclicSymmetryModeMin = (int)entry.Value; break;
                    case "_cyclicSymmetryModeMax":
                        _cyclicSymmetryModeMax = (int)entry.Value; break;
                }
            }
        }
    }
}
