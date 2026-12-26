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
    public partial class SteadyStateDynamicsStep
    {
        // Constructor                                                                                                              
        public SteadyStateDynamicsStep(SerializationInfo info, StreamingContext context)
            : base(info, context)
        {
            foreach (SerializationEntry entry in info)
            {
                switch (entry.Name)
                {
                    case "_harmonic":
                        _harmonic = (bool)entry.Value; break;
                    case "_lowerFrequency":
                        _lowerFrequency = (double)entry.Value; break;
                    case "_upperFrequency":
                        _upperFrequency = (double)entry.Value; break;
                    case "_numDataPoints":
                        _numDataPoints = (int)entry.Value; break;
                    case "_bias":
                        _bias = (double)entry.Value; break;
                    case "_numFourierTerms":
                        _numFourierTerms = (int)entry.Value; break;
                    case "_timeLower":
                        _timeLower = (double)entry.Value; break;
                    case "_timeUpper":
                        _timeUpper = (double)entry.Value; break;
                    case "_modalDamping":
                        _modalDamping = (ModalDamping)entry.Value; break;
                }
            }
        }
    }
}
